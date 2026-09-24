using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class CareerApplicationAcceptApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string OpenOpportunitySlug = "software-engineering-and-web-intern";

    [Fact]
    public async Task Career_applications_post_is_allowlisted_for_public_website()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        using var client = factory.CreateClient();

        Assert.NotEqual(
            HttpStatusCode.NotFound,
            (await client.PostAsync(
                $"/api/v1/career-opportunities/{OpenOpportunitySlug}/applications",
                content: null,
                cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Accepts_career_application_and_persists_cv_storage_key()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);

        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Submissions:Careers:Enabled"] = "true",
                        ["FileStorage:RootPath"] = storageRoot,
                    })));

            using var client = enabledFactory.CreateClient();
            using var content = BuildMultipart(
                fullName: "Ada Lovelace",
                email: "ada@example.com",
                coverNote: "Excited to join the intern program.",
                cv: ("%PDF-1.4\n%EOF\n"u8.ToArray(), "resume.pdf", "application/pdf"));

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/career-opportunities/{OpenOpportunitySlug}/applications")
            {
                Content = content,
            };
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("D"));
            request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "functional-test-token");

            using var response = await client.SendAsync(request, cancellationToken);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var root = document.RootElement;
            var referenceCode = root.GetProperty("referenceCode").GetString();
            Assert.False(string.IsNullOrWhiteSpace(referenceCode));
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("submittedAt").GetString()));
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("receiptMessage").GetString()));

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();

            var entity = await db.Set<CareerApplication>()
                .AsNoTracking()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            Assert.Equal(SubmissionSecurityStatuses.PendingScan, entity.SecurityStatus);
            Assert.Null(entity.BusinessStatus);
            Assert.Equal("Ada Lovelace", entity.ApplicantName);
            Assert.Null(entity.Phone);

            var cv = await db.Set<CvFile>()
                .AsNoTracking()
                .SingleAsync(row => row.ApplicationId == entity.Id, cancellationToken);

            Assert.Equal("resume.pdf", cv.OriginalFilename);
            Assert.Equal(FileScanStatuses.Pending, cv.ScanStatus);
            Assert.Equal(64, cv.Checksum.Length);
            Assert.False(Path.IsPathRooted(cv.StorageKey));
            Assert.DoesNotContain('\\', cv.StorageKey);
            Assert.StartsWith(
                $"career-applications/{entity.Id:D}/cv/",
                cv.StorageKey,
                StringComparison.Ordinal);
            Assert.EndsWith(".pdf", cv.StorageKey, StringComparison.Ordinal);

            // Submissions files live in the shared object store's "submissions" container (D-034).
            var absolute = Path.Combine(
                storageRoot,
                "submissions",
                cv.StorageKey.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(absolute));
            Assert.StartsWith(
                Path.GetFullPath(storageRoot),
                Path.GetFullPath(absolute),
                StringComparison.Ordinal);

            Assert.Equal(
                1,
                await db.Set<NotificationOutbox>()
                    .CountAsync(
                        row =>
                            row.AggregateId == entity.Id
                            && row.NotificationType == NotificationTypes.CareerApplicationReceipt,
                        cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Unknown_opportunity_slug_returns_not_found()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);

        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Submissions:Careers:Enabled"] = "true",
                        ["FileStorage:RootPath"] = storageRoot,
                    })));

            using var client = enabledFactory.CreateClient();
            using var response = await SendApplicationAsync(
                client,
                "definitely-not-a-real-opportunity-slug",
                Guid.NewGuid(),
                cancellationToken);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("ASQ-NOT-FOUND", await ReadProblemTitleAsync(response, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Closed_opportunity_returns_opportunity_closed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);

        var storageRoot = CreateTempStorageRoot();
        try
        {
            using var enabledFactory = factory.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Submissions:Careers:Enabled"] = "true",
                        ["FileStorage:RootPath"] = storageRoot,
                    })));

            await using (var scope = enabledFactory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
                var opportunity = await db.Set<CareerOpportunity>()
                    .SingleAsync(row => row.Slug == OpenOpportunitySlug, cancellationToken);
                opportunity.Status = CareerOpportunityStatuses.Closed;
                await db.SaveChangesAsync(cancellationToken);
            }

            using var client = enabledFactory.CreateClient();
            using var response = await SendApplicationAsync(
                client,
                OpenOpportunitySlug,
                Guid.NewGuid(),
                cancellationToken);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("ASQ-OPPORTUNITY-CLOSED", await ReadProblemTitleAsync(response, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
            await RestoreOpenOpportunityAsync(cancellationToken);
        }
    }

    private async Task RestoreOpenOpportunityAsync(CancellationToken cancellationToken)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var opportunity = await db.Set<CareerOpportunity>()
            .SingleOrDefaultAsync(row => row.Slug == OpenOpportunitySlug, cancellationToken);
        if (opportunity is null)
        {
            return;
        }

        opportunity.Status = CareerOpportunityStatuses.Open;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task<HttpResponseMessage> SendApplicationAsync(
        HttpClient client,
        string slug,
        Guid idempotencyKey,
        CancellationToken cancellationToken)
    {
        using var content = BuildMultipart(
            fullName: "Ada Lovelace",
            email: "ada@example.com",
            coverNote: null,
            cv: ("%PDF-1.4\n%EOF\n"u8.ToArray(), "resume.pdf", "application/pdf"));

        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/career-opportunities/{slug}/applications")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.ToString("D"));
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "functional-test-token");
        return await client.SendAsync(request, cancellationToken);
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
        Directory.CreateTempSubdirectory("asq-ca-storage-").FullName;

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

    private static MultipartFormDataContent BuildMultipart(
        string fullName,
        string email,
        string? coverNote,
        (byte[] Bytes, string FileName, string ContentType) cv)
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

        var fileContent = new ByteArrayContent(cv.Bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(cv.ContentType);
        content.Add(fileContent, "cv", cv.FileName);
        return content;
    }
}
