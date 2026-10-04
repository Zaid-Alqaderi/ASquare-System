using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using A.Square.InternalSystem.Email;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Turnstile;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;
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
public sealed class ServiceRequestCapabilityTests(InternalSystemWebApplicationFactory factory)
{
    /// <summary>A future Friday, so the embedded meeting never trips the "must be in the future" rule.</summary>
    private static readonly DateOnly EmbeddedMeetingDate = MeetingBookingAcceptApiTests.NextWeekday(DayOfWeek.Friday);

    [Fact]
    public async Task Does_not_create_meeting_when_requestMeeting_is_false()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = CreateEnabledFactory(storageRoot);
            using var client = enabledFactory.CreateClient();
            var referenceCode = await PostServiceRequestAsync(
                client,
                Guid.NewGuid(),
                requestMeeting: false,
                scheduledDate: null,
                startTime: null,
                durationMinutes: null,
                turnstileToken: "functional-test-token",
                attachment: null,
                cancellationToken);

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var request = await db.Set<ServiceRequest>()
                .AsNoTracking()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            Assert.Equal(0, await db.Set<MeetingBooking>()
                .CountAsync(row => row.ServiceRequestId == request.Id, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Creates_embedded_service_meeting_and_single_service_request_receipt()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = CreateEnabledFactory(storageRoot);
            using var client = enabledFactory.CreateClient();
            var idempotencyKey = Guid.NewGuid();
            var referenceCode = await PostServiceRequestAsync(
                client,
                idempotencyKey,
                requestMeeting: true,
                scheduledDate: EmbeddedMeetingDate.ToString("yyyy-MM-dd"),
                startTime: "14:30",
                durationMinutes: "60",
                turnstileToken: "functional-test-token",
                attachment: null,
                cancellationToken);

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var request = await db.Set<ServiceRequest>()
                .AsNoTracking()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            var meeting = await db.Set<MeetingBooking>()
                .AsNoTracking()
                .SingleAsync(row => row.ServiceRequestId == request.Id, cancellationToken);

            Assert.Equal(MeetingTypeSeedIds.Service, meeting.MeetingTypeId);
            Assert.Equal(request.Id, meeting.ServiceRequestId);
            Assert.Equal(request.RequestTitle, meeting.Topic);
            Assert.Equal(60, meeting.DurationMinutes);
            Assert.Equal(EmbeddedMeetingDate, meeting.ScheduledDate);
            Assert.Equal(new TimeOnly(14, 30), meeting.StartTime);
            Assert.Equal(
                1,
                await db.Set<NotificationOutbox>()
                    .CountAsync(row => row.AggregateId == request.Id, cancellationToken));
            Assert.Equal(
                0,
                await db.Set<NotificationOutbox>()
                    .CountAsync(
                        row => row.NotificationType == NotificationTypes.MeetingBookingReceipt
                            && row.AggregateId == meeting.Id,
                        cancellationToken));

            using var replay = await SendServiceRequestAsync(
                client,
                idempotencyKey,
                requestMeeting: true,
                scheduledDate: EmbeddedMeetingDate.ToString("yyyy-MM-dd"),
                startTime: "14:30",
                durationMinutes: "60",
                turnstileToken: "functional-test-token",
                attachment: null,
                cancellationToken);
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            Assert.Equal(
                1,
                await db.Set<MeetingBooking>()
                    .CountAsync(row => row.ServiceRequestId == request.Id, cancellationToken));
            Assert.Equal(
                1,
                await db.Set<NotificationOutbox>()
                    .CountAsync(row => row.AggregateId == request.Id, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Invalid_embedded_meeting_schedule_rejects_whole_accept()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = CreateEnabledFactory(storageRoot);
            using var client = enabledFactory.CreateClient();
            var idempotencyKey = Guid.NewGuid();
            using var response = await SendServiceRequestAsync(
                client,
                idempotencyKey,
                requestMeeting: true,
                scheduledDate: "not-a-date",
                startTime: "14:30",
                durationMinutes: "60",
                turnstileToken: "functional-test-token",
                attachment: null,
                cancellationToken);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            Assert.False(await db.Set<ServiceRequest>()
                .AnyAsync(row => row.IdempotencyKey == idempotencyKey, cancellationToken));
            Assert.False(await db.Set<MeetingBooking>()
                .AnyAsync(
                    row => row.IdempotencyKey
                        == MeetingBookingScheduleRules.DeriveEmbeddedMeetingIdempotencyKey(idempotencyKey),
                    cancellationToken));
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
            using var content = BuildMultipart(requestMeeting: false, null, null, null, null);
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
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
            using var response = await SendServiceRequestAsync(
                client,
                Guid.NewGuid(),
                requestMeeting: false,
                scheduledDate: null,
                startTime: null,
                durationMinutes: null,
                turnstileToken: "token-under-test",
                attachment: null,
                cancellationToken);

            Assert.Equal(expectedStatus, response.StatusCode);
            Assert.Equal(expectedTitle, await ReadProblemTitleAsync(response, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Outbox_worker_sends_receipt_and_dead_letters_after_max_attempts()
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
            var referenceCode = await PostServiceRequestAsync(
                client,
                Guid.NewGuid(),
                requestMeeting: false,
                scheduledDate: null,
                startTime: null,
                durationMinutes: null,
                turnstileToken: "functional-test-token",
                attachment: null,
                cancellationToken);

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var request = await db.Set<ServiceRequest>()
                .AsNoTracking()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            var outbox = await db.Set<NotificationOutbox>()
                .SingleAsync(row => row.AggregateId == request.Id, cancellationToken);
            Assert.Equal(NotificationOutboxStatuses.Pending, outbox.Status);

            var worker = CreateOutboxWorker(enabledFactory.Services, maxAttempts: 8);
            await worker.ProcessBatchAsync(cancellationToken);

            await db.Entry(outbox).ReloadAsync(cancellationToken);
            Assert.Equal(NotificationOutboxStatuses.Sent, outbox.Status);
            Assert.NotNull(outbox.SentAt);
            Assert.Contains(email.Sent, message => message.ToEmail == request.Email);

            email.FailNext = true;
            var failing = new NotificationOutbox
            {
                Id = Guid.NewGuid(),
                NotificationType = NotificationTypes.ServiceRequestReceipt,
                Recipient = "retry@example.com",
                AggregateType = NotificationAggregateTypes.ServiceRequest,
                AggregateId = Guid.NewGuid(),
                PayloadJson = """{"referenceCode":"ASQ-TEST"}""",
                Status = NotificationOutboxStatuses.Pending,
                AttemptCount = 0,
                NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(-1),
                CreatedAt = DateTimeOffset.UtcNow,
            };
            db.Set<NotificationOutbox>().Add(failing);
            await db.SaveChangesAsync(cancellationToken);

            var strictWorker = CreateOutboxWorker(enabledFactory.Services, maxAttempts: 1);
            await strictWorker.ProcessBatchAsync(cancellationToken);
            await db.Entry(failing).ReloadAsync(cancellationToken);
            Assert.Equal(NotificationOutboxStatuses.DeadLetter, failing.Status);
            Assert.Equal(1, failing.AttemptCount);
            Assert.False(string.IsNullOrWhiteSpace(failing.LastError));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Theory]
    [InlineData(FileScanVerdict.Clean, SubmissionSecurityStatuses.Clean, ServiceRequestBusinessStatuses.Submitted, FileScanStatuses.Clean)]
    [InlineData(FileScanVerdict.Malicious, SubmissionSecurityStatuses.SecurityRejected, null, FileScanStatuses.Malicious)]
    [InlineData(FileScanVerdict.Failed, SubmissionSecurityStatuses.ScanFailed, null, FileScanStatuses.Failed)]
    public async Task Scan_worker_rolls_up_parent_security_status(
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
            var referenceCode = await PostServiceRequestAsync(
                client,
                Guid.NewGuid(),
                requestMeeting: false,
                scheduledDate: null,
                startTime: null,
                durationMinutes: null,
                turnstileToken: "functional-test-token",
                attachment: ("%PDF-1.4\n%EOF\n"u8.ToArray(), "brief.pdf", "application/pdf"),
                cancellationToken);

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var request = await db.Set<ServiceRequest>()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            var attachment = await db.Set<ServiceRequestAttachment>()
                .SingleAsync(row => row.ServiceRequestId == request.Id, cancellationToken);
            Assert.Equal(FileScanStatuses.Pending, attachment.ScanStatus);
            Assert.False(Path.IsPathRooted(attachment.StorageKey));

            var worker = CreateScanWorker(enabledFactory.Services);
            await worker.ProcessBatchAsync(cancellationToken);

            await db.Entry(attachment).ReloadAsync(cancellationToken);
            await db.Entry(request).ReloadAsync(cancellationToken);
            Assert.Equal(expectedScanStatus, attachment.ScanStatus);
            Assert.NotNull(attachment.ScannedAt);
            Assert.Equal(expectedSecurity, request.SecurityStatus);
            Assert.Equal(expectedBusiness, request.BusinessStatus);

            if (expectedBusiness == ServiceRequestBusinessStatuses.Submitted)
            {
                Assert.Equal(
                    1,
                    await db.Set<ServiceRequestStatusHistory>()
                        .CountAsync(
                            row =>
                                row.ServiceRequestId == request.Id
                                && row.NewBusinessStatus == ServiceRequestBusinessStatuses.Submitted
                                && row.Reason == "system-scan-clean",
                            cancellationToken));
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
            ["TestIntake:ServiceRequests"] = "true",
            // A request that books a meeting is also bound by the meetings gate.
            ["TestIntake:MeetingBookings"] = "true",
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

    private static async Task<string> PostServiceRequestAsync(
        HttpClient client,
        Guid idempotencyKey,
        bool requestMeeting,
        string? scheduledDate,
        string? startTime,
        string? durationMinutes,
        string turnstileToken,
        (byte[] Bytes, string FileName, string ContentType)? attachment,
        CancellationToken cancellationToken)
    {
        using var response = await SendServiceRequestAsync(
            client,
            idempotencyKey,
            requestMeeting,
            scheduledDate,
            startTime,
            durationMinutes,
            turnstileToken,
            attachment,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var referenceCode = document.RootElement.GetProperty("referenceCode").GetString();
        Assert.False(string.IsNullOrWhiteSpace(referenceCode));
        return referenceCode!;
    }

    private static async Task<HttpResponseMessage> SendServiceRequestAsync(
        HttpClient client,
        Guid idempotencyKey,
        bool requestMeeting,
        string? scheduledDate,
        string? startTime,
        string? durationMinutes,
        string turnstileToken,
        (byte[] Bytes, string FileName, string ContentType)? attachment,
        CancellationToken cancellationToken)
    {
        using var content = BuildMultipart(
            requestMeeting,
            scheduledDate,
            startTime,
            durationMinutes,
            attachment);
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.ToString("D"));
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", turnstileToken);
        return await client.SendAsync(request, cancellationToken);
    }

    private static MultipartFormDataContent BuildMultipart(
        bool requestMeeting,
        string? scheduledDate,
        string? startTime,
        string? durationMinutes,
        (byte[] Bytes, string FileName, string ContentType)? attachment)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent("Ada Lovelace"), "requesterName" },
            { new StringContent("ada@example.com"), "email" },
            { new StringContent("it-solutions"), "departmentSlug" },
            { new StringContent("web-and-mobile-development"), "serviceSlug" },
            { new StringContent("Capability coverage request"), "requestTitle" },
            { new StringContent("Detailed description for capability tests."), "detailedDescription" },
            { new StringContent("true"), "privacyConsent" },
            { new StringContent(requestMeeting ? "true" : "false"), "requestMeeting" },
        };

        if (scheduledDate is not null)
        {
            content.Add(new StringContent(scheduledDate), "scheduledDate");
        }

        if (startTime is not null)
        {
            content.Add(new StringContent(startTime), "startTime");
        }

        if (durationMinutes is not null)
        {
            content.Add(new StringContent(durationMinutes), "durationMinutes");
        }

        if (attachment is { } file)
        {
            var streamContent = new ByteArrayContent(file.Bytes);
            streamContent.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
            content.Add(streamContent, "attachments", file.FileName);
        }

        return content;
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
        Directory.CreateTempSubdirectory("asq-sr-cap-").FullName;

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
            CancellationToken cancellationToken = default) =>
            Task.FromResult(outcome);
    }

    private sealed class FixedFileScanner(FileScanVerdict verdict) : IFileScanner
    {
        public Task<FileScanVerdict> ScanAsync(
            Stream content,
            string originalFileName,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(verdict);
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public ConcurrentBag<EmailMessage> Sent { get; } = [];

        public bool FailNext { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            if (FailNext)
            {
                throw new InvalidOperationException("Forced email failure for tests.");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
