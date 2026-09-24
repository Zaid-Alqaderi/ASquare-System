using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class ServiceRequestAcceptApiTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Service_requests_post_is_allowlisted_for_public_website()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        using var client = factory.CreateClient();

        Assert.NotEqual(
            HttpStatusCode.NotFound,
            (await client.PostAsync("/api/v1/service-requests", content: null, cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Accepts_service_request_without_attachments_as_clean_submitted()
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
                        ["Submissions:ServiceRequests:Enabled"] = "true",
                        ["FileStorage:RootPath"] = storageRoot,
                    })));

            using var client = enabledFactory.CreateClient();
            using var content = BuildMultipart(
                requesterName: "Ada Lovelace",
                email: "ada@example.com",
                departmentSlug: "it-solutions",
                serviceSlug: "web-and-mobile-development",
                requestTitle: "Web & Mobile Development",
                detailedDescription: "We need a responsive marketing site with CMS integration.",
                attachment: null);

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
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
            var entity = await db.Set<ServiceRequest>()
                .AsNoTracking()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            Assert.Equal(SubmissionSecurityStatuses.Clean, entity.SecurityStatus);
            Assert.Equal(ServiceRequestBusinessStatuses.Submitted, entity.BusinessStatus);
            Assert.Equal(0, await db.Set<ServiceRequestAttachment>()
                .CountAsync(row => row.ServiceRequestId == entity.Id, cancellationToken));
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Accepts_service_request_with_attachment_and_persists_storage_key()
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
                        ["Submissions:ServiceRequests:Enabled"] = "true",
                        ["FileStorage:RootPath"] = storageRoot,
                    })));

            using var client = enabledFactory.CreateClient();
            using var content = BuildMultipart(
                requesterName: "Ada Lovelace",
                email: "ada@example.com",
                departmentSlug: "it-solutions",
                serviceSlug: null,
                requestTitle: "Other — not listed",
                detailedDescription: "Service proposal submitted as an attachment.",
                attachment: ("%PDF-1.4\n%EOF\n"u8.ToArray(), "proposal.pdf", "application/pdf"));

            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
            {
                Content = content,
            };
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("D"));
            request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", "functional-test-token");

            using var response = await client.SendAsync(request, cancellationToken);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var referenceCode = document.RootElement.GetProperty("referenceCode").GetString();
            Assert.False(string.IsNullOrWhiteSpace(referenceCode));

            await using var scope = enabledFactory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();

            var entity = await db.Set<ServiceRequest>()
                .AsNoTracking()
                .SingleAsync(row => row.ReferenceCode == referenceCode, cancellationToken);
            Assert.Equal(SubmissionSecurityStatuses.PendingScan, entity.SecurityStatus);
            Assert.Null(entity.BusinessStatus);

            var attachment = await db.Set<ServiceRequestAttachment>()
                .AsNoTracking()
                .SingleAsync(row => row.ServiceRequestId == entity.Id, cancellationToken);

            Assert.Equal(entity.Id, attachment.ServiceRequestId);
            Assert.Equal("proposal.pdf", attachment.OriginalFilename);
            Assert.Equal(FileScanStatuses.Pending, attachment.ScanStatus);
            Assert.Equal(64, attachment.Checksum.Length);
            Assert.False(Path.IsPathRooted(attachment.StorageKey));
            Assert.DoesNotContain('\\', attachment.StorageKey);
            Assert.StartsWith(
                $"service-requests/{entity.Id:D}/attachments/",
                attachment.StorageKey,
                StringComparison.Ordinal);
            Assert.EndsWith(".pdf", attachment.StorageKey, StringComparison.Ordinal);

            // Submissions files live in the shared object store's "submissions" container (D-034).
            var absolute = Path.Combine(
                storageRoot,
                "submissions",
                attachment.StorageKey.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(absolute));
            Assert.StartsWith(
                Path.GetFullPath(storageRoot),
                Path.GetFullPath(absolute),
                StringComparison.Ordinal);
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    private static string CreateTempStorageRoot() =>
        Directory.CreateTempSubdirectory("asq-sr-storage-").FullName;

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
        string requesterName,
        string email,
        string departmentSlug,
        string? serviceSlug,
        string requestTitle,
        string detailedDescription,
        (byte[] Bytes, string FileName, string ContentType)? attachment)
    {
        var content = new MultipartFormDataContent
        {
            { new StringContent(requesterName), "requesterName" },
            { new StringContent(email), "email" },
            { new StringContent(departmentSlug), "departmentSlug" },
            { new StringContent(requestTitle), "requestTitle" },
            { new StringContent(detailedDescription), "detailedDescription" },
            { new StringContent("true"), "privacyConsent" },
            { new StringContent("privacy-2026-01-01-v1"), "privacyPolicyVersion" },
            { new StringContent("false"), "requestMeeting" },
        };

        if (!string.IsNullOrWhiteSpace(serviceSlug))
        {
            content.Add(new StringContent(serviceSlug), "serviceSlug");
        }

        if (attachment is { } file)
        {
            var streamContent = new ByteArrayContent(file.Bytes);
            streamContent.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
            content.Add(streamContent, "attachments", file.FileName);
        }

        return content;
    }
}
