using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using A.Square.InternalSystem.Email;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.PostgreSqlIntegrationTests;
using A.Square.InternalSystem.Turnstile;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Workers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class CareerApplicationCapabilityTests(InternalSystemWebApplicationFactory factory)
{
    private const string OpenOpportunitySlug = "software-engineering-and-web-intern";

    [Fact]
    public async Task Idempotent_replay_returns_same_reference_without_duplicate_rows()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = CreateEnabledFactory(storageRoot);
            using var client = enabledFactory.CreateClient();
            var idempotencyKey = Guid.NewGuid();

            using var first = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                idempotencyKey,
                turnstileToken: "functional-test-token",
                cancellationToken);
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);
            var firstCode = await ReadReferenceCodeAsync(first, cancellationToken);

            using var second = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                idempotencyKey,
                turnstileToken: "functional-test-token",
                cancellationToken);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            var secondCode = await ReadReferenceCodeAsync(second, cancellationToken);
            Assert.Equal(firstCode, secondCode);

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var application = await db.Set<CareerApplication>()
                .AsNoTracking()
                .SingleAsync(row => row.IdempotencyKey == idempotencyKey, cancellationToken);
            Assert.Equal(
                1,
                await db.Set<CareerApplication>()
                    .CountAsync(row => row.IdempotencyKey == idempotencyKey, cancellationToken));
            Assert.Equal(
                1,
                await db.Set<NotificationOutbox>()
                    .CountAsync(
                        row =>
                            row.NotificationType == NotificationTypes.CareerApplicationReceipt
                            && row.AggregateId == application.Id,
                        cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Idempotency_conflict_when_payload_differs()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = CreateEnabledFactory(storageRoot);
            using var client = enabledFactory.CreateClient();
            var idempotencyKey = Guid.NewGuid();

            using var first = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                idempotencyKey,
                turnstileToken: "functional-test-token",
                fullName: "Ada Lovelace",
                cancellationToken: cancellationToken);
            Assert.Equal(HttpStatusCode.Created, first.StatusCode);

            using var conflict = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                idempotencyKey,
                turnstileToken: "functional-test-token",
                fullName: "Grace Hopper",
                cancellationToken: cancellationToken);
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
            Assert.Equal("ASQ-IDEMPOTENCY-CONFLICT", await ReadProblemTitleAsync(conflict, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Missing_turnstile_token_returns_validation_error()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = CreateEnabledFactory(storageRoot);
            using var client = enabledFactory.CreateClient();
            using var content = BuildMultipart("Ada Lovelace", "ada@example.com", null);
            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/career-opportunities/{OpenOpportunitySlug}/applications")
            {
                Content = content,
            };
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("D"));

            using var response = await client.SendAsync(request, cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal("ASQ-VALIDATION", await ReadProblemTitleAsync(response, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Theory]
    [InlineData(TurnstileVerificationOutcome.Invalid, HttpStatusCode.BadRequest, "ASQ-VALIDATION")]
    [InlineData(TurnstileVerificationOutcome.Unavailable, HttpStatusCode.ServiceUnavailable, "ASQ-DEPENDENCY-UNAVAILABLE")]
    public async Task Turnstile_outcomes_map_to_problem_responses(
        TurnstileVerificationOutcome outcome,
        HttpStatusCode expectedStatus,
        string expectedTitle)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(CreateEnabledConfig(storageRoot)));
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<ITurnstileVerifier>();
                    services.AddSingleton<ITurnstileVerifier>(new FixedTurnstileVerifier(outcome));
                });
            });

            using var client = enabledFactory.CreateClient();
            using var response = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                Guid.NewGuid(),
                turnstileToken: "token-under-test",
                cancellationToken: cancellationToken);

            Assert.Equal(expectedStatus, response.StatusCode);
            Assert.Equal(expectedTitle, await ReadProblemTitleAsync(response, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Outbox_worker_sends_career_application_receipt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        var email = new RecordingEmailSender();
        try
        {
            using var enabledFactory = factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(CreateEnabledConfig(storageRoot)));
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IEmailSender>();
                    services.AddSingleton<IEmailSender>(email);
                });
            });

            using var client = enabledFactory.CreateClient();
            using var accept = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                Guid.NewGuid(),
                turnstileToken: "functional-test-token",
                cancellationToken: cancellationToken);
            Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
            var referenceCode = await ReadReferenceCodeAsync(accept, cancellationToken);

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var application = await db.Set<CareerApplication>()
                .AsNoTracking()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            var outbox = await db.Set<NotificationOutbox>()
                .SingleAsync(row => row.AggregateId == application.Id, cancellationToken);
            Assert.Equal(NotificationTypes.CareerApplicationReceipt, outbox.NotificationType);
            Assert.Equal(NotificationOutboxStatuses.Pending, outbox.Status);

            var worker = CreateOutboxWorker(enabledFactory.Services, maxAttempts: 8);
            await worker.ProcessBatchAsync(cancellationToken);

            await db.Entry(outbox).ReloadAsync(cancellationToken);
            Assert.Equal(NotificationOutboxStatuses.Sent, outbox.Status);
            Assert.NotNull(outbox.SentAt);
            Assert.Contains(email.Sent, message =>
                message.ToEmail == application.Email
                && message.Subject.Contains(referenceCode!, StringComparison.Ordinal));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Theory]
    [InlineData(FileScanVerdict.Clean, SubmissionSecurityStatuses.Clean, CareerApplicationBusinessStatuses.Submitted, FileScanStatuses.Clean)]
    [InlineData(FileScanVerdict.Malicious, SubmissionSecurityStatuses.SecurityRejected, null, FileScanStatuses.Malicious)]
    [InlineData(FileScanVerdict.Failed, SubmissionSecurityStatuses.ScanFailed, null, FileScanStatuses.Failed)]
    public async Task Scan_worker_rolls_up_career_application_security_status(
        FileScanVerdict verdict,
        string expectedSecurity,
        string? expectedBusiness,
        string expectedScanStatus)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(CreateEnabledConfig(storageRoot)));
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IFileScanner>();
                    services.AddSingleton<IFileScanner>(new FixedFileScanner(verdict));
                });
            });

            using var client = enabledFactory.CreateClient();
            using var accept = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                Guid.NewGuid(),
                turnstileToken: "functional-test-token",
                cancellationToken: cancellationToken);
            Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
            var referenceCode = await ReadReferenceCodeAsync(accept, cancellationToken);

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var application = await db.Set<CareerApplication>()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            var cv = await db.Set<CvFile>()
                .SingleAsync(row => row.ApplicationId == application.Id, cancellationToken);
            Assert.Equal(FileScanStatuses.Pending, cv.ScanStatus);

            var worker = CreateScanWorker(enabledFactory.Services);
            await worker.ProcessBatchAsync(cancellationToken);

            await db.Entry(cv).ReloadAsync(cancellationToken);
            await db.Entry(application).ReloadAsync(cancellationToken);
            Assert.Equal(expectedScanStatus, cv.ScanStatus);
            Assert.NotNull(cv.ScannedAt);
            Assert.Equal(expectedSecurity, application.SecurityStatus);
            Assert.Equal(expectedBusiness, application.BusinessStatus);

            if (expectedBusiness == CareerApplicationBusinessStatuses.Submitted)
            {
                Assert.Equal(
                    1,
                    await db.Set<CareerApplicationStatusHistory>()
                        .CountAsync(
                            row =>
                                row.CareerApplicationId == application.Id
                                && row.NewBusinessStatus == CareerApplicationBusinessStatuses.Submitted
                                && row.Reason == "system-scan-clean",
                            cancellationToken));
            }
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    /// <summary>
    /// D-034 / F6: Submissions uses the one shared scanner that FileStorage wires from <c>FileStorage:Scanner</c> (no test
    /// double registered). Runs against a real clamd when <c>CLAMD_HOST</c> is set, otherwise against a protocol-level fake.
    /// </summary>
    [Fact]
    public async Task Scan_worker_scans_the_cv_through_the_shared_clamd_scanner()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        await using var fake = new FakeClamdServer();
        var realHost = Environment.GetEnvironmentVariable("CLAMD_HOST");
        var useReal = !string.IsNullOrWhiteSpace(realHost);
        var host = useReal ? realHost! : "127.0.0.1";
        var port = useReal && int.TryParse(Environment.GetEnvironmentVariable("CLAMD_PORT"), out var parsed) ? parsed : useReal ? 3310 : fake.Port;
        try
        {
            using var enabledFactory = factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>(CreateEnabledConfig(storageRoot))
                    {
                        ["FileStorage:Scanner:Provider"] = "ClamAv",
                        ["FileStorage:Scanner:Host"] = host,
                        ["FileStorage:Scanner:Port"] = port.ToString(),
                        ["FileStorage:Scanner:TimeoutSeconds"] = "30",
                    })));
            Assert.IsType<A.Square.InternalSystem.FileStorage.Infrastructure.ClamAvFileScanner>(
                enabledFactory.Services.GetRequiredService<IFileScanner>());

            using var client = enabledFactory.CreateClient();
            using var accept = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                Guid.NewGuid(),
                turnstileToken: "functional-test-token",
                cancellationToken: cancellationToken);
            Assert.Equal(HttpStatusCode.Created, accept.StatusCode);
            var referenceCode = await ReadReferenceCodeAsync(accept, cancellationToken);

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var application = await db.Set<CareerApplication>()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            var cv = await db.Set<CvFile>().SingleAsync(row => row.ApplicationId == application.Id, cancellationToken);

            await CreateScanWorker(enabledFactory.Services).ProcessBatchAsync(cancellationToken);

            await db.Entry(cv).ReloadAsync(cancellationToken);
            await db.Entry(application).ReloadAsync(cancellationToken);
            Assert.Equal(FileScanStatuses.Clean, cv.ScanStatus);
            Assert.Equal(SubmissionSecurityStatuses.Clean, application.SecurityStatus);
            if (!useReal)
            {
                Assert.Equal("%PDF-1.4\n%EOF\n"u8.ToArray(), Assert.Single(fake.ReceivedStreams));
            }
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    private WebApplicationFactory<Program> CreateEnabledFactory(string storageRoot) =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(CreateEnabledConfig(storageRoot))));

    private static Dictionary<string, string?> CreateEnabledConfig(string storageRoot) =>
        new()
        {
            ["Submissions:Careers:Enabled"] = "true",
            ["FileStorage:RootPath"] = storageRoot,
        };

    private static NotificationOutboxBackgroundService CreateOutboxWorker(
        IServiceProvider services,
        int maxAttempts) =>
        new(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new SubmissionsWorkerOptions
            {
                BatchSize = 20,
                PollIntervalSeconds = 5,
                MaxAttempts = maxAttempts,
            }),
            TimeProvider.System,
            NullLogger<NotificationOutboxBackgroundService>.Instance);

    private static AttachmentScanBackgroundService CreateScanWorker(IServiceProvider services) =>
        new(
            services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new SubmissionsWorkerOptions
            {
                BatchSize = 20,
                PollIntervalSeconds = 5,
                MaxAttempts = 8,
            }),
            TimeProvider.System,
            NullLogger<AttachmentScanBackgroundService>.Instance);

    private static async Task<HttpResponseMessage> SendApplicationAsync(
        HttpClient client,
        string slug,
        Guid idempotencyKey,
        string turnstileToken,
        CancellationToken cancellationToken,
        string fullName = "Ada Lovelace")
    {
        using var content = BuildMultipart(fullName, "ada@example.com", coverNote: "Looking forward to contributing.");
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/career-opportunities/{slug}/applications")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.ToString("D"));
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", turnstileToken);
        return await client.SendAsync(request, cancellationToken);
    }

    private static MultipartFormDataContent BuildMultipart(
        string fullName,
        string email,
        string? coverNote)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(fullName), "fullName" },
            { new StringContent(email), "email" },
            { new StringContent("true"), "privacyConsent" },
            { new StringContent("privacy-2026-01-01-v1"), "privacyPolicyVersion" },
        };

        if (!string.IsNullOrWhiteSpace(coverNote))
        {
            content.Add(new StringContent(coverNote), "coverNote");
        }

        var fileContent = new ByteArrayContent("%PDF-1.4\n%EOF\n"u8.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(fileContent, "cv", "resume.pdf");
        return content;
    }

    private static async Task<string?> ReadReferenceCodeAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("referenceCode").GetString();
    }

    private static async Task<string?> ReadProblemTitleAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.TryGetProperty("title", out var title)
            ? title.GetString()
            : null;
    }

    private static string CreateTempStorageRoot() =>
        Directory.CreateTempSubdirectory("asq-ca-cap-storage-").FullName;

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private sealed class FixedTurnstileVerifier(TurnstileVerificationOutcome outcome) : ITurnstileVerifier
    {
        public Task<TurnstileVerificationOutcome> VerifyAsync(
            string token,
            string? remoteIp,
            CancellationToken cancellationToken) =>
            Task.FromResult(outcome);
    }

    private sealed class FixedFileScanner(FileScanVerdict verdict) : IFileScanner
    {
        public Task<FileScanVerdict> ScanAsync(
            Stream content,
            string originalFileName,
            CancellationToken cancellationToken) =>
            Task.FromResult(verdict);
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public ConcurrentBag<EmailMessage> Sent { get; } = [];

        public bool FailNext { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            if (FailNext)
            {
                FailNext = false;
                throw new InvalidOperationException("Simulated email failure.");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
