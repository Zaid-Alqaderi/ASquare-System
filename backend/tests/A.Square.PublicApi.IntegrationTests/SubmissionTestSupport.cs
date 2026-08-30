using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;

namespace A.Square.PublicApi.IntegrationTests;

internal static class SubmissionTestSupport
{
    internal const string PrivacyVersion = "privacy-2026-08-01-v1";
    internal const string StaffRecipient = "staff@asquare.test";
    internal const string TurnstileToken = "test-turnstile-token";

    internal static Dictionary<string, string?> EnabledSubmissionConfiguration() =>
        new(StringComparer.Ordinal)
        {
            ["Submissions:CareerApplications:Enabled"] = "true",
            ["Submissions:ServiceRequests:Enabled"] = "true",
            ["Submissions:PrivacyPolicyVersion"] = PrivacyVersion,
            ["Submissions:StaffNotificationRecipient"] = StaffRecipient,
            ["Submissions:Turnstile:Secret"] = "test-secret",
            ["Submissions:Turnstile:TimeoutSeconds"] = "5",
            ["Submissions:Turnstile:SiteverifyUri"] =
                "https://challenges.cloudflare.com/turnstile/v0/siteverify",
            ["Submissions:Blob:ServiceUri"] = "https://127.0.0.1:10000/devstoreaccount1",
            ["Submissions:Blob:ContainerName"] = "submission-quarantine",
            ["Submissions:Blob:UseDevelopmentEmulator"] = "true",
            ["Submissions:RateLimiting:PartitionPepper"] = "test-pepper-value",
            ["Submissions:RateLimiting:Global:PermitLimit"] = "100",
            ["Submissions:RateLimiting:Global:WindowSeconds"] = "60",
            ["Submissions:RateLimiting:CareerApplications:PermitLimit"] = "100",
            ["Submissions:RateLimiting:CareerApplications:WindowSeconds"] = "60",
            ["Submissions:RateLimiting:ServiceRequests:PermitLimit"] = "100",
            ["Submissions:RateLimiting:ServiceRequests:WindowSeconds"] = "60",
            ["Submissions:RateLimiting:UploadConcurrency:PermitLimit"] = "10",
            ["Submissions:RateLimiting:UploadConcurrency:QueueLimit"] = "0",
            ["Submissions:Multipart:CareerOverheadBytes"] = "65536",
            ["Submissions:Multipart:ServiceOverheadBytes"] = "65536",
        };

