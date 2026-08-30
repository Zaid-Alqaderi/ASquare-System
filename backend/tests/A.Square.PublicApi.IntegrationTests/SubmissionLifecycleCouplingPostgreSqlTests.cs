using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionLifecycleCouplingPostgreSqlTests
{
    private const string ValidFingerprint =
        "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private const string CouplingCareer =
        "ck_career_applications_security_business_coupling";

    private const string CouplingService =
        "ck_service_requests_security_business_coupling";

    private static readonly Guid OpportunityId =
        Guid.Parse("77777777-7777-7777-7777-7777777777aa");

    private static readonly string[] NonCleanSecurityStatuses =
    [
        SubmissionSecurityStatuses.PendingScan,
        SubmissionSecurityStatuses.SecurityRejected,
        SubmissionSecurityStatuses.ScanFailed,
    ];

    private static int _referenceSequence;

    private readonly PostgreSqlFixture _fixture;

    public SubmissionLifecycleCouplingPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    public static IEnumerable<object[]> CareerNonCleanWithBusinessCases()
    {
        foreach (var security in NonCleanSecurityStatuses)
        {
            foreach (var business in CareerApplicationBusinessStatuses.All)
            {
                yield return [security, business];
            }
        }
    }

    public static IEnumerable<object[]> ServiceNonCleanWithBusinessCases()
    {
        foreach (var security in NonCleanSecurityStatuses)
        {
            foreach (var business in ServiceRequestBusinessStatuses.All)
            {
                yield return [security, business];
            }
        }
    }

    public static IEnumerable<object[]> NonCleanSecurityStatusCases() =>
        NonCleanSecurityStatuses.Select(status => new object[] { status });

    public static IEnumerable<object[]> CareerCleanBusinessCases() =>
        CareerApplicationBusinessStatuses.All.Select(status => new object[] { status });

    public static IEnumerable<object[]> ServiceCleanBusinessCases() =>
        ServiceRequestBusinessStatuses.All.Select(status => new object[] { status });

    [Theory]
    [MemberData(nameof(CareerNonCleanWithBusinessCases))]
    public async Task Career_application_rejects_non_clean_security_with_business_status(
        string securityStatus,
        string businessStatus)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await EnsureOpportunityAsync(dbContext);

        dbContext.Set<CareerApplication>().Add(
            CreateCareerApplication(
                Guid.NewGuid(),
                NextReferenceCode(),
                Guid.NewGuid(),
                securityStatus,
                businessStatus));

        await AssertCouplingFailureAsync(dbContext, CouplingCareer);
    }

    [Theory]
    [MemberData(nameof(ServiceNonCleanWithBusinessCases))]
    public async Task Service_request_rejects_non_clean_security_with_business_status(
        string securityStatus,
        string businessStatus)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                Guid.NewGuid(),
                NextReferenceCode(),
                Guid.NewGuid(),
                securityStatus,
                businessStatus,
                serviceId: ServiceSeedData.SoftwareEngineeringId));

        await AssertCouplingFailureAsync(dbContext, CouplingService);
    }

    [Fact]
    public async Task Career_application_rejects_clean_with_null_business_status()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await EnsureOpportunityAsync(dbContext);

        dbContext.Set<CareerApplication>().Add(
            CreateCareerApplication(
                Guid.NewGuid(),
                NextReferenceCode(),
                Guid.NewGuid(),
                SubmissionSecurityStatuses.Clean,
                businessStatus: null));

        await AssertCouplingFailureAsync(dbContext, CouplingCareer);
    }

    [Fact]
    public async Task Service_request_rejects_clean_with_null_business_status()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                Guid.NewGuid(),
                NextReferenceCode(),
                Guid.NewGuid(),
                SubmissionSecurityStatuses.Clean,
                businessStatus: null,
                serviceId: null));

        await AssertCouplingFailureAsync(dbContext, CouplingService);
    }

    [Theory]
    [MemberData(nameof(NonCleanSecurityStatusCases))]
    public async Task Career_application_accepts_non_clean_with_null_business_status(string securityStatus)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await EnsureOpportunityAsync(dbContext);

        var id = Guid.NewGuid();
        dbContext.Set<CareerApplication>().Add(
            CreateCareerApplication(
                id,
                NextReferenceCode(),
                Guid.NewGuid(),
                securityStatus,
                businessStatus: null));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await dbContext.Set<CareerApplication>()
            .AsNoTracking()
            .SingleAsync(application => application.Id == id, CancellationToken.None);
        Assert.Equal(securityStatus, stored.SecurityStatus);
        Assert.Null(stored.BusinessStatus);
    }

    [Theory]
    [MemberData(nameof(NonCleanSecurityStatusCases))]
    public async Task Service_request_accepts_non_clean_with_null_business_status(string securityStatus)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var id = Guid.NewGuid();
        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                id,
                NextReferenceCode(),
                Guid.NewGuid(),
                securityStatus,
                businessStatus: null,
                serviceId: ServiceSeedData.SoftwareEngineeringId));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await dbContext.Set<ServiceRequest>()
            .AsNoTracking()
            .SingleAsync(request => request.Id == id, CancellationToken.None);
        Assert.Equal(securityStatus, stored.SecurityStatus);
        Assert.Null(stored.BusinessStatus);
    }

    [Theory]
    [MemberData(nameof(CareerCleanBusinessCases))]
    public async Task Career_application_accepts_clean_with_business_status(string businessStatus)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await EnsureOpportunityAsync(dbContext);

        var id = Guid.NewGuid();
        dbContext.Set<CareerApplication>().Add(
            CreateCareerApplication(
                id,
                NextReferenceCode(),
                Guid.NewGuid(),
                SubmissionSecurityStatuses.Clean,
                businessStatus));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await dbContext.Set<CareerApplication>()
            .AsNoTracking()
            .SingleAsync(application => application.Id == id, CancellationToken.None);
        Assert.Equal(SubmissionSecurityStatuses.Clean, stored.SecurityStatus);
        Assert.Equal(businessStatus, stored.BusinessStatus);
    }

    [Theory]
    [MemberData(nameof(ServiceCleanBusinessCases))]
    public async Task Service_request_accepts_clean_with_selected_service_and_business_status(
        string businessStatus)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var id = Guid.NewGuid();
        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                id,
                NextReferenceCode(),
                Guid.NewGuid(),
                SubmissionSecurityStatuses.Clean,
                businessStatus,
                serviceId: ServiceSeedData.SoftwareEngineeringId));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await dbContext.Set<ServiceRequest>()
            .AsNoTracking()
            .SingleAsync(request => request.Id == id, CancellationToken.None);
        Assert.Equal(SubmissionSecurityStatuses.Clean, stored.SecurityStatus);
        Assert.Equal(businessStatus, stored.BusinessStatus);
        Assert.Equal(ServiceSeedData.SoftwareEngineeringId, stored.ServiceId);
    }

    [Fact]
    public async Task Service_request_accepts_clean_submitted_zero_attachment_without_service()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var id = Guid.NewGuid();
        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                id,
                NextReferenceCode(),
                Guid.NewGuid(),
                SubmissionSecurityStatuses.Clean,
                ServiceRequestBusinessStatuses.Submitted,
                serviceId: null));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await dbContext.Set<ServiceRequest>()
            .AsNoTracking()
            .SingleAsync(request => request.Id == id, CancellationToken.None);
        Assert.Equal(SubmissionSecurityStatuses.Clean, stored.SecurityStatus);
        Assert.Equal(ServiceRequestBusinessStatuses.Submitted, stored.BusinessStatus);
        Assert.Null(stored.ServiceId);
    }

    [Fact]
    public async Task Service_request_accepts_clean_submitted_with_clean_attachment()
    {
        const string originalFilename = "brief.pdf";
        const string storageKey = "quarantine/lifecycle-clean-attachment.pdf";
        const string contentType = "application/pdf";
        const long sizeBytes = 1_024;
        const string checksum =
            "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

        var requestId = Guid.Parse("88888888-8888-8888-8888-8888888888aa");
        var attachmentId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbaa");
        var idempotencyKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa21");
        var referenceCode = NextReferenceCode();

        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var writeScope = harness.Factory.Services.CreateAsyncScope())
        {
            var writeContext = writeScope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

            writeContext.Set<ServiceRequest>().Add(
                CreateServiceRequest(
                    requestId,
                    referenceCode,
                    idempotencyKey,
                    SubmissionSecurityStatuses.Clean,
                    ServiceRequestBusinessStatuses.Submitted,
                    serviceId: ServiceSeedData.SoftwareEngineeringId));
            writeContext.Set<ServiceRequestAttachment>().Add(
                new ServiceRequestAttachment
                {
                    Id = attachmentId,
                    ServiceRequestId = requestId,
                    OriginalFilename = originalFilename,
                    StorageKey = storageKey,
                    ContentType = contentType,
                    SizeBytes = sizeBytes,
                    Checksum = checksum,
                    ScanStatus = FileScanStatuses.Clean,
                    ScannedAt = DepartmentSeedData.SeedTimestamp,
                    UploadedAt = DepartmentSeedData.SeedTimestamp,
                });

            await writeContext.SaveChangesAsync(CancellationToken.None);
        }

        await using var readScope = harness.Factory.Services.CreateAsyncScope();
        var readContext = readScope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var storedRequest = await readContext.Set<ServiceRequest>()
            .AsNoTracking()
            .SingleAsync(request => request.Id == requestId, CancellationToken.None);
        var storedAttachments = await readContext.Set<ServiceRequestAttachment>()
            .AsNoTracking()
            .Where(attachment => attachment.ServiceRequestId == requestId)
            .ToListAsync(CancellationToken.None);

        Assert.Equal(SubmissionSecurityStatuses.Clean, storedRequest.SecurityStatus);
        Assert.Equal(ServiceRequestBusinessStatuses.Submitted, storedRequest.BusinessStatus);
        Assert.Equal(DepartmentSeedData.ItSolutionsId, storedRequest.DepartmentId);
        Assert.Equal(ServiceSeedData.SoftwareEngineeringId, storedRequest.ServiceId);
        Assert.Equal(referenceCode, storedRequest.ReferenceCode);
        Assert.Equal(idempotencyKey, storedRequest.IdempotencyKey);

        var storedAttachment = Assert.Single(storedAttachments);
        Assert.Equal(attachmentId, storedAttachment.Id);
        Assert.Equal(requestId, storedAttachment.ServiceRequestId);
        Assert.Equal(originalFilename, storedAttachment.OriginalFilename);
        Assert.Equal(storageKey, storedAttachment.StorageKey);
        Assert.Equal(contentType, storedAttachment.ContentType);
        Assert.Equal(sizeBytes, storedAttachment.SizeBytes);
        Assert.Equal(checksum, storedAttachment.Checksum);
        Assert.Equal(FileScanStatuses.Clean, storedAttachment.ScanStatus);
        Assert.Equal(DepartmentSeedData.SeedTimestamp, storedAttachment.ScannedAt);
        Assert.Equal(DepartmentSeedData.SeedTimestamp, storedAttachment.UploadedAt);
    }

    [Fact]
    public async Task Coupling_constraints_exist_on_both_submission_tables()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);

        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT c.conrelid::regclass::text AS table_name, c.conname, pg_get_constraintdef(c.oid)
            FROM pg_constraint c
            WHERE c.contype = 'c'
              AND c.conname IN (
                'ck_career_applications_security_business_coupling',
                'ck_service_requests_security_business_coupling')
            ORDER BY c.conname;
            """;

        var rows = new List<(string Table, string Name, string Definition)>();
        await using var reader = await command.ExecuteReaderAsync(CancellationToken.None);
        while (await reader.ReadAsync(CancellationToken.None))
        {
            rows.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }

        Assert.Equal(2, rows.Count);
        Assert.Contains(
            rows,
            row => row.Name == CouplingCareer
                && row.Table.Contains("career_applications", StringComparison.Ordinal)
                && row.Definition.Contains("Clean", StringComparison.Ordinal)
                && row.Definition.Contains("IS NOT NULL", StringComparison.Ordinal)
                && row.Definition.Contains("IS NULL", StringComparison.Ordinal));
        Assert.Contains(
            rows,
            row => row.Name == CouplingService
                && row.Table.Contains("service_requests", StringComparison.Ordinal)
                && row.Definition.Contains("Clean", StringComparison.Ordinal)
                && row.Definition.Contains("IS NOT NULL", StringComparison.Ordinal)
                && row.Definition.Contains("IS NULL", StringComparison.Ordinal));
    }

    private static async Task AssertCouplingFailureAsync(
        PublicWebsiteDbContext dbContext,
        string constraintName)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal("23514", postgresException.SqlState);
        Assert.Contains(
            constraintName,
            postgresException.ConstraintName ?? postgresException.MessageText,
            StringComparison.Ordinal);
    }

    private static async Task EnsureOpportunityAsync(PublicWebsiteDbContext dbContext)
    {
        if (await dbContext.Set<CareerOpportunity>()
                .AnyAsync(opportunity => opportunity.Id == OpportunityId, CancellationToken.None))
        {
            return;
        }

        dbContext.Set<CareerOpportunity>().Add(
            new CareerOpportunity
            {
                Id = OpportunityId,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Lifecycle Coupling Opportunity",
                Slug = "lifecycle-coupling-opportunity",
                Summary = "Summary",
                Description = "Description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = DepartmentSeedData.SeedTimestamp,
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    private static CareerApplication CreateCareerApplication(
        Guid id,
        string referenceCode,
        Guid idempotencyKey,
        string securityStatus,
        string? businessStatus) =>
        new()
        {
            Id = id,
            ReferenceCode = referenceCode,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = ValidFingerprint,
            OpportunityId = OpportunityId,
            ApplicantName = "Applicant",
            Email = "applicant@example.com",
            SecurityStatus = securityStatus,
            BusinessStatus = businessStatus,
            PrivacyConsentAt = DepartmentSeedData.SeedTimestamp,
            PrivacyPolicyVersion = "2026-08-01",
            CreatedAt = DepartmentSeedData.SeedTimestamp,
        };

    private static ServiceRequest CreateServiceRequest(
        Guid id,
        string referenceCode,
        Guid idempotencyKey,
        string securityStatus,
        string? businessStatus,
        Guid? serviceId) =>
        new()
        {
            Id = id,
            ReferenceCode = referenceCode,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = ValidFingerprint,
            DepartmentId = DepartmentSeedData.ItSolutionsId,
            ServiceId = serviceId,
            RequesterName = "Requester",
            Email = "requester@example.com",
            RequestTitle = "Need help",
            DetailedDescription = "Detailed description for lifecycle coupling proof.",
            SecurityStatus = securityStatus,
            BusinessStatus = businessStatus,
            PrivacyConsentAt = DepartmentSeedData.SeedTimestamp,
            PrivacyPolicyVersion = "2026-08-01",
            CreatedAt = DepartmentSeedData.SeedTimestamp,
        };

    private static string NextReferenceCode()
    {
        var sequence = Interlocked.Increment(ref _referenceSequence);
        Span<char> encoded = stackalloc char[16];
        const string alphabet = SubmissionReferenceCodes.Alphabet;
        var value = (ulong)sequence;
        for (var index = encoded.Length - 1; index >= 0; index--)
        {
            encoded[index] = alphabet[(int)(value % 32)];
            value /= 32;
        }

        return string.Concat(
            "ASQ-",
            new string(encoded[..4]),
            "-",
            new string(encoded[4..8]),
            "-",
            new string(encoded[8..12]),
            "-",
            new string(encoded[12..16]));
    }
}
