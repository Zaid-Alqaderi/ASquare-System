using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SubmissionsFoundationPostgreSqlTests
{
    private const string ValidFingerprint =
        "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private const string ValidChecksum =
        "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";

    private static readonly Guid OpportunityId =
        Guid.Parse("77777777-7777-7777-7777-777777777701");

    private static readonly Guid ServiceRequestId =
        Guid.Parse("88888888-8888-8888-8888-888888888801");

    private static readonly Guid CareerApplicationId =
        Guid.Parse("99999999-9999-9999-9999-999999999901");

    private readonly PostgreSqlFixture _fixture;

    public SubmissionsFoundationPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Submission_foundation_tables_exist_and_generic_submissions_table_does_not()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        Assert.True(await TableExistsAsync(dbContext, "career_applications"));
        Assert.True(await TableExistsAsync(dbContext, "cv_files"));
        Assert.True(await TableExistsAsync(dbContext, "service_requests"));
        Assert.True(await TableExistsAsync(dbContext, "service_request_attachments"));
        Assert.True(await TableExistsAsync(dbContext, "career_application_status_history"));
        Assert.True(await TableExistsAsync(dbContext, "service_request_status_history"));
        Assert.True(await TableExistsAsync(dbContext, "notification_outbox"));
        Assert.False(await TableExistsAsync(dbContext, "submissions"));
    }

    [Fact]
    public async Task Matching_department_and_service_service_request_insert_succeeds()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                ServiceRequestId,
                "ASQ-0123-4567-89AB-CDEF",
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa11"),
                DepartmentSeedData.ItSolutionsId,
                ServiceSeedData.SoftwareEngineeringId));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        var stored = await dbContext.Set<ServiceRequest>()
            .AsNoTracking()
            .SingleAsync(CancellationToken.None);
        Assert.Equal(ServiceRequestId, stored.Id);
        Assert.Equal(ServiceSeedData.SoftwareEngineeringId, stored.ServiceId);
        Assert.Equal(DepartmentSeedData.ItSolutionsId, stored.DepartmentId);
    }

    [Fact]
    public async Task Mismatched_service_department_composite_fk_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                ServiceRequestId,
                "ASQ-0123-4567-89AB-CDEF",
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa12"),
                DepartmentSeedData.MarketingId,
                ServiceSeedData.SoftwareEngineeringId));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Contains(
            "FK_service_requests_services_service_id_department_id",
            exception.InnerException!.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Duplicate_idempotency_key_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var idempotencyKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa13");
        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                Guid.Parse("88888888-8888-8888-8888-888888888802"),
                "ASQ-0123-4567-89AB-CDE0",
                idempotencyKey,
                DepartmentSeedData.ItSolutionsId,
                ServiceSeedData.SoftwareEngineeringId));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                Guid.Parse("88888888-8888-8888-8888-888888888803"),
                "ASQ-0123-4567-89AB-CDE1",
                idempotencyKey,
                DepartmentSeedData.ItSolutionsId,
                ServiceSeedData.TechnicalSolutionsId));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal("23505", postgresException.SqlState);
        Assert.Contains(
            "ix_service_requests_idempotency_key",
            postgresException.ConstraintName ?? postgresException.MessageText,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Duplicate_reference_code_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        const string referenceCode = "ASQ-0123-4567-89AB-CDE2";
        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                Guid.Parse("88888888-8888-8888-8888-888888888804"),
                referenceCode,
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa14"),
                DepartmentSeedData.ItSolutionsId,
                ServiceSeedData.SoftwareEngineeringId));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                Guid.Parse("88888888-8888-8888-8888-888888888805"),
                referenceCode,
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa15"),
                DepartmentSeedData.ItSolutionsId,
                ServiceSeedData.TechnicalSolutionsId));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal("23505", postgresException.SqlState);
        Assert.Contains(
            "ix_service_requests_reference_code",
            postgresException.ConstraintName ?? postgresException.MessageText,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Career_status_history_cannot_reference_service_request_id()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                ServiceRequestId,
                "ASQ-0123-4567-89AB-CDE3",
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa16"),
                DepartmentSeedData.ItSolutionsId,
                ServiceSeedData.SoftwareEngineeringId));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        dbContext.Set<CareerApplicationStatusHistory>().Add(
            new CareerApplicationStatusHistory
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb01"),
                CareerApplicationId = ServiceRequestId,
                PreviousBusinessStatus = null,
                NewBusinessStatus = CareerApplicationBusinessStatuses.Submitted,
                ChangedAt = DepartmentSeedData.SeedTimestamp,
                ReviewerSubject = "system",
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Contains(
            "FK_career_application_status_history_career_applications",
            exception.InnerException!.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cv_file_size_above_limit_fails_check()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        await SeedCareerApplicationAsync(dbContext);

        dbContext.Set<CvFile>().Add(
            new CvFile
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb02"),
                ApplicationId = CareerApplicationId,
                OriginalFilename = "resume.pdf",
                StorageKey = "cv/oversize.pdf",
                ContentType = "application/pdf",
                SizeBytes = 10_000_001,
                Checksum = ValidChecksum,
                ScanStatus = FileScanStatuses.Pending,
                UploadedAt = DepartmentSeedData.SeedTimestamp,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal("23514", postgresException.SqlState);
        Assert.Contains(
            "ck_cv_files_size_bytes",
            postgresException.ConstraintName ?? postgresException.MessageText,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Attachment_size_above_limit_fails_check()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                ServiceRequestId,
                "ASQ-0123-4567-89AB-CDE4",
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa17"),
                DepartmentSeedData.ItSolutionsId,
                ServiceSeedData.SoftwareEngineeringId));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        dbContext.Set<ServiceRequestAttachment>().Add(
            new ServiceRequestAttachment
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb03"),
                ServiceRequestId = ServiceRequestId,
                OriginalFilename = "brief.pdf",
                StorageKey = "attachments/oversize.pdf",
                ContentType = "application/pdf",
                SizeBytes = 20_000_001,
                Checksum = ValidChecksum,
                ScanStatus = FileScanStatuses.Pending,
                UploadedAt = DepartmentSeedData.SeedTimestamp,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal("23514", postgresException.SqlState);
        Assert.Contains(
            "ck_service_request_attachments_size_bytes",
            postgresException.ConstraintName ?? postgresException.MessageText,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Outbox_negative_attempt_count_fails_check()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<NotificationOutbox>().Add(
            new NotificationOutbox
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb04"),
                NotificationType = "ServiceRequestReceived",
                Recipient = "ops@example.com",
                AggregateType = NotificationAggregateTypes.ServiceRequest,
                AggregateId = ServiceRequestId,
                PayloadJson = """{"ok":true}""",
                Status = NotificationOutboxStatuses.Pending,
                AttemptCount = -1,
                NextAttemptAt = DepartmentSeedData.SeedTimestamp,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        var postgresException = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal("23514", postgresException.SqlState);
        Assert.Contains(
            "ck_notification_outbox_attempt_count_nonnegative",
            postgresException.ConstraintName ?? postgresException.MessageText,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Required_fks_to_opportunity_and_department_succeed()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        await SeedCareerApplicationAsync(dbContext);

        dbContext.Set<ServiceRequest>().Add(
            CreateServiceRequest(
                ServiceRequestId,
                "ASQ-0123-4567-89AB-CDE5",
                Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa18"),
                DepartmentSeedData.ItSolutionsId,
                serviceId: null));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(1, await dbContext.Set<CareerApplication>().CountAsync(CancellationToken.None));
        Assert.Equal(1, await dbContext.Set<ServiceRequest>().CountAsync(CancellationToken.None));
        Assert.Equal(
            OpportunityId,
            await dbContext.Set<CareerApplication>()
                .Select(application => application.OpportunityId)
                .SingleAsync(CancellationToken.None));
        Assert.Equal(
            DepartmentSeedData.ItSolutionsId,
            await dbContext.Set<ServiceRequest>()
                .Select(request => request.DepartmentId)
                .SingleAsync(CancellationToken.None));
    }

    private static async Task SeedCareerApplicationAsync(PublicWebsiteDbContext dbContext)
    {
        dbContext.Set<CareerOpportunity>().Add(
            new CareerOpportunity
            {
                Id = OpportunityId,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Submission Foundation Opportunity",
                Slug = "submission-foundation-opportunity",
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
        dbContext.Set<CareerApplication>().Add(
            new CareerApplication
            {
                Id = CareerApplicationId,
                ReferenceCode = "ASQ-ABCD-EFGH-2345-6789",
                IdempotencyKey = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa19"),
                RequestFingerprint = ValidFingerprint,
                OpportunityId = OpportunityId,
                ApplicantName = "Applicant",
                Email = "applicant@example.com",
                SecurityStatus = SubmissionSecurityStatuses.PendingScan,
                BusinessStatus = null,
                PrivacyConsentAt = DepartmentSeedData.SeedTimestamp,
                PrivacyPolicyVersion = "2026-08-01",
                CreatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync(CancellationToken.None);
    }

    private static ServiceRequest CreateServiceRequest(
        Guid id,
        string referenceCode,
        Guid idempotencyKey,
        Guid departmentId,
        Guid? serviceId) =>
        new()
        {
            Id = id,
            ReferenceCode = referenceCode,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = ValidFingerprint,
            DepartmentId = departmentId,
            ServiceId = serviceId,
            RequesterName = "Requester",
            Email = "requester@example.com",
            RequestTitle = "Need help",
            DetailedDescription = "Detailed description for foundation constraint proof.",
            SecurityStatus = SubmissionSecurityStatuses.PendingScan,
            BusinessStatus = null,
            PrivacyConsentAt = DepartmentSeedData.SeedTimestamp,
            PrivacyPolicyVersion = "2026-08-01",
            CreatedAt = DepartmentSeedData.SeedTimestamp,
        };

    private static async Task<bool> TableExistsAsync(
        PublicWebsiteDbContext dbContext,
        string tableName)
    {
        await dbContext.Database.OpenConnectionAsync(CancellationToken.None);
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT to_regclass(@table_name) IS NOT NULL;";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "table_name";
        parameter.Value = $"public.{tableName}";
        command.Parameters.Add(parameter);
        return (bool)(await command.ExecuteScalarAsync(CancellationToken.None))!;
    }
}