    internal static async Task<SubmissionMigratedHarness> CreateEnabledHarnessAsync(
        string connectionString,
        SubmissionTestHostOptions? options = null)
    {
        var blobSpy = new SpyQuarantineBlobStorage(options?.EnableBlobEnumeration ?? false);
        var turnstileSpy = new SpyTurnstileVerifier();
        var trace = new SubmissionTrace();
        var controls = new SubmissionTestControls();
        var logCapture = new SubmissionLogCapture();
        var coordination = new SubmissionAcceptanceTestCoordination();
        var factory = new SubmissionEnabledPostgresWebApplicationFactory(
            connectionString,
            blobSpy,
            turnstileSpy,
            trace,
            controls,
            logCapture,
            coordination,
            options);
        coordination.Controls = controls;
        HttpClient client;
        if (options?.UseKestrelListener == true)
        {
            _ = factory.Services;
            Assert.NotNull(factory.KestrelAddress);
            client = new HttpClient
            {
                BaseAddress = factory.KestrelAddress,
                Timeout = TimeSpan.FromMinutes(2),
            };
        }
        else
        {
            client = factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    BaseAddress = new Uri("https://localhost"),
                });
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DROP SCHEMA IF EXISTS public CASCADE;
            CREATE SCHEMA public;
            """);
        await dbContext.Database.MigrateAsync();

        return new SubmissionMigratedHarness(
            factory,
            client,
            blobSpy,
            turnstileSpy,
            trace,
            controls,
            logCapture,
            coordination);
    }

    internal static class SentinelValues
    {
        internal const string TurnstileSecret = "sentinel-turnstile-secret-7f3a";
        internal const string StaffRecipient = "sentinel-staff@asquare.test";
        internal const string PartitionPepper = "sentinel-partition-pepper-9c2d";
        internal const string ApplicantEmail = "sentinel-applicant@example.com";
        internal const string StorageCorrelation = "sentinel-correlation-4b1e";
    }

    internal static HttpRequestMessage CreateServiceRequestMessage(
        Guid idempotencyKey,
        IReadOnlyDictionary<string, string> scalars,
        IReadOnlyList<(string FieldName, byte[] Content, string FileName, string ContentType)>? files = null)
    {
        var content = new MultipartFormDataContent();
        foreach (var (key, value) in scalars)
        {
            content.Add(new StringContent(value), key);
        }

        if (files is not null)
        {
            foreach (var file in files)
            {
                var part = new ByteArrayContent(file.Content);
                part.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
                content.Add(part, file.FieldName, file.FileName);
            }
        }

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/service-requests")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", TurnstileToken);
        return request;
    }

    internal static HttpRequestMessage CreateCareerApplicationMessage(
        string slug,
        Guid idempotencyKey,
        IReadOnlyDictionary<string, string> scalars,
        byte[]? cvBytes = null,
        string fileName = "cv.pdf",
        string contentType = "application/pdf")
    {
        var content = new MultipartFormDataContent();
        foreach (var (key, value) in scalars)
        {
            content.Add(new StringContent(value), key);
        }

        var bytes = cvBytes ?? MinimalPdfBytes();
        var part = new ByteArrayContent(bytes);
        part.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(part, SubmissionFieldNames.Cv, fileName);

        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/career-opportunities/{slug}/applications")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.ToString());
        request.Headers.TryAddWithoutValidation("X-ASQ-Turnstile-Token", TurnstileToken);
        return request;
    }

    internal static Dictionary<string, string> BaseCareerScalars() =>
        new(StringComparer.Ordinal)
        {
            [SubmissionFieldNames.FullName] = "Zaid Applicant",
            [SubmissionFieldNames.Email] = "applicant@example.com",
            [SubmissionFieldNames.PrivacyConsent] = "true",
            [SubmissionFieldNames.PrivacyPolicyVersion] = PrivacyVersion,
            [SubmissionFieldNames.CoverNote] = "I would like to apply for this opportunity.",
        };

    internal static async Task SeedOpportunityAsync(
        IServiceProvider services,
        string slug,
        string status = CareerOpportunityStatuses.Open,
        DateTimeOffset? publishedAt = null,
        DateTimeOffset? deadline = null)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        dbContext.Set<CareerOpportunity>().Add(
            new CareerOpportunity
            {
                Id = Guid.NewGuid(),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "WP13 Career Opportunity",
                Slug = slug,
                Summary = "Summary",
                Description = "Description",
                EngagementType = EngagementTypes.Internship,
                Status = status,
                PublishedAt = publishedAt ?? DepartmentSeedData.SeedTimestamp,
                Deadline = deadline,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    internal static Guid NewIdempotencyKey() => Guid.NewGuid();

    internal static Dictionary<string, string> BaseServiceScalars(
        string departmentSlug,
        string? serviceSlug = null)
    {
        var scalars = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [SubmissionFieldNames.RequesterName] = "Zaid Tester",
            [SubmissionFieldNames.Email] = "requester@example.com",
            [SubmissionFieldNames.DepartmentSlug] = departmentSlug,
            [SubmissionFieldNames.RequestTitle] = "Need integration support",
            [SubmissionFieldNames.DetailedDescription] =
                "This is a detailed department-scoped request used for WP13 acceptance tests.",
            [SubmissionFieldNames.PrivacyConsent] = "true",
            [SubmissionFieldNames.PrivacyPolicyVersion] = PrivacyVersion,
            [SubmissionFieldNames.Organization] = "Example Org",
            [SubmissionFieldNames.PreferredTimeline] = "Q4",
        };

        if (serviceSlug is not null)
        {
            scalars[SubmissionFieldNames.ServiceSlug] = serviceSlug;
        }

        return scalars;
    }

    internal static byte[] MinimalPdfBytes() => BuildClassicPdf(encrypt: false);

    internal static byte[] EncryptedPdfBytes() => BuildClassicPdf(encrypt: true);

    private static byte[] BuildClassicPdf(bool encrypt)
    {
        var catalog = "<</Type/Catalog/Pages 2 0 R>>";
        var pages = "<</Type/Pages/Kids[3 0 R]/Count 1>>";
        var page = "<</Type/Page/MediaBox[0 0 3 3]/Parent 2 0 R>>";
        var builder = new StringBuilder();
        builder.Append("%PDF-1.4\n");
        var offset1 = builder.Length;
        builder.Append("1 0 obj\n").Append(catalog).Append("\nendobj\n");
        var offset2 = builder.Length;
        builder.Append("2 0 obj\n").Append(pages).Append("\nendobj\n");
        var offset3 = builder.Length;
        builder.Append("3 0 obj\n").Append(page).Append("\nendobj\n");
        var xref = builder.Length;
        builder.Append("xref\n0 4\n");
        builder.Append("0000000000 65535 f \n");
        builder.Append(offset1.ToString("D10")).Append(" 00000 n \n");
        builder.Append(offset2.ToString("D10")).Append(" 00000 n \n");
        builder.Append(offset3.ToString("D10")).Append(" 00000 n \n");
        builder.Append("trailer\n");
        builder.Append(encrypt
            ? "<</Size 4/Root 1 0 R/Encrypt 9 0 R>>\n"
            : "<</Size 4/Root 1 0 R>>\n");
        builder.Append("startxref\n").Append(xref).Append("\n%%EOF\n");
        return Encoding.ASCII.GetBytes(builder.ToString());
    }

    internal static byte[] MinimalPngBytes() =>
    [
        0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A,
        0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52,
        0x00, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x01,
        0x08, 0x06, 0x00, 0x00, 0x00, 0x1F, 0x15, 0xC4,
        0x89, 0x00, 0x00, 0x00, 0x0A, 0x49, 0x44, 0x41,
        0x54, 0x78, 0x9C, 0x63, 0x00, 0x01, 0x00, 0x00,
        0x05, 0x00, 0x01, 0x0D, 0x0A, 0x2D, 0xB4, 0x00,
        0x00, 0x00, 0x00, 0x49, 0x45, 0x4E, 0x44, 0xAE,
        0x42, 0x60, 0x82,
    ];

    internal static byte[] MinimalDocxBytes()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(
                archive,
                "[Content_Types].xml",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/>
                </Types>
                """);
            WriteZipEntry(
                archive,
                "_rels/.rels",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>
                </Relationships>
                """);
            WriteZipEntry(
                archive,
                "word/document.xml",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
                  <w:body><w:p><w:r><w:t>Test</w:t></w:r></w:p></w:body>
                </w:document>
                """);
        }

        return memory.ToArray();
    }

    internal static byte[] MinimalPptxBytes()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(
                archive,
                "[Content_Types].xml",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/ppt/presentation.xml" ContentType="application/vnd.openxmlformats-officedocument.presentationml.presentation.main+xml"/>
                </Types>
                """);
            WriteZipEntry(
                archive,
                "_rels/.rels",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="ppt/presentation.xml"/>
                </Relationships>
                """);
            WriteZipEntry(
                archive,
                "ppt/presentation.xml",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <p:presentation xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"></p:presentation>
                """);
        }

        return memory.ToArray();
    }

    internal static byte[] MinimalXlsxBytes()
    {
        using var memory = new MemoryStream();
        using (var archive = new ZipArchive(memory, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteZipEntry(
                archive,
                "[Content_Types].xml",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                  <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                  <Default Extension="xml" ContentType="application/xml"/>
                  <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                </Types>
                """);
            WriteZipEntry(
                archive,
                "_rels/.rels",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                  <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                </Relationships>
                """);
            WriteZipEntry(
                archive,
                "xl/workbook.xml",
                """
                <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
                <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"></workbook>
                """);
        }

        return memory.ToArray();
    }

    internal static byte[] MinimalJpegBytes()
    {
        using var image = new Image<Rgb24>(1, 1);
        image[0, 0] = new Rgb24(255, 0, 0);
        using var memory = new MemoryStream();
        image.Save(memory, new JpegEncoder());
        return memory.ToArray();
    }

    internal static string WriteTempFile(byte[] content, string extension)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}{extension}");
        File.WriteAllBytes(path, content);
        return path;
    }

    private static void WriteZipEntry(ZipArchive archive, string name, string xml)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
        using var stream = entry.Open();
        stream.Write(Encoding.UTF8.GetBytes(xml));
    }
}

internal sealed class SubmissionMigratedHarness : IAsyncDisposable
{
    public SubmissionMigratedHarness(
        SubmissionEnabledPostgresWebApplicationFactory factory,
        HttpClient client,
        SpyQuarantineBlobStorage blobSpy,
        SpyTurnstileVerifier turnstileSpy,
        SubmissionTrace trace,
        SubmissionTestControls controls,
        SubmissionLogCapture logCapture,
        SubmissionAcceptanceTestCoordination testCoordination)
    {
        Factory = factory;
        Client = client;
        BlobSpy = blobSpy;
        TurnstileSpy = turnstileSpy;
        Trace = trace;
        Controls = controls;
        LogCapture = logCapture;
        TestCoordination = testCoordination;
    }

    public SubmissionEnabledPostgresWebApplicationFactory Factory { get; }

    public HttpClient Client { get; }

    public SpyQuarantineBlobStorage BlobSpy { get; }

    public SpyTurnstileVerifier TurnstileSpy { get; }

    public SubmissionTrace Trace { get; }

    public SubmissionTestControls Controls { get; }

    public SubmissionLogCapture LogCapture { get; }

    public SubmissionAcceptanceTestCoordination TestCoordination { get; }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }
}

/// <summary>
/// Integration-test coordination for acceptance/reconciliation barriers.
/// Registered only in the enabled submission harness; production DI leaves the optional dependency null.
/// </summary>
internal sealed class SubmissionAcceptanceTestCoordination : ISubmissionAcceptanceTestCoordination
{
    public ManualResetEventSlim? AfterApplicabilityLockSignal { get; set; }

    public ManualResetEventSlim? AfterApplicabilityLockBarrier { get; set; }

    public ManualResetEventSlim? AdvisoryLockAcquiredSignal { get; set; }

    public ManualResetEventSlim? AdvisoryLockContinueBarrier { get; set; }

    public ManualResetEventSlim? BlobLeaseAcquiredSignal { get; set; }

    public ManualResetEventSlim? BlobLeaseContinueBarrier { get; set; }

    public ManualResetEventSlim? BeforeAdvisoryLockSignal { get; set; }

    public ManualResetEventSlim? ExistsCheckStarted { get; set; }

    public ManualResetEventSlim? ExistsCheckContinueBarrier { get; set; }

    public ManualResetEventSlim? ReconciliationSessionOpened { get; set; }

    public ManualResetEventSlim? ReconciliationCommitBarrier { get; set; }

    public ManualResetEventSlim? ReconciliationDisposeBarrier { get; set; }

    public ManualResetEventSlim? TransportTerminateBarrier { get; set; }

    public ManualResetEventSlim? TransportTerminateEnteredSignal { get; set; }

    public ManualResetEventSlim? TransportRelinquishedSignal { get; set; }

    public int ReconciliationSessionsOpened;

    public int TransportTerminateEntries;

    public int TransportRelinquishedCount;

    public bool ThrowAmbiguousAfterTransactionOpen { get; set; }

    public SubmissionTestControls? Controls { get; set; }

    public bool ShouldStallTransportTerminate => TransportTerminateBarrier is not null;

    public void NotifyAfterApplicabilityLock(CancellationToken cancellationToken)
    {
        AfterApplicabilityLockSignal?.Set();
        WaitBarrier(AfterApplicabilityLockBarrier, cancellationToken);
    }

    public void NotifyAdvisoryLockAcquired(CancellationToken cancellationToken)
    {
        AdvisoryLockAcquiredSignal?.Set();
        WaitBarrier(AdvisoryLockContinueBarrier, cancellationToken);
    }

    public void AwaitBeforeDatabaseInsert(CancellationToken cancellationToken)
    {
        Controls?.AwaitInsertSaveBarrier(cancellationToken);
    }

    public void NotifyBlobLeaseAcquired(CancellationToken cancellationToken)
    {
        BlobLeaseAcquiredSignal?.Set();
        WaitBarrier(BlobLeaseContinueBarrier, cancellationToken);
    }

    public void NotifyBeforeAdvisoryLock(CancellationToken cancellationToken)
    {
        BeforeAdvisoryLockSignal?.Set();
        _ = cancellationToken;
    }

    public void AwaitBlobExistenceCheck(CancellationToken cancellationToken)
    {
        ExistsCheckStarted?.Set();
        WaitBarrier(ExistsCheckContinueBarrier, cancellationToken);
    }

    public void NotifyReconciliationSessionOpening(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref ReconciliationSessionsOpened);
        ReconciliationSessionOpened?.Set();
        _ = cancellationToken;
    }

    public void AwaitBeforeReconciliationCommit(CancellationToken cancellationToken) =>
        WaitBarrier(ReconciliationCommitBarrier, cancellationToken);

    public void AwaitBeforeReconciliationDispose(CancellationToken cancellationToken) =>
        WaitBarrier(ReconciliationDisposeBarrier, cancellationToken);

    public void NotifyTransportRelinquished()
    {
        Interlocked.Increment(ref TransportRelinquishedCount);
        TransportRelinquishedSignal?.Set();
    }

    public void NotifyTransportTerminateEntered(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref TransportTerminateEntries);
        TransportTerminateEnteredSignal?.Set();
        _ = cancellationToken;
    }

    public void AwaitTransportTerminate(CancellationToken cancellationToken) =>
        WaitBarrier(TransportTerminateBarrier, cancellationToken);

    public void MaybeThrowAmbiguousFailure()
    {
        if (ThrowAmbiguousAfterTransactionOpen)
        {
            throw new InvalidOperationException("forced ambiguous transport failure");
        }
    }

    public void Reset()
    {
        AfterApplicabilityLockSignal = null;
        AfterApplicabilityLockBarrier = null;
        AdvisoryLockAcquiredSignal = null;
        AdvisoryLockContinueBarrier = null;
        BlobLeaseAcquiredSignal = null;
        BlobLeaseContinueBarrier = null;
        BeforeAdvisoryLockSignal = null;
        ExistsCheckStarted = null;
        ExistsCheckContinueBarrier = null;
        ReconciliationSessionOpened = null;
        ReconciliationCommitBarrier = null;
        ReconciliationDisposeBarrier = null;
        TransportTerminateBarrier = null;
        TransportTerminateEnteredSignal = null;
        TransportRelinquishedSignal = null;
        ReconciliationSessionsOpened = 0;
        TransportTerminateEntries = 0;
        TransportRelinquishedCount = 0;
        ThrowAmbiguousAfterTransactionOpen = false;
    }

    private static void WaitBarrier(ManualResetEventSlim? barrier, CancellationToken cancellationToken)
    {
        if (barrier is null)
        {
            return;
        }

        while (!barrier.IsSet)
        {
            cancellationToken.ThrowIfCancellationRequested();
            barrier.Wait(TimeSpan.FromMilliseconds(50));
        }

        cancellationToken.ThrowIfCancellationRequested();
    }
}

internal sealed class SubmissionTestHostOptions
{
    public bool OverrideLaunchCapabilities { get; init; } = true;

    public bool UseSpyTurnstile { get; init; } = true;

    public bool UseSpyBlob { get; init; } = true;

    public bool FailNextInsert { get; init; }

    public bool FailBlobDelete { get; init; }

    public bool RejectPermits { get; init; }

    public bool CareerEnabled { get; init; } = true;

    public bool ServiceEnabled { get; init; } = true;

    public string? PrivacyPolicyVersion { get; init; }

    public IReadOnlyDictionary<string, string?> ExtraConfiguration { get; init; } =
        new Dictionary<string, string?>();

    public ISubmissionReferenceCodeGenerator? ReferenceCodes { get; init; }

    public HttpMessageHandler? TurnstileHttpHandler { get; init; }

    public bool EnableBlobEnumeration { get; init; }

    public bool CaptureLogs { get; init; } = true;

    public bool UseAlwaysVerifiedBlobReadiness { get; init; } = true;

    public bool UseKestrelListener { get; init; }

    public TimeProvider? TimeProvider { get; init; }

    public IQuarantineBlobStorage? BlobStorageOverride { get; init; }
}

internal sealed class SubmissionEnabledPostgresWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly SpyQuarantineBlobStorage _blobSpy;
    private readonly SpyTurnstileVerifier _turnstileSpy;
    private readonly SubmissionTrace _trace;
    private readonly SubmissionTestControls _controls;
    private readonly SubmissionLogCapture _logCapture;
    private readonly SubmissionAcceptanceTestCoordination _testCoordination;
    private readonly SubmissionTestHostOptions _options;
    private readonly string _harnessSpoolRoot =
        Path.Combine(Path.GetTempPath(), $"asq-harness-{Guid.NewGuid():N}");
    private IHost? _kestrelHost;

    public SubmissionEnabledPostgresWebApplicationFactory(
        string connectionString,
        SpyQuarantineBlobStorage blobSpy,
        SpyTurnstileVerifier turnstileSpy,
        SubmissionTrace trace,
        SubmissionTestControls controls,
        SubmissionLogCapture logCapture,
        SubmissionAcceptanceTestCoordination testCoordination,
        SubmissionTestHostOptions? options = null)
    {
        _connectionString = connectionString;
        _blobSpy = blobSpy;
        _turnstileSpy = turnstileSpy;
        _trace = trace;
        _controls = controls;
        _logCapture = logCapture;
        _testCoordination = testCoordination;
        _options = options ?? new SubmissionTestHostOptions();
        Directory.CreateDirectory(_harnessSpoolRoot);
    }

    public Uri? KestrelAddress { get; private set; }

    public override IServiceProvider Services => _kestrelHost?.Services ?? base.Services;

    protected override IHost CreateHost(IHostBuilder builder)
    {
        if (!_options.UseKestrelListener)
        {
            return base.CreateHost(builder);
        }

        var dummy = Microsoft.Extensions.Hosting.Host.CreateDefaultBuilder()
            .ConfigureWebHost(web =>
            {
                web.UseTestServer();
                web.Configure(_ => { });
            })
            .Build();

        builder.ConfigureWebHost(web =>
        {
            web.UseKestrel();
            web.UseUrls("http://127.0.0.1:0");
            web.UseSetting("HTTPS_PORT", string.Empty);
        });

        _kestrelHost = builder.Build();
        _kestrelHost.Start();
        var server = _kestrelHost.Services.GetRequiredService<Microsoft.AspNetCore.Hosting.Server.IServer>();
        var addresses = server.Features.Get<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>();
        KestrelAddress = new Uri(addresses!.Addresses.First());
        return dummy;
    }

    public override async ValueTask DisposeAsync()
    {
        Exception? spoolCleanupFailure = null;
        SqliteSpoolLedger? ledger = null;
        try
        {
            if (_kestrelHost is not null)
            {
                await _kestrelHost.StopAsync();
                _kestrelHost.Dispose();
                _kestrelHost = null;
            }

            await PrepareHarnessSpoolRootForDeletionAsync(capturedLedger: value => ledger = value);

            await base.DisposeAsync();
        }
        finally
        {
            try
            {
                ledger?.Dispose();
                await DeleteHarnessSpoolRootAsync();
            }
            catch (Exception exception)
            {
                spoolCleanupFailure = exception;
            }
        }

        if (spoolCleanupFailure is not null)
        {
            throw new InvalidOperationException(
                $"Failed to delete harness spool root '{_harnessSpoolRoot}'.",
                spoolCleanupFailure);
        }
    }

    internal string HarnessSpoolRoot => _harnessSpoolRoot;

    private async Task PrepareHarnessSpoolRootForDeletionAsync(Action<SqliteSpoolLedger?> capturedLedger)
    {
        try
        {
            var services = Services;
            capturedLedger(services.GetService<SqliteSpoolLedger>());
            var supervisor = services.GetService<SubmissionCleanupSupervisor>();
            if (supervisor is not null)
            {
                supervisor.BeginShutdown();
                await supervisor.DrainAsync(
                    SubmissionCleanupSupervisorHostedService.DrainBudget,
                    CancellationToken.None);
            }
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task DeleteHarnessSpoolRootAsync()
    {
        if (!Directory.Exists(_harnessSpoolRoot))
        {
            return;
        }

        const int attempts = 8;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                Directory.Delete(_harnessSpoolRoot, recursive: true);
                return;
            }
            catch (Exception exception) when (
                attempt < attempts
                && exception is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(25 * attempt));
            }
        }

        Directory.Delete(_harnessSpoolRoot, recursive: true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(
            $"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}",
            _connectionString);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var settings = SubmissionTestSupport.EnabledSubmissionConfiguration();
            settings["Submissions:TempSpool:RootPath"] = _harnessSpoolRoot;
            settings["Submissions:TempSpool:MinFreeSpaceBytes"] = "1";
            settings["Submissions:TempSpool:WalHeadroomBytes"] = "1";
            settings["Submissions:CareerApplications:Enabled"] = _options.CareerEnabled ? "true" : "false";
            settings["Submissions:ServiceRequests:Enabled"] = _options.ServiceEnabled ? "true" : "false";
            if (_options.PrivacyPolicyVersion is not null)
            {
                settings["Submissions:PrivacyPolicyVersion"] = _options.PrivacyPolicyVersion;
            }

            foreach (var (key, value) in _options.ExtraConfiguration)
            {
                settings[key] = value;
            }

            settings[$"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}"] =
                _connectionString;
            config.AddInMemoryCollection(settings);
        });

        builder.ConfigureServices(services =>
        {
            services.Configure<HostOptions>(options =>
                options.ShutdownTimeout = TimeSpan.FromSeconds(30));
        });

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton(_trace);
            services.AddSingleton(_controls);
            services.AddSingleton<ISubmissionAcceptanceTestCoordination>(_testCoordination);
            if (_options.TimeProvider is not null)
            {
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(_options.TimeProvider);
            }
            if (_options.CaptureLogs)
            {
                services.AddSingleton(_logCapture);
                services.AddSingleton<ILoggerProvider>(new SubmissionLogCaptureProvider(_logCapture));
            }

            services.AddSingleton<IStartupFilter>(new RequestBodyTraceStartupFilter(_trace, _controls));

            if (_options.OverrideLaunchCapabilities)
            {
                services.RemoveAll<ISubmissionLaunchCapabilities>();
                services.AddSingleton<ISubmissionLaunchCapabilities, TestSubmissionLaunchCapabilities>();
            }

            if (_options.RejectPermits)
            {
                services.RemoveAll<ISubmissionPermitGate>();
                services.AddSingleton<ISubmissionPermitGate>(new RejectingPermitGate(_trace));
            }
            else
            {
                SubmissionServiceDecoration.Decorate<ISubmissionPermitGate>(
                    services,
                    inner => new RecordingPermitGate(inner, _trace));
            }

            if (_options.UseSpyTurnstile)
            {
                services.RemoveAll<ITurnstileVerifier>();
                services.AddSingleton<ITurnstileVerifier>(_turnstileSpy);
            }
            else if (_options.TurnstileHttpHandler is not null)
            {
                services.RemoveAll<ITurnstileVerifier>();
                services.AddHttpClient<ITurnstileVerifier, CloudflareTurnstileVerifier>()
                    .ConfigurePrimaryHttpMessageHandler(() => _options.TurnstileHttpHandler);
            }

            SubmissionServiceDecoration.Decorate<ITurnstileVerifier>(
                services,
                inner => new TracingTurnstileVerifier(inner, _trace));

            if (_options.BlobStorageOverride is not null)
            {
                services.RemoveAll<IQuarantineBlobStorage>();
                services.AddSingleton(_options.BlobStorageOverride);
                services.AddSingleton<IQuarantineBlobStorage>(
                    new RecordingBlobStorage(_options.BlobStorageOverride, _trace, _controls));
            }
            else if (_options.UseSpyBlob)
            {
                _blobSpy.FailDelete = _options.FailBlobDelete;
                services.RemoveAll<IQuarantineBlobStorage>();
                services.AddSingleton<IQuarantineBlobStorage>(
                    new RecordingBlobStorage(_blobSpy, _trace, _controls));
            }

            if (_options.UseAlwaysVerifiedBlobReadiness)
            {
                // Spy/fake blob storage cannot pass the live private-container probe.
                services.RemoveAll<IQuarantineBlobReadiness>();
                services.AddSingleton<IQuarantineBlobReadiness>(provider =>
                    new AlwaysVerifiedQuarantineBlobReadiness(
                        provider.GetRequiredService<IHostEnvironment>()));
            }

            if (_options.ReferenceCodes is not null)
            {
                services.RemoveAll<ISubmissionReferenceCodeGenerator>();
                services.AddSingleton(_options.ReferenceCodes);
            }

            SubmissionServiceDecoration.Decorate<IApplicableOpportunityLookup>(
                services,
                inner => new RecordingOpportunityLookup(inner, _trace));
            SubmissionServiceDecoration.Decorate<IPublishedDepartmentServiceLookup>(
                services,
                inner => new RecordingDepartmentLookup(inner, _trace));
            SubmissionServiceDecoration.Decorate<ICareerApplicationAcceptanceStore>(
                services,
                inner => new RecordingCareerStore(inner, _trace, _controls, _options.FailNextInsert));
            SubmissionServiceDecoration.Decorate<IServiceRequestAcceptanceStore>(
                services,
                inner => new RecordingServiceStore(inner, _trace, _controls, _options.FailNextInsert));
            SubmissionServiceDecoration.Decorate<ISubmissionTempSpoolFactory>(
                services,
                inner => new RecordingTempSpoolFactory(inner, _trace));
        });
    }
}

internal sealed class QueuedReferenceCodeGenerator : ISubmissionReferenceCodeGenerator
{
    private readonly Queue<string> _codes;

    public QueuedReferenceCodeGenerator(params string[] codes)
    {
        _codes = new Queue<string>(codes);
    }

    public string Generate() => _codes.Dequeue();
}

internal sealed class TestSubmissionLaunchCapabilities : ISubmissionLaunchCapabilities
{
    public bool ScanResultProcessingIsReady => true;

    public bool ReceiptDeliveryIsReady => true;

    public bool InternalInboxIsReady => true;

    public bool MalwareScanningOperationsAreReady => true;

    public bool CostSuitabilityIsApproved => true;

    public bool PrivacyNoticeIsPublished => true;
}

internal sealed class SpyTurnstileVerifier : ITurnstileVerifier
{
    public int VerifyCount { get; private set; }

    public string? LastToken { get; private set; }

    public string? LastAction { get; private set; }

    public bool Fail { get; set; }

    public SubmissionException? Failure { get; set; }

    public Task VerifyAsync(string token, string expectedAction, CancellationToken cancellationToken)
    {
        VerifyCount++;
        LastToken = token;
        LastAction = expectedAction;
        if (Fail)
        {
            throw Failure ?? SubmissionException.Validation("The Turnstile token is invalid.");
        }

        return Task.CompletedTask;
    }
}

internal sealed class SpyQuarantineBlobStorage : IQuarantineBlobStorage
{
    private readonly bool _supportsEnumeration;
    private readonly Dictionary<string, DateTimeOffset> _staged = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MemoryBlobLease> _leases = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private readonly List<StagedBlobEvidence> _stageEvidence = [];

    public SpyQuarantineBlobStorage(bool supportsEnumeration = false)
    {
        _supportsEnumeration = supportsEnumeration;
    }

    public bool SupportsEnumeration => _supportsEnumeration;

    public string ProviderIdentity => "spy";

    public TimeProvider Time { get; set; } = TimeProvider.System;

    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromSeconds(60);

    public int StageCount { get; private set; }

    public int DeleteCount { get; private set; }

    public int ListPageCount { get; private set; }

    public int LeaseReleaseCalls;

    public int AcquireLeaseCount;

    public bool FailDelete { get; set; }

    public TimeSpan ExistsDelay { get; set; }

    public TimeSpan DeleteDelay { get; set; }

    public TimeSpan ReleaseDelay { get; set; }

    public TimeSpan DelayedDeleteCompletion { get; set; }

    public List<string> AcquiredLeaseOrder { get; } = [];

    public IReadOnlyList<string> StagedKeys
    {
        get
        {
            lock (_gate)
            {
                return [.. _staged.Keys];
            }
        }
    }

    public IReadOnlyDictionary<string, DateTimeOffset> Staged
    {
        get
        {
            lock (_gate)
            {
                return new Dictionary<string, DateTimeOffset>(_staged, StringComparer.Ordinal);
            }
        }
    }

    public IReadOnlyList<StagedBlobEvidence> StageEvidence => _stageEvidence;

    public string GenerateOpaqueStorageKey() => Guid.NewGuid().ToString("N");

    public Task<StagedBlob> StageAsync(
        Stream content,
        string contentType,
        string sha256Hex,
        string kind,
        string correlationId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        StageCount++;
        var key = GenerateOpaqueStorageKey();
        lock (_gate)
        {
            _staged[key] = Time.GetUtcNow();
        }

        _stageEvidence.Add(
            new StagedBlobEvidence
            {
                StorageKey = key,
                ContentType = contentType,
                Sha256Hex = sha256Hex,
                Kind = kind,
                CorrelationId = correlationId,
            });
        content.CopyTo(Stream.Null);
        return Task.FromResult(
            new StagedBlob
            {
                StorageKey = key,
                ContentType = contentType,
                SizeBytes = 0,
                Sha256Hex = sha256Hex,
            });
    }

    public Task StageKnownKeyAsync(string storageKey)
    {
        StageCount++;
        lock (_gate)
        {
            _staged[storageKey] = Time.GetUtcNow();
        }

        return Task.CompletedTask;
    }

    public Task DeleteIdempotentAsync(string storageKey, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DeleteCount++;
        if (FailDelete)
        {
            throw new InvalidOperationException("forced compensation failure");
        }

        lock (_gate)
        {
            if (_leases.TryGetValue(storageKey, out var lease)
                && lease.ExpiresAt > Time.GetUtcNow())
            {
                throw SubmissionException.DependencyUnavailable();
            }

            _staged.Remove(storageKey);
            _leases.Remove(storageKey);
        }

        return Task.CompletedTask;
    }

    public async Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken)
    {
        if (ExistsDelay > TimeSpan.Zero)
        {
            await Task.Delay(ExistsDelay, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return _staged.ContainsKey(storageKey);
        }
    }

    public Task<IQuarantineBlobLease> AcquireLeaseAsync(
        string storageKey,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref AcquireLeaseCount);
        lock (_gate)
        {
            if (!_staged.ContainsKey(storageKey))
            {
                throw SubmissionException.DependencyUnavailable();
            }

            PurgeExpiredLeases();
            if (_leases.TryGetValue(storageKey, out var existing)
                && existing.ExpiresAt > Time.GetUtcNow())
            {
                throw SubmissionException.DependencyUnavailable();
            }

            var lease = new MemoryBlobLease(this, storageKey, Time.GetUtcNow() + LeaseDuration);
            _leases[storageKey] = lease;
            AcquiredLeaseOrder.Add(storageKey);
            return Task.FromResult<IQuarantineBlobLease>(lease);
        }
    }

    public async Task DeleteWhileLeasedAsync(IQuarantineBlobLease lease, CancellationToken cancellationToken)
    {
        if (lease is not MemoryBlobLease memory)
        {
            throw SubmissionException.DependencyUnavailable();
        }

        if (DeleteDelay > TimeSpan.Zero)
        {
            try
            {
                await Task.Delay(DeleteDelay, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (DelayedDeleteCompletion > TimeSpan.Zero)
                {
                    _ = CompleteDeleteLaterAsync(memory.StorageKey, DelayedDeleteCompletion);
                }

                throw;
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (FailDelete)
        {
            throw new InvalidOperationException("forced leased delete failure");
        }

        DeleteCount++;
        lock (_gate)
        {
            PurgeExpiredLeases();
            if (!_leases.TryGetValue(memory.StorageKey, out var held) || !ReferenceEquals(held, memory))
            {
                throw SubmissionException.DependencyUnavailable();
            }

            _staged.Remove(memory.StorageKey);
            _leases.Remove(memory.StorageKey);
        }
    }

    public Task<QuarantineBlobListPage> ListPageAsync(
        string? continuationToken,
        int pageSize,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ListPageCount++;
        var effectivePageSize = Math.Clamp(pageSize, 1, 1000);
        var start = 0;
        if (!string.IsNullOrWhiteSpace(continuationToken)
            && (!int.TryParse(continuationToken, out start) || start < 0))
        {
            throw SubmissionException.DependencyUnavailable();
        }

        List<QuarantineBlobCandidate> all;
        lock (_gate)
        {
            all = _staged
                .OrderBy(item => item.Key, StringComparer.Ordinal)
                .Select(item => new QuarantineBlobCandidate
                {
                    StorageKey = item.Key,
                    LastModifiedUtc = item.Value,
                })
                .ToList();
        }

        if (start >= all.Count)
        {
            return Task.FromResult(
                new QuarantineBlobListPage
                {
                    Entries = [],
                    ContinuationToken = null,
                    EndOfListing = true,
                });
        }

        var slice = all.Skip(start).Take(effectivePageSize).ToArray();
        var next = start + slice.Length;
        var end = next >= all.Count;
        return Task.FromResult(
            new QuarantineBlobListPage
            {
                Entries = slice,
                ContinuationToken = end ? null : next.ToString(),
                EndOfListing = end,
            });
    }

    public void SetStagedAge(string storageKey, DateTimeOffset lastModifiedUtc)
    {
        lock (_gate)
        {
            _staged[storageKey] = lastModifiedUtc;
        }
    }

    public void RemoveBlobIgnoringLease(string storageKey)
    {
        lock (_gate)
        {
            _staged.Remove(storageKey);
        }
    }

    public void ExpireLeases()
    {
        lock (_gate)
        {
            foreach (var (key, lease) in _leases.ToArray())
            {
                if (lease.ExpiresAt <= Time.GetUtcNow() || lease.IsAbandonedUntilExpiry && lease.ExpiresAt <= Time.GetUtcNow())
                {
                    _leases.Remove(key);
                }
            }

            PurgeExpiredLeases();
        }
    }

    private async Task CompleteDeleteLaterAsync(string storageKey, TimeSpan delay)
    {
        try
        {
            await Task.Delay(delay);
            lock (_gate)
            {
                _staged.Remove(storageKey);
            }
        }
        catch
        {
        }
    }

    public bool HasActiveLease(string storageKey)
    {
        lock (_gate)
        {
            PurgeExpiredLeases();
            return _leases.TryGetValue(storageKey, out var lease)
                && lease.ExpiresAt > Time.GetUtcNow();
        }
    }

    internal void ReleaseLease(MemoryBlobLease lease)
    {
        lock (_gate)
        {
            if (_leases.TryGetValue(lease.StorageKey, out var held) && ReferenceEquals(held, lease))
            {
                _leases.Remove(lease.StorageKey);
            }
        }
    }

    private void PurgeExpiredLeases()
    {
        var now = Time.GetUtcNow();
        foreach (var (key, lease) in _leases.ToArray())
        {
            if (lease.IsAbandonedUntilExpiry && lease.ExpiresAt > now)
            {
                continue;
            }

            if (lease.ExpiresAt <= now)
            {
                _leases.Remove(key);
            }
        }
    }
}

internal sealed class MemoryBlobLease : IQuarantineBlobLease
{
    private readonly SpyQuarantineBlobStorage _owner;
    private int _abandoned;
    private int _released;
    private int _releaseCalls;

    public MemoryBlobLease(SpyQuarantineBlobStorage owner, string storageKey, DateTimeOffset expiresAt)
    {
        _owner = owner;
        StorageKey = storageKey;
        ExpiresAt = expiresAt;
    }

    public string StorageKey { get; }

    public DateTimeOffset ExpiresAt { get; }

    public bool IsAbandonedUntilExpiry => Volatile.Read(ref _abandoned) == 1;

    public int ReleaseCallCount => Volatile.Read(ref _releaseCalls);

    public void AbandonUntilExpiry() => Volatile.Write(ref _abandoned, 1);

    public Task ReleaseAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _releaseCalls);
        Interlocked.Increment(ref _owner.LeaseReleaseCalls);
        if (IsAbandonedUntilExpiry || Interlocked.Exchange(ref _released, 1) == 1)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }

        return ReleaseCoreAsync(cancellationToken);
    }

    private async Task ReleaseCoreAsync(CancellationToken cancellationToken)
    {
        if (_owner.ReleaseDelay > TimeSpan.Zero)
        {
            await Task.Delay(_owner.ReleaseDelay, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        _owner.ReleaseLease(this);
    }

    public async ValueTask DisposeAsync()
    {
        if (!IsAbandonedUntilExpiry && Volatile.Read(ref _released) == 0)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));
                await ReleaseAsync(cts.Token);
            }
            catch
            {
                AbandonUntilExpiry();
            }
        }
    }
}

internal sealed class StagedBlobEvidence
{
    public required string StorageKey { get; init; }

    public required string ContentType { get; init; }

    public required string Sha256Hex { get; init; }

    public required string Kind { get; init; }

    public required string CorrelationId { get; init; }
}

internal sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private DateTimeOffset _utcNow = utcNow;

    public void Advance(TimeSpan delta) => _utcNow += delta;

    public override DateTimeOffset GetUtcNow() => _utcNow;
}
