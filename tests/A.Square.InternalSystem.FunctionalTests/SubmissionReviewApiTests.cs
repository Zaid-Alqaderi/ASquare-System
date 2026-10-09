using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Website.Submissions.Domain;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class SubmissionReviewApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";
    private const string OpenOpportunitySlug = "software-engineering-and-web-intern";
    private const string ListRoot = "/api/v1/submissions";

    [Theory]
    [InlineData("/api/v1/submissions/career-applications")]
    [InlineData("/api/v1/submissions/service-requests")]
    [InlineData("/api/v1/submissions/meeting-bookings")]
    [InlineData("/api/v1/submissions/career-applications/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/submissions/service-requests/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/submissions/meeting-bookings/00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/v1/submissions/career-applications/00000000-0000-0000-0000-000000000001/cv")]
    [InlineData("/api/v1/submissions/service-requests/00000000-0000-0000-0000-000000000001/attachments/00000000-0000-0000-0000-000000000002")]
    public async Task Unauthenticated_reads_are_rejected(string url)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(url, cancellationToken)).StatusCode);
    }

    [Theory]
    [InlineData("career-applications")]
    [InlineData("service-requests")]
    [InlineData("meeting-bookings")]
    public async Task Unauthenticated_status_change_is_rejected(string route)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();

        using var response = await anonymous.PostAsJsonAsync(
            $"{ListRoot}/{route}/00000000-0000-0000-0000-000000000001/status",
            new { status = "Accepted" },
            cancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Inactive_employee_is_forbidden()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var inactive = await SeedEmployeeAsync(EmploymentStatus.Deactivated);
        using var client = Client(inactive).CreateClient();

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"{ListRoot}/career-applications", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Active_employee_without_review_membership_is_forbidden()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync();
        using var client = Client(employee).CreateClient();

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"{ListRoot}/career-applications", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Administration_committee_member_cannot_change_status()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var reviewer = await SeedEmployeeAsync(committeeMember: true);
        using var client = Client(reviewer).CreateClient();

        using var response = await client.PostAsJsonAsync(
            $"{ListRoot}/career-applications/{Guid.NewGuid():D}/status",
            new { status = CareerApplicationBusinessStatuses.Shortlisted },
            cancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Global_administration_can_manage_career_and_service_submissions_but_not_meeting_bookings()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var administrator = await SeedEmployeeAsync(roleId: FoundationReferenceData.Roles.AdministrationId);
        var application = await SeedCareerApplicationAsync(
            DateTimeOffset.UtcNow.AddMinutes(-2),
            CareerApplicationBusinessStatuses.Submitted);
        var serviceRequest = await SeedServiceRequestAsync(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            ServiceRequestBusinessStatuses.Submitted,
            factory,
            Encoding.UTF8.GetBytes("administration-service-request"));
        using var client = Client(administrator).CreateClient();

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"{ListRoot}/career-applications", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync(
                $"{ListRoot}/career-applications/{application.Id}/status",
                new { status = CareerApplicationBusinessStatuses.UnderReview },
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"{ListRoot}/service-requests", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.PostAsJsonAsync(
                $"{ListRoot}/service-requests/{serviceRequest.Id}/status",
                new { status = ServiceRequestBusinessStatuses.InReview },
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"{ListRoot}/meeting-bookings", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Department_head_sees_and_opens_only_their_own_departments_service_requests()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var head = await SeedEmployeeAsync(
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var ownRequest = await SeedServiceRequestAsync(
            DateTimeOffset.UtcNow.AddMinutes(-2),
            ServiceRequestBusinessStatuses.Submitted,
            factory,
            Encoding.UTF8.GetBytes("own-department-service-request"),
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var otherRequest = await SeedServiceRequestAsync(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            ServiceRequestBusinessStatuses.Submitted,
            factory,
            Encoding.UTF8.GetBytes("other-department-service-request"),
            departmentId: FoundationReferenceData.Departments.ItSolutionsId);
        using var client = Client(head).CreateClient();

        // The suite seeds other service requests concurrently, so assert membership rather than an exact count.
        var list = await GetJsonAsync(client, $"{ListRoot}/service-requests?pageSize=100", cancellationToken);
        var ids = list.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ToArray();
        Assert.Contains(ownRequest.Id, ids);
        Assert.DoesNotContain(otherRequest.Id, ids);

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"{ListRoot}/service-requests/{ownRequest.Id}", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"{ListRoot}/service-requests/{otherRequest.Id}", cancellationToken)).StatusCode);

        var ownAttachmentId = await AttachmentIdAsync(ownRequest.Id);
        var otherAttachmentId = await AttachmentIdAsync(otherRequest.Id);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync(
                $"{ListRoot}/service-requests/{ownRequest.Id}/attachments/{ownAttachmentId}",
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync(
                $"{ListRoot}/service-requests/{otherRequest.Id}/attachments/{otherAttachmentId}",
                cancellationToken)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync(
                $"{ListRoot}/service-requests/{ownRequest.Id}/status",
                new { status = ServiceRequestBusinessStatuses.InReview },
                cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Department_head_sees_and_opens_only_their_own_departments_career_applications()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var head = await SeedEmployeeAsync(
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            departmentId: FoundationReferenceData.Departments.ItSolutionsId);
        var ownApplication = await SeedCareerApplicationAsync(
            DateTimeOffset.UtcNow.AddMinutes(-2),
            CareerApplicationBusinessStatuses.Submitted);
        var otherOpportunityId = await SeedCareerOpportunityAsync(FoundationReferenceData.Departments.MarketingId);
        var otherApplication = await SeedCareerApplicationAsync(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            CareerApplicationBusinessStatuses.Submitted,
            opportunityId: otherOpportunityId);
        using var client = Client(head).CreateClient();

        // The suite seeds other career applications concurrently against the same shared opportunity, so assert
        // membership rather than an exact count.
        var list = await GetJsonAsync(client, $"{ListRoot}/career-applications?pageSize=100", cancellationToken);
        var ids = list.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ToArray();
        Assert.Contains(ownApplication.Id, ids);
        Assert.DoesNotContain(otherApplication.Id, ids);

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"{ListRoot}/career-applications/{ownApplication.Id}", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"{ListRoot}/career-applications/{otherApplication.Id}", cancellationToken)).StatusCode);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync(
                $"{ListRoot}/career-applications/{ownApplication.Id}/status",
                new { status = CareerApplicationBusinessStatuses.UnderReview },
                cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Plain_department_employee_is_forbidden_from_service_requests()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(departmentId: FoundationReferenceData.Departments.MarketingId);
        var request = await SeedServiceRequestAsync(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            ServiceRequestBusinessStatuses.Submitted,
            factory,
            Encoding.UTF8.GetBytes("plain-employee-service-request"),
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(employee).CreateClient();

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"{ListRoot}/service-requests", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"{ListRoot}/service-requests/{request.Id}", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Plain_department_employee_is_forbidden_from_career_applications()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(departmentId: FoundationReferenceData.Departments.MarketingId);
        var application = await SeedCareerApplicationAsync(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            CareerApplicationBusinessStatuses.Submitted);
        using var client = Client(employee).CreateClient();

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"{ListRoot}/career-applications", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync($"{ListRoot}/career-applications/{application.Id}", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Unrestricted_reviewer_can_narrow_service_requests_and_career_applications_by_department()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var administrator = await SeedEmployeeAsync(roleId: FoundationReferenceData.Roles.AdministrationId);

        var marketingRequest = await SeedServiceRequestAsync(
            DateTimeOffset.UtcNow.AddMinutes(-2),
            ServiceRequestBusinessStatuses.Submitted,
            factory,
            Encoding.UTF8.GetBytes("marketing-filtered-service-request"),
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var itSolutionsRequest = await SeedServiceRequestAsync(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            ServiceRequestBusinessStatuses.Submitted,
            factory,
            Encoding.UTF8.GetBytes("it-solutions-filtered-service-request"),
            departmentId: FoundationReferenceData.Departments.ItSolutionsId);

        var marketingOpportunityId = await SeedCareerOpportunityAsync(FoundationReferenceData.Departments.MarketingId);
        var marketingApplication = await SeedCareerApplicationAsync(
            DateTimeOffset.UtcNow.AddMinutes(-2),
            CareerApplicationBusinessStatuses.Submitted,
            opportunityId: marketingOpportunityId);
        var itSolutionsApplication = await SeedCareerApplicationAsync(
            DateTimeOffset.UtcNow.AddMinutes(-1),
            CareerApplicationBusinessStatuses.Submitted);
        using var client = Client(administrator).CreateClient();

        var requests = await GetJsonAsync(
            client,
            $"{ListRoot}/service-requests?pageSize=100&departmentId={FoundationReferenceData.Departments.MarketingId:D}",
            cancellationToken);
        var requestIds = requests.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ToArray();
        Assert.Contains(marketingRequest.Id, requestIds);
        Assert.DoesNotContain(itSolutionsRequest.Id, requestIds);

        var applications = await GetJsonAsync(
            client,
            $"{ListRoot}/career-applications?pageSize=100&departmentId={FoundationReferenceData.Departments.MarketingId:D}",
            cancellationToken);
        var applicationIds = applications.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ToArray();
        Assert.Contains(marketingApplication.Id, applicationIds);
        Assert.DoesNotContain(itSolutionsApplication.Id, applicationIds);
    }

    [Fact]
    public async Task Career_applications_list_filters_paginates_and_hides_unscanned_intake()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(committeeMember: true);
        var marker = DateTimeOffset.UtcNow.AddYears(-5);
        var older = await SeedCareerApplicationAsync(marker, CareerApplicationBusinessStatuses.Submitted);
        var newer = await SeedCareerApplicationAsync(
            marker.AddDays(10),
            CareerApplicationBusinessStatuses.Shortlisted);
        var pending = await SeedCareerApplicationAsync(marker.AddDays(5), businessStatus: null);
        using var client = Client(employee).CreateClient();
        var window = $"from={Uri.EscapeDataString(marker.AddDays(-1).ToString("O"))}&to={Uri.EscapeDataString(marker.AddDays(30).ToString("O"))}";

        var all = await GetJsonAsync(client, $"{ListRoot}/career-applications?{window}", cancellationToken);
        Assert.Equal(2, all.GetProperty("totalCount").GetInt32());
        var ids = all.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();
        Assert.Equal([newer.Id, older.Id], ids);
        Assert.DoesNotContain(pending.Id, ids);
        var first = all.GetProperty("items")[0];
        Assert.Equal("Shortlisted", first.GetProperty("status").GetString());
        Assert.Equal(newer.ReferenceCode, first.GetProperty("referenceCode").GetString());

        var byStatus = await GetJsonAsync(
            client,
            $"{ListRoot}/career-applications?status=Submitted&{window}",
            cancellationToken);
        Assert.Equal(1, byStatus.GetProperty("totalCount").GetInt32());
        Assert.Equal(older.Id, byStatus.GetProperty("items")[0].GetProperty("id").GetGuid());

        var narrowed = await GetJsonAsync(
            client,
            $"{ListRoot}/career-applications?from={Uri.EscapeDataString(marker.AddDays(5).ToString("O"))}&to={Uri.EscapeDataString(marker.AddDays(30).ToString("O"))}",
            cancellationToken);
        Assert.Equal(1, narrowed.GetProperty("totalCount").GetInt32());

        var paged = await GetJsonAsync(
            client,
            $"{ListRoot}/career-applications?pageSize=1&page=2&{window}",
            cancellationToken);
        Assert.Equal(2, paged.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, paged.GetProperty("page").GetInt32());
        Assert.Equal(older.Id, Assert.Single(paged.GetProperty("items").EnumerateArray()).GetProperty("id").GetGuid());

        foreach (var bad in new[] { "status=Bogus", "page=0", "pageSize=101", "pageSize=0" })
        {
            Assert.Equal(
                HttpStatusCode.BadRequest,
                (await client.GetAsync($"{ListRoot}/career-applications?{bad}", cancellationToken)).StatusCode);
        }
    }

    [Fact]
    public async Task Career_application_detail_includes_history_and_hides_unscanned_intake()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(committeeMember: true);
        var application = await SeedCareerApplicationAsync(DateTimeOffset.UtcNow, CareerApplicationBusinessStatuses.Submitted);
        var pending = await SeedCareerApplicationAsync(DateTimeOffset.UtcNow, businessStatus: null);
        using var client = Client(employee).CreateClient();

        var detail = await GetJsonAsync(client, $"{ListRoot}/career-applications/{application.Id}", cancellationToken);

        Assert.Equal(application.ReferenceCode, detail.GetProperty("referenceCode").GetString());
        Assert.Equal("Submitted", detail.GetProperty("status").GetString());
        Assert.Equal("Ada Reviewer", detail.GetProperty("applicantName").GetString());
        Assert.Equal(OpenOpportunitySlug, detail.GetProperty("opportunitySlug").GetString());
        Assert.Equal(1, detail.GetProperty("workflowVersion").GetInt64());
        Assert.Equal("resume.pdf", detail.GetProperty("cv").GetProperty("fileName").GetString());
        var history = Assert.Single(detail.GetProperty("statusHistory").EnumerateArray());
        Assert.Equal("Submitted", history.GetProperty("newStatus").GetString());
        Assert.Equal("system", history.GetProperty("reviewerSubject").GetString());

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"{ListRoot}/career-applications/{pending.Id}", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"{ListRoot}/career-applications/{Guid.NewGuid()}", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Career_application_status_change_writes_history_and_audit_event()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(roleId: FoundationReferenceData.Roles.CeoId);
        var application = await SeedCareerApplicationAsync(DateTimeOffset.UtcNow, CareerApplicationBusinessStatuses.Submitted);
        using var client = Client(employee).CreateClient();
        var url = $"{ListRoot}/career-applications/{application.Id}/status";

        using var changed = await client.PostAsJsonAsync(
            url,
            new { status = "UnderReview", reason = "  Looks promising  ", expectedWorkflowVersion = 1 },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var detail = await changed.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("UnderReview", detail.GetProperty("status").GetString());
        Assert.Equal(2, detail.GetProperty("workflowVersion").GetInt64());
        var history = detail.GetProperty("statusHistory").EnumerateArray().ToArray();
        Assert.Equal(2, history.Length);
        Assert.Equal("Submitted", history[1].GetProperty("previousStatus").GetString());
        Assert.Equal("UnderReview", history[1].GetProperty("newStatus").GetString());
        Assert.Equal("Looks promising", history[1].GetProperty("reason").GetString());
        Assert.Equal(employee.EmployeeId.ToString("D"), history[1].GetProperty("reviewerSubject").GetString());
        Assert.Equal(employee.DisplayName, history[1].GetProperty("reviewerDisplayName").GetString());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var row = await db.Set<CareerApplication>().AsNoTracking().SingleAsync(item => item.Id == application.Id, cancellationToken);
            Assert.Equal("UnderReview", row.BusinessStatus);
            Assert.Equal(2, row.WorkflowVersion);

            var audit = await db.SharedAuditEvents.AsNoTracking()
                .SingleAsync(item => item.ResourceId == application.Id && item.ModuleCode == "Submissions", cancellationToken);
            Assert.Equal("CareerApplicationStatusChanged", audit.ActionCode);
            Assert.Equal("CareerApplication", audit.ResourceType);
            Assert.Equal("Succeeded", audit.Outcome);
            Assert.Equal(employee.EmployeeId, audit.ActorEmployeeId);
            Assert.Contains("\"Submitted\"", audit.BeforeSnapshot, StringComparison.Ordinal);
            Assert.Contains("\"UnderReview\"", audit.AfterSnapshot, StringComparison.Ordinal);
            Assert.DoesNotContain("Ada Reviewer", audit.AfterSnapshot, StringComparison.Ordinal);
        }

        // Unchanged status, stale version, unknown status and missing status are all rejected without side effects.
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, new { status = "UnderReview" }, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(url, new { status = "Accepted", expectedWorkflowVersion = 1 }, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url, new { status = "Assigned" }, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(url, new { reason = "no status" }, cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync(
                $"{ListRoot}/career-applications/{Guid.NewGuid()}/status",
                new { status = "Accepted" },
                cancellationToken)).StatusCode);

        await using var verify = factory.Services.CreateAsyncScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        Assert.Equal(
            2,
            await verifyDb.Set<CareerApplicationStatusHistory>().CountAsync(item => item.CareerApplicationId == application.Id, cancellationToken));
        Assert.Equal(
            1,
            await verifyDb.SharedAuditEvents.CountAsync(item => item.ResourceId == application.Id, cancellationToken));
    }

    [Fact]
    public async Task Status_change_on_unscanned_application_is_not_found()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(roleId: FoundationReferenceData.Roles.CeoId);
        var pending = await SeedCareerApplicationAsync(DateTimeOffset.UtcNow, businessStatus: null);
        using var client = Client(employee).CreateClient();

        using var response = await client.PostAsJsonAsync(
            $"{ListRoot}/career-applications/{pending.Id}/status",
            new { status = "Accepted" },
            cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cv_download_streams_the_stored_file_and_refuses_unclean_or_missing_files()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(committeeMember: true);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            var host = Client(employee, storageRoot);
            using var client = host.CreateClient();
            var content = "%PDF-1.4\nreviewer cv\n%EOF\n"u8.ToArray();
            var application = await SeedCareerApplicationAsync(
                DateTimeOffset.UtcNow,
                CareerApplicationBusinessStatuses.Submitted,
                host,
                content);

            using var response = await client.GetAsync($"{ListRoot}/career-applications/{application.Id}/cv", cancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal("resume.pdf", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            Assert.Equal(content, await response.Content.ReadAsByteArrayAsync(cancellationToken));

            // A CV that has not passed the scan is never served.
            var unclean = await SeedCareerApplicationAsync(
                DateTimeOffset.UtcNow,
                CareerApplicationBusinessStatuses.Submitted,
                host,
                content,
                cvScanStatus: FileScanStatuses.Pending);
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await client.GetAsync($"{ListRoot}/career-applications/{unclean.Id}/cv", cancellationToken)).StatusCode);

            // Neither is one whose parent submission is still pending the scan.
            var pending = await SeedCareerApplicationAsync(DateTimeOffset.UtcNow, businessStatus: null, host, content);
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await client.GetAsync($"{ListRoot}/career-applications/{pending.Id}/cv", cancellationToken)).StatusCode);

            // Metadata without a stored object is a 404, not a 500.
            var missing = await SeedCareerApplicationAsync(DateTimeOffset.UtcNow, CareerApplicationBusinessStatuses.Submitted);
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await client.GetAsync($"{ListRoot}/career-applications/{missing.Id}/cv", cancellationToken)).StatusCode);
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Service_requests_list_get_status_change_and_attachment_download()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureWebsiteContentSeedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(roleId: FoundationReferenceData.Roles.CeoId);
        var storageRoot = CreateTempStorageRoot();
        try
        {
            var host = Client(employee, storageRoot);
            using var client = host.CreateClient();
            var marker = DateTimeOffset.UtcNow.AddYears(-6);
            var bytes = "%PDF-1.4\nbrief\n%EOF\n"u8.ToArray();
            var request = await SeedServiceRequestAsync(marker, ServiceRequestBusinessStatuses.Submitted, host, bytes);
            var hidden = await SeedServiceRequestAsync(marker.AddDays(1), businessStatus: null, host, bytes);
            var window = $"from={Uri.EscapeDataString(marker.AddDays(-1).ToString("O"))}&to={Uri.EscapeDataString(marker.AddDays(30).ToString("O"))}";

            var list = await GetJsonAsync(client, $"{ListRoot}/service-requests?{window}", cancellationToken);
            Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
            Assert.Equal(request.Id, list.GetProperty("items")[0].GetProperty("id").GetGuid());
            Assert.Equal(
                0,
                (await GetJsonAsync(client, $"{ListRoot}/service-requests?status=Closed&{window}", cancellationToken))
                    .GetProperty("totalCount").GetInt32());

            var detail = await GetJsonAsync(client, $"{ListRoot}/service-requests/{request.Id}", cancellationToken);
            Assert.Equal("Brief needed", detail.GetProperty("requestTitle").GetString());
            var attachment = Assert.Single(detail.GetProperty("attachments").EnumerateArray());
            Assert.Equal("brief.pdf", attachment.GetProperty("fileName").GetString());
            Assert.Single(detail.GetProperty("statusHistory").EnumerateArray());
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await client.GetAsync($"{ListRoot}/service-requests/{hidden.Id}", cancellationToken)).StatusCode);

            using var changed = await client.PostAsJsonAsync(
                $"{ListRoot}/service-requests/{request.Id}/status",
                new { status = "Assigned", reason = "Routed to IT" },
                cancellationToken);
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            var after = await changed.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            Assert.Equal("Assigned", after.GetProperty("status").GetString());
            Assert.Equal(2, after.GetProperty("statusHistory").GetArrayLength());
            Assert.Equal(
                HttpStatusCode.BadRequest,
                (await client.PostAsJsonAsync(
                    $"{ListRoot}/service-requests/{request.Id}/status",
                    new { status = "Confirmed" },
                    cancellationToken)).StatusCode);

            await using (var scope = factory.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
                var audit = await db.SharedAuditEvents.AsNoTracking()
                    .SingleAsync(item => item.ResourceId == request.Id && item.ModuleCode == "Submissions", cancellationToken);
                Assert.Equal("ServiceRequestStatusChanged", audit.ActionCode);
                Assert.Equal("ServiceRequest", audit.ResourceType);
            }

            using var download = await client.GetAsync(
                $"{ListRoot}/service-requests/{request.Id}/attachments/{attachment.GetProperty("id").GetGuid()}",
                cancellationToken);
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.Equal(bytes, await download.Content.ReadAsByteArrayAsync(cancellationToken));
            Assert.Equal("no-store", download.Headers.CacheControl?.ToString());

            Assert.Equal(
                HttpStatusCode.NotFound,
                (await client.GetAsync(
                    $"{ListRoot}/service-requests/{request.Id}/attachments/{Guid.NewGuid()}",
                    cancellationToken)).StatusCode);

            // An attachment that has not passed the scan is not served, even under a clean request.
            var withPending = await SeedServiceRequestAsync(
                marker.AddDays(2),
                ServiceRequestBusinessStatuses.Submitted,
                host,
                bytes,
                attachmentScanStatus: FileScanStatuses.Pending);
            var pendingAttachmentId = await AttachmentIdAsync(withPending.Id);
            Assert.Equal(
                HttpStatusCode.NotFound,
                (await client.GetAsync(
                    $"{ListRoot}/service-requests/{withPending.Id}/attachments/{pendingAttachmentId}",
                    cancellationToken)).StatusCode);
        }
        finally
        {
            TryDeleteDirectory(storageRoot);
        }
    }

    [Fact]
    public async Task Meeting_bookings_list_get_and_status_change()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        var employee = await SeedEmployeeAsync(roleId: FoundationReferenceData.Roles.CeoId);
        var marker = DateTimeOffset.UtcNow.AddYears(-7);
        var booking = await SeedMeetingBookingAsync(marker, MeetingBookingBusinessStatuses.Submitted);
        var hidden = await SeedMeetingBookingAsync(marker.AddDays(1), businessStatus: null, startTime: new TimeOnly(12, 0));
        using var client = Client(employee).CreateClient();
        var window = $"from={Uri.EscapeDataString(marker.AddDays(-1).ToString("O"))}&to={Uri.EscapeDataString(marker.AddDays(30).ToString("O"))}";

        var list = await GetJsonAsync(client, $"{ListRoot}/meeting-bookings?{window}", cancellationToken);
        Assert.Equal(1, list.GetProperty("totalCount").GetInt32());
        var item = list.GetProperty("items")[0];
        Assert.Equal(booking.Id, item.GetProperty("id").GetGuid());
        Assert.Equal("Submitted", item.GetProperty("status").GetString());
        Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("meetingTypeName").GetString()));

        var detail = await GetJsonAsync(client, $"{ListRoot}/meeting-bookings/{booking.Id}", cancellationToken);
        Assert.Equal("Partnership chat", detail.GetProperty("topic").GetString());
        Assert.Equal("2031-03-04", detail.GetProperty("scheduledDate").GetString());
        Assert.Single(detail.GetProperty("statusHistory").EnumerateArray());
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"{ListRoot}/meeting-bookings/{hidden.Id}", cancellationToken)).StatusCode);

        using var changed = await client.PostAsJsonAsync(
            $"{ListRoot}/meeting-bookings/{booking.Id}/status",
            new { status = "Confirmed", reason = "Calendar slot held" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        var after = await changed.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("Confirmed", after.GetProperty("status").GetString());
        var history = after.GetProperty("statusHistory").EnumerateArray().ToArray();
        Assert.Equal(2, history.Length);
        Assert.Equal("Calendar slot held", history[1].GetProperty("reason").GetString());
        Assert.Equal(
            HttpStatusCode.Conflict,
            (await client.PostAsJsonAsync(
                $"{ListRoot}/meeting-bookings/{booking.Id}/status",
                new { status = "Confirmed" },
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsJsonAsync(
                $"{ListRoot}/meeting-bookings/{booking.Id}/status",
                new { status = "Accepted" },
                cancellationToken)).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var audit = await db.SharedAuditEvents.AsNoTracking()
            .SingleAsync(row => row.ResourceId == booking.Id && row.ModuleCode == "Submissions", cancellationToken);
        Assert.Equal("MeetingBookingStatusChanged", audit.ActionCode);
        Assert.Equal(employee.EmployeeId, audit.ActorEmployeeId);
    }

    private WebApplicationFactory<Program> Client(SeededEmployee employee, string? storageRoot = null)
    {
        var identified = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId);
        return storageRoot is null
            ? identified
            : identified.WithWebHostBuilder(builder =>
                builder.ConfigureAppConfiguration((_, configuration) =>
                    configuration.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["FileStorage:RootPath"] = storageRoot,
                    })));
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync(url, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
    }

    private async Task<SeededEmployee> SeedEmployeeAsync(
        EmploymentStatus status = EmploymentStatus.Active,
        Guid? roleId = null,
        bool committeeMember = false,
        Guid? departmentId = null)
    {
        await factory.EnsureSchemaMigratedAsync(TestContext.Current.CancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = $"Reviewer {Guid.NewGuid():N}"[..20],
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        if (departmentId is not null)
        {
            database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                DepartmentId = departmentId.Value,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        if (roleId is not null)
        {
            if (roleId == FoundationReferenceData.Roles.CeoId)
            {
                var existingCeos = await database.EmployeeRoleAssignments
                    .Where(assignment =>
                        assignment.RoleId == FoundationReferenceData.Roles.CeoId
                        && assignment.EndedAt == null)
                    .ToListAsync(TestContext.Current.CancellationToken);
                foreach (var assignment in existingCeos)
                {
                    assignment.EndedAt = now;
                }
            }

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = roleId.Value,
                ScopeDepartmentId = roleId == FoundationReferenceData.Roles.HeadOfDepartmentId
                    ? departmentId
                    : null,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        if (committeeMember)
        {
            database.OrganizationalGroupMemberships.Add(new OrganizationalGroupMembership
            {
                Id = Guid.NewGuid(),
                OrganizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                EmployeeId = employee.Id,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new SeededEmployee(employee.Id, employee.Id.ToString("D"), employee.DisplayName);
    }

    private async Task<CareerApplication> SeedCareerApplicationAsync(
        DateTimeOffset createdAt,
        string? businessStatus,
        WebApplicationFactory<Program>? storageHost = null,
        byte[]? cvContent = null,
        string cvScanStatus = "Clean",
        Guid? opportunityId = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        opportunityId ??= await db.Set<CareerOpportunity>()
            .Where(item => item.Slug == OpenOpportunitySlug)
            .Select(item => item.Id)
            .SingleAsync(cancellationToken);
        var id = Guid.NewGuid();
        var key = $"career-applications/{id:D}/cv/{Guid.NewGuid():N}.pdf";
        var application = new CareerApplication
        {
            Id = id,
            ReferenceCode = NewReferenceCode(),
            IdempotencyKey = Guid.NewGuid(),
            RequestFingerprint = new string('a', 64),
            OpportunityId = opportunityId.Value,
            ApplicantName = "Ada Reviewer",
            Email = "ada.reviewer@example.com",
            CoverNote = "Hello",
            SecurityStatus = businessStatus is null ? SubmissionSecurityStatuses.PendingScan : SubmissionSecurityStatuses.Clean,
            BusinessStatus = businessStatus,
            WorkflowVersion = 1,
            PrivacyConsentAt = createdAt,
            PrivacyPolicyVersion = "privacy-2026-01",
            CreatedAt = createdAt,
        };
        db.Set<CareerApplication>().Add(application);
        db.Set<CvFile>().Add(new CvFile
        {
            Id = Guid.NewGuid(),
            ApplicationId = id,
            OriginalFilename = "resume.pdf",
            StorageKey = key,
            ContentType = "application/pdf",
            SizeBytes = cvContent?.Length ?? 10,
            Checksum = cvContent is null ? new string('b', 64) : Sha256(cvContent),
            ScanStatus = cvScanStatus,
            ScannedAt = cvScanStatus == FileScanStatuses.Clean ? createdAt : null,
            UploadedAt = createdAt,
        });
        if (businessStatus is not null)
        {
            db.Set<CareerApplicationStatusHistory>().Add(new CareerApplicationStatusHistory
            {
                Id = Guid.NewGuid(),
                CareerApplicationId = id,
                PreviousBusinessStatus = null,
                NewBusinessStatus = businessStatus,
                ChangedAt = createdAt,
                ReviewerSubject = SystemActors.ReviewerSubject,
                Reason = SystemActors.AcceptanceReason,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        if (storageHost is not null && cvContent is not null)
        {
            await StoreAsync(storageHost, key, cvContent, cancellationToken);
        }

        return application;
    }

    private async Task<ServiceRequest> SeedServiceRequestAsync(
        DateTimeOffset createdAt,
        string? businessStatus,
        WebApplicationFactory<Program> storageHost,
        byte[] attachmentContent,
        string attachmentScanStatus = "Clean",
        Guid? departmentId = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var id = Guid.NewGuid();
        var key = $"service-requests/{id:D}/attachments/{Guid.NewGuid():N}.pdf";
        var request = new ServiceRequest
        {
            Id = id,
            ReferenceCode = NewReferenceCode(),
            IdempotencyKey = Guid.NewGuid(),
            RequestFingerprint = new string('c', 64),
            DepartmentId = departmentId ?? FoundationReferenceData.Departments.ItSolutionsId,
            RequesterName = "Grace Client",
            Email = "grace.client@example.com",
            Organization = "Client Co",
            RequestTitle = "Brief needed",
            DetailedDescription = "We need a website.",
            SecurityStatus = businessStatus is null ? SubmissionSecurityStatuses.PendingScan : SubmissionSecurityStatuses.Clean,
            BusinessStatus = businessStatus,
            WorkflowVersion = 1,
            PrivacyConsentAt = createdAt,
            PrivacyPolicyVersion = "privacy-2026-01",
            CreatedAt = createdAt,
        };
        db.Set<ServiceRequest>().Add(request);
        db.Set<ServiceRequestAttachment>().Add(new ServiceRequestAttachment
        {
            Id = Guid.NewGuid(),
            ServiceRequestId = id,
            OriginalFilename = "brief.pdf",
            StorageKey = key,
            ContentType = "application/pdf",
            SizeBytes = attachmentContent.Length,
            Checksum = Sha256(attachmentContent),
            ScanStatus = attachmentScanStatus,
            ScannedAt = attachmentScanStatus == FileScanStatuses.Clean ? createdAt : null,
            UploadedAt = createdAt,
        });
        if (businessStatus is not null)
        {
            db.Set<ServiceRequestStatusHistory>().Add(new ServiceRequestStatusHistory
            {
                Id = Guid.NewGuid(),
                ServiceRequestId = id,
                PreviousBusinessStatus = null,
                NewBusinessStatus = businessStatus,
                ChangedAt = createdAt,
                ReviewerSubject = SystemActors.ReviewerSubject,
                Reason = SystemActors.AcceptanceReason,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await StoreAsync(storageHost, key, attachmentContent, cancellationToken);
        return request;
    }

    private async Task<Guid> SeedCareerOpportunityAsync(Guid departmentId)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var opportunity = new CareerOpportunity
        {
            Id = Guid.NewGuid(),
            DepartmentId = departmentId,
            Title = "Other Department Opportunity",
            Slug = $"other-department-opportunity-{Guid.NewGuid():N}",
            Summary = "Seeded for department-scoping tests.",
            Description = "Seeded for department-scoping tests.",
            EngagementType = "full-time",
            Status = CareerOpportunityStatuses.Open,
            DisplayOrder = 99,
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.Set<CareerOpportunity>().Add(opportunity);
        await db.SaveChangesAsync(cancellationToken);
        return opportunity.Id;
    }

    private async Task<Guid> AttachmentIdAsync(Guid serviceRequestId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await db.Set<ServiceRequestAttachment>()
            .Where(item => item.ServiceRequestId == serviceRequestId)
            .Select(item => item.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<MeetingBooking> SeedMeetingBookingAsync(DateTimeOffset createdAt, string? businessStatus, TimeOnly? startTime = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var id = Guid.NewGuid();
        var booking = new MeetingBooking
        {
            Id = id,
            ReferenceCode = NewReferenceCode(),
            IdempotencyKey = Guid.NewGuid(),
            RequestFingerprint = new string('d', 64),
            RequesterName = "Linus Booker",
            Email = "linus.booker@example.com",
            Topic = "Partnership chat",
            MeetingTypeId = MeetingTypeSeedIds.Partnership,
            DurationMinutes = 30,
            ScheduledDate = new DateOnly(2031, 3, 4),
            // Distinct times per seeded booking: the database refuses two live bookings that overlap.
            StartTime = startTime ?? new TimeOnly(10, 0),
            SecurityStatus = businessStatus is null ? SubmissionSecurityStatuses.PendingScan : SubmissionSecurityStatuses.Clean,
            BusinessStatus = businessStatus,
            PrivacyConsentAt = createdAt,
            PrivacyPolicyVersion = "privacy-2026-01",
            CreatedAt = createdAt,
        };
        db.Set<MeetingBooking>().Add(booking);
        if (businessStatus is not null)
        {
            db.Set<MeetingBookingStatusHistory>().Add(new MeetingBookingStatusHistory
            {
                Id = Guid.NewGuid(),
                MeetingBookingId = id,
                PreviousBusinessStatus = null,
                NewBusinessStatus = businessStatus,
                ChangedAt = createdAt,
                ReviewerSubject = SystemActors.ReviewerSubject,
                Reason = SystemActors.AcceptanceReason,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        return booking;
    }

    private static async Task StoreAsync(
        WebApplicationFactory<Program> host,
        string key,
        byte[] content,
        CancellationToken cancellationToken)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IFileObjectStore>();
        await using var stream = new MemoryStream(content);
        await store.UploadAsync("submissions", key, stream, "application/pdf", content.Length, Sha256(content), cancellationToken);
    }

    private static string Sha256(byte[] content) =>
        Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant();

    private static string NewReferenceCode()
    {
        var hex = Guid.NewGuid().ToString("N").ToUpperInvariant();
        return $"ASQ-{hex[..4]}-{hex[4..8]}-{hex[8..12]}-{hex[12..16]}";
    }

    private static string CreateTempStorageRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "asq-submission-review-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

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

    private sealed record SeededEmployee(Guid EmployeeId, string SubjectId, string DisplayName);
}
