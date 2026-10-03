using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Api;
using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Identity.Domain.Activation;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class EmploymentPortalApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Anonymous_and_unresolved_callers_receive_401()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/v1/employment/employees", cancellationToken)).StatusCode);

        using var unresolved = factory.WithVerifiedIdentity(Provider, Tenant, Guid.NewGuid().ToString("N")).CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await unresolved.GetAsync("/api/v1/employment/employees", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Non_ceo_receives_403_before_missing_headers_with_privacy_safe_denial_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync(
            "Employment Portal NonCEO",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(employee);

        var deniedBefore = await CountAuditsAsync(
            employee.EmployeeId,
            EmploymentPortalAuditCodes.EmploymentPortalAccessDenied);

        // Intentionally omit X-Correlation-Id / X-Operation-Id and body — non-CEO must 403 first.
        using var response = await client.PostAsync(
            "/api/v1/employment/employees",
            new StringContent("{}", Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountAuditsAsync(employee.EmployeeId, EmploymentPortalAuditCodes.EmploymentPortalAccessDenied));

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var denial = await database.SharedAuditEvents
            .Where(item =>
                item.ActorEmployeeId == employee.EmployeeId
                && item.ActionCode == EmploymentPortalAuditCodes.EmploymentPortalAccessDenied)
            .OrderByDescending(item => item.OccurredAt)
            .FirstAsync(cancellationToken);
        Assert.Equal("Denied", denial.Outcome);
        Assert.Null(denial.BeforeSnapshot);
        Assert.Null(denial.AfterSnapshot);
        Assert.Null(denial.SnapshotSchemaVersion);
    }

    [Fact]
    public async Task Ceo_missing_target_returns_404_before_body_requirements()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Missing Target CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);

        using var response = await client.GetAsync(
            $"/api/v1/employment/employees/{Guid.NewGuid()}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        using var patch = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/employment/employees/{Guid.NewGuid()}")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        patch.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
        using var patchResponse = await client.SendAsync(patch, cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, patchResponse.StatusCode);
    }

    [Fact]
    public async Task Ceo_can_create_list_and_get_employee()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Employment Portal CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);

        var created = await HireAsync(client, cancellationToken);
        Assert.Equal("PendingOnboarding", created.GetProperty("employmentStatus").GetString());
        var employeeNumber = Uri.EscapeDataString(created.GetProperty("employeeNumber").GetString()!);

        using var listResponse = await client.GetAsync(
            $"/api/v1/employment/employees?page=1&pageSize=50&search={employeeNumber}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var listDocument = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains(
            listDocument.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == created.GetProperty("id").GetGuid());

        using var getResponse = await client.GetAsync(
            $"/api/v1/employment/employees/{created.GetProperty("id").GetGuid()}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
    }

    [Fact]
    public async Task Ceo_hire_provisions_profile_and_supports_correlation_idempotency()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Hire Idempotency CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);

        var employeeNumber = $"EP-{Guid.NewGuid():N}"[..20];
        var workEmail = $"{Guid.NewGuid():N}@example.test";
        var correlationId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        var body = HireBody(employeeNumber, "Portal Hire", workEmail);

        using var first = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/employees",
            body,
            correlationId,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        using var created = JsonDocument.Parse(await first.Content.ReadAsStringAsync(cancellationToken));
        var createdId = created.RootElement.GetProperty("id").GetGuid();
        Assert.Equal("PendingOnboarding", created.RootElement.GetProperty("employmentStatus").GetString());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            Assert.True(await database.EmployeeProfiles.AnyAsync(
                profile => profile.EmployeeId == createdId,
                cancellationToken));
            Assert.Equal(
                1,
                await database.EmploymentChangeSets.CountAsync(
                    item => item.CorrelationId == correlationId,
                    cancellationToken));
        }

        using var replay = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/employees",
            body,
            correlationId,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        using var replayed = JsonDocument.Parse(await replay.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(createdId, replayed.RootElement.GetProperty("id").GetGuid());

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            Assert.Equal(
                1,
                await database.Employees.CountAsync(item => item.EmployeeNumber == employeeNumber, cancellationToken));
            Assert.Equal(
                1,
                await database.EmploymentChangeSets.CountAsync(
                    item => item.CorrelationId == correlationId,
                    cancellationToken));
        }

        using var conflict = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/employees",
            HireBody($"EP-{Guid.NewGuid():N}"[..20], "Other Hire", $"{Guid.NewGuid():N}@example.test"),
            correlationId,
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task Activation_requires_an_identity_credential_then_succeeds_with_replay()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Activate CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);

        var pending = await HireAsync(client, cancellationToken);
        var employeeId = pending.GetProperty("id").GetGuid();
        var rowVersion = pending.GetProperty("rowVersion").GetGuid();

        using var denied = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/activate",
            new { rowVersion, reason = "Activate without credential" },
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, denied.StatusCode);

        await AddIdentityCredentialAsync(employeeId);

        var correlationId = Guid.NewGuid();
        var operationId = Guid.NewGuid();
        using var activate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/activate",
            new { rowVersion, reason = "Activate with credential" },
            correlationId,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        using var activated = JsonDocument.Parse(await activate.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("Active", activated.RootElement.GetProperty("employmentStatus").GetString());
        Assert.True(activated.RootElement.GetProperty("hasActiveIdentityCredential").GetBoolean());
        var activatedVersion = activated.RootElement.GetProperty("rowVersion").GetGuid();

        using var replay = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/activate",
            new { rowVersion, reason = "Activate with credential" },
            correlationId,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        using var replayed = JsonDocument.Parse(await replay.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(activatedVersion, replayed.RootElement.GetProperty("rowVersion").GetGuid());
    }

    [Fact]
    public async Task Deactivate_ends_facets_preserves_history_and_blocks_current_ceo_reactivate_fresh()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Deactivate CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);

        using var ceoDenied = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{ceo.EmployeeId}/deactivate",
            new { rowVersion = await LoadRowVersionAsync(ceo.EmployeeId), reason = "Cannot deactivate CEO" },
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, ceoDenied.StatusCode);

        var pending = await HireAsync(client, cancellationToken, departmentId: FoundationReferenceData.Departments.MarketingId);
        var employeeId = pending.GetProperty("id").GetGuid();
        await AddIdentityCredentialAsync(employeeId);
        var active = await ActivateAsync(client, employeeId, pending.GetProperty("rowVersion").GetGuid(), cancellationToken);

        using var committeeAssign = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/committee-memberships",
            new
            {
                rowVersion = active.GetProperty("rowVersion").GetGuid(),
                organizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                reason = "Committee for deactivate proof",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, committeeAssign.StatusCode);
        using var withCommittee = JsonDocument.Parse(await committeeAssign.Content.ReadAsStringAsync(cancellationToken));
        var membershipId = withCommittee.RootElement.GetProperty("committeeHistory").EnumerateArray()
            .First(item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null)
            .GetProperty("id")
            .GetGuid();
        var jobHistoryBefore = withCommittee.RootElement.GetProperty("jobHistory").GetArrayLength();
        var credentialCountBefore = await CountIdentityCredentialsAsync(employeeId);

        using var deactivate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/deactivate",
            new { rowVersion = withCommittee.RootElement.GetProperty("rowVersion").GetGuid(), reason = "Deactivate hiree" },
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        using var deactivated = JsonDocument.Parse(await deactivate.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("Deactivated", deactivated.RootElement.GetProperty("employmentStatus").GetString());
        Assert.DoesNotContain(
            deactivated.RootElement.GetProperty("jobHistory").EnumerateArray(),
            item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
        Assert.DoesNotContain(
            deactivated.RootElement.GetProperty("departmentHistory").EnumerateArray(),
            item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
        Assert.DoesNotContain(
            deactivated.RootElement.GetProperty("roleHistory").EnumerateArray(),
            item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
        Assert.Contains(
            deactivated.RootElement.GetProperty("committeeHistory").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == membershipId
                    && item.GetProperty("endedAt").ValueKind != JsonValueKind.Null);
        Assert.True(deactivated.RootElement.GetProperty("jobHistory").GetArrayLength() >= jobHistoryBefore);
        Assert.Equal(credentialCountBefore, await CountIdentityCredentialsAsync(employeeId));
        Assert.True(deactivated.RootElement.GetProperty("hasActiveIdentityCredential").GetBoolean());

        using var reactivate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/reactivate",
            new
            {
                rowVersion = deactivated.RootElement.GetProperty("rowVersion").GetGuid(),
                jobTitle = "Rehired Analyst",
                departmentId = FoundationReferenceData.Departments.ItSolutionsId,
                roleAssignments = new[] { new { roleCode = "Employee" } },
                reason = "Reactivate hiree",
            },
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);
        using var reactivated = JsonDocument.Parse(await reactivate.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("Active", reactivated.RootElement.GetProperty("employmentStatus").GetString());
        Assert.Equal("Rehired Analyst", reactivated.RootElement.GetProperty("currentJob").GetProperty("jobTitle").GetString());
        Assert.Equal(
            FoundationReferenceData.Departments.ItSolutionsId,
            reactivated.RootElement.GetProperty("currentDepartment").GetProperty("departmentId").GetGuid());
        Assert.True(reactivated.RootElement.GetProperty("jobHistory").GetArrayLength() > jobHistoryBefore);
        Assert.Contains(
            reactivated.RootElement.GetProperty("departmentHistory").EnumerateArray(),
            item => item.GetProperty("departmentId").GetGuid() == FoundationReferenceData.Departments.MarketingId
                    && item.GetProperty("endedAt").ValueKind != JsonValueKind.Null);
    }

    [Fact]
    public async Task Patch_updates_name_and_email_and_rejects_employee_number_property()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Patch CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);

        var pending = await HireAsync(client, cancellationToken);
        var employeeId = pending.GetProperty("id").GetGuid();
        var newEmail = $"{Guid.NewGuid():N}@example.test";

        using var rejected = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/employment/employees/{employeeId}",
            new
            {
                rowVersion = pending.GetProperty("rowVersion").GetGuid(),
                displayName = "Should Fail",
                employeeNumber = "HACK-1",
                reason = "Reject number",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);

        using var patched = await SendAsync(
            client,
            HttpMethod.Patch,
            $"/api/v1/employment/employees/{employeeId}",
            new
            {
                rowVersion = pending.GetProperty("rowVersion").GetGuid(),
                displayName = "Updated Portal Name",
                workEmail = newEmail,
                reason = "Patch identity fields",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, patched.StatusCode);
        using var document = JsonDocument.Parse(await patched.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("Updated Portal Name", document.RootElement.GetProperty("displayName").GetString());
        Assert.Equal(newEmail, document.RootElement.GetProperty("workEmail").GetString());
        Assert.Equal(pending.GetProperty("employeeNumber").GetString(), document.RootElement.GetProperty("employeeNumber").GetString());
    }

    [Fact]
    public async Task Promote_transfer_aligns_head_scope_and_revoke_department_is_validated()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Promote Transfer CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        await EndActiveHeadsForDepartmentAsync(FoundationReferenceData.Departments.MarketingId);
        await EndActiveHeadsForDepartmentAsync(FoundationReferenceData.Departments.ItSolutionsId);

        var pending = await HireAsync(
            client,
            cancellationToken,
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleCode: "HeadOfDepartment");
        var employeeId = pending.GetProperty("id").GetGuid();
        await AddIdentityCredentialAsync(employeeId);
        var active = await ActivateAsync(client, employeeId, pending.GetProperty("rowVersion").GetGuid(), cancellationToken);

        using var promote = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/promote",
            new
            {
                rowVersion = active.GetProperty("rowVersion").GetGuid(),
                jobTitle = "Senior Head",
                reason = "Promote head",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, promote.StatusCode);
        using var promoted = JsonDocument.Parse(await promote.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("Senior Head", promoted.RootElement.GetProperty("currentJob").GetProperty("jobTitle").GetString());

        using var transfer = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/transfer",
            new
            {
                rowVersion = promoted.RootElement.GetProperty("rowVersion").GetGuid(),
                departmentId = FoundationReferenceData.Departments.ItSolutionsId,
                reason = "Transfer head",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, transfer.StatusCode);
        using var transferred = JsonDocument.Parse(await transfer.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            FoundationReferenceData.Departments.ItSolutionsId,
            transferred.RootElement.GetProperty("currentDepartment").GetProperty("departmentId").GetGuid());
        var activeHead = transferred.RootElement.GetProperty("roleHistory").EnumerateArray()
            .Single(item =>
                item.GetProperty("roleCode").GetString() == "HeadOfDepartment"
                && item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
        Assert.Equal(
            FoundationReferenceData.Departments.ItSolutionsId,
            activeHead.GetProperty("scopeDepartmentId").GetGuid());

        using var revokeDenied = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/department/revoke",
            new
            {
                rowVersion = transferred.RootElement.GetProperty("rowVersion").GetGuid(),
                reason = "Head still requires department",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, revokeDenied.StatusCode);
    }

    [Fact]
    public async Task Assign_and_revoke_roles_and_committee_memberships()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Roles Committee CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        await EndActiveHeadsForDepartmentAsync(FoundationReferenceData.Departments.EventsId);

        var pending = await HireAsync(client, cancellationToken, departmentId: FoundationReferenceData.Departments.EventsId);
        var employeeId = pending.GetProperty("id").GetGuid();
        await AddIdentityCredentialAsync(employeeId);
        var active = await ActivateAsync(client, employeeId, pending.GetProperty("rowVersion").GetGuid(), cancellationToken);

        using var assignHead = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/roles",
            new
            {
                rowVersion = active.GetProperty("rowVersion").GetGuid(),
                roleCode = "HeadOfDepartment",
                scopeDepartmentId = FoundationReferenceData.Departments.EventsId,
                reason = "Assign head",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, assignHead.StatusCode);
        using var withHead = JsonDocument.Parse(await assignHead.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains(
            withHead.RootElement.GetProperty("roleHistory").EnumerateArray(),
            item => item.GetProperty("roleCode").GetString() == "HeadOfDepartment"
                    && item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);

        using var revokeHead = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/roles/HeadOfDepartment/revoke",
            new
            {
                rowVersion = withHead.RootElement.GetProperty("rowVersion").GetGuid(),
                reason = "Revoke head",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, revokeHead.StatusCode);
        using var withoutHead = JsonDocument.Parse(await revokeHead.Content.ReadAsStringAsync(cancellationToken));
        Assert.DoesNotContain(
            withoutHead.RootElement.GetProperty("roleHistory").EnumerateArray(),
            item => item.GetProperty("roleCode").GetString() == "HeadOfDepartment"
                    && item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);

        using var assignCommittee = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/committee-memberships",
            new
            {
                rowVersion = withoutHead.RootElement.GetProperty("rowVersion").GetGuid(),
                organizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                reason = "Assign committee",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, assignCommittee.StatusCode);
        using var withCommittee = JsonDocument.Parse(await assignCommittee.Content.ReadAsStringAsync(cancellationToken));
        var membershipId = withCommittee.RootElement.GetProperty("committeeHistory").EnumerateArray()
            .Single(item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null)
            .GetProperty("id")
            .GetGuid();

        using var revokeCommittee = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/committee-memberships/{membershipId}/revoke",
            new
            {
                rowVersion = withCommittee.RootElement.GetProperty("rowVersion").GetGuid(),
                reason = "Revoke committee",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, revokeCommittee.StatusCode);
        using var withoutCommittee = JsonDocument.Parse(await revokeCommittee.Content.ReadAsStringAsync(cancellationToken));
        Assert.DoesNotContain(
            withoutCommittee.RootElement.GetProperty("committeeHistory").EnumerateArray(),
            item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
    }

    [Fact]
    public async Task Assign_role_can_establish_missing_department_and_has_no_administration_holder_cap()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Integrated Assignment CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        await EndActiveHeadsForDepartmentAsync(FoundationReferenceData.Departments.MarketingId);

        var unscopedHead = await SeedEmployeeAsync("EP Unscoped Head");
        using var headDetailResponse = await client.GetAsync(
            $"/api/v1/employment/employees/{unscopedHead.EmployeeId}",
            cancellationToken);
        headDetailResponse.EnsureSuccessStatusCode();
        using var headDetail = JsonDocument.Parse(await headDetailResponse.Content.ReadAsStringAsync(cancellationToken));
        using var assignHead = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{unscopedHead.EmployeeId}/roles",
            new
            {
                rowVersion = headDetail.RootElement.GetProperty("rowVersion").GetGuid(),
                roleCode = "HeadOfDepartment",
                scopeDepartmentId = FoundationReferenceData.Departments.MarketingId,
                departmentId = FoundationReferenceData.Departments.MarketingId,
                reason = "Assign department and head role atomically",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, assignHead.StatusCode);
        using var assignedHead = JsonDocument.Parse(await assignHead.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            FoundationReferenceData.Departments.MarketingId,
            assignedHead.RootElement.GetProperty("currentDepartment").GetProperty("departmentId").GetGuid());

        for (var index = 0; index < 3; index++)
        {
            var administrator = await SeedEmployeeAsync($"EP Unlimited Admin {index}");
            using var detailResponse = await client.GetAsync(
                $"/api/v1/employment/employees/{administrator.EmployeeId}",
                cancellationToken);
            detailResponse.EnsureSuccessStatusCode();
            using var detail = JsonDocument.Parse(await detailResponse.Content.ReadAsStringAsync(cancellationToken));
            using var assignAdministration = await SendAsync(
                client,
                HttpMethod.Post,
                $"/api/v1/employment/employees/{administrator.EmployeeId}/roles",
                new
                {
                    rowVersion = detail.RootElement.GetProperty("rowVersion").GetGuid(),
                    roleCode = "Administration",
                    reason = "No fixed Administration holder limit",
                },
                Guid.NewGuid(),
                operationId: null,
                cancellationToken);
            Assert.Equal(HttpStatusCode.OK, assignAdministration.StatusCode);
        }

        var globalAdministrator = await SeedEmployeeAsync(
            "EP Global Admin Employee",
            roleId: FoundationReferenceData.Roles.AdministrationId);
        using var globalDetailResponse = await client.GetAsync(
            $"/api/v1/employment/employees/{globalAdministrator.EmployeeId}",
            cancellationToken);
        globalDetailResponse.EnsureSuccessStatusCode();
        using var globalDetail = JsonDocument.Parse(await globalDetailResponse.Content.ReadAsStringAsync(cancellationToken));
        using var assignEmployee = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{globalAdministrator.EmployeeId}/roles",
            new
            {
                rowVersion = globalDetail.RootElement.GetProperty("rowVersion").GetGuid(),
                roleCode = "Employee",
                reason = "Global administrator also receives baseline Employee role",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, assignEmployee.StatusCode);
    }

    [Fact]
    public async Task Ceo_handover_succeeds_for_two_seeded_employees()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var outgoing = await SeedEmployeeAsync("EP Handover Outgoing CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var incoming = await SeedEmployeeAsync(
            "EP Handover Incoming",
            roleId: FoundationReferenceData.Roles.AdministrationId);
        using var client = Client(outgoing);

        using var handover = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/ceo/handover",
            new
            {
                incomingEmployeeId = incoming.EmployeeId,
                outgoingRowVersion = await LoadRowVersionAsync(outgoing.EmployeeId),
                incomingRowVersion = await LoadRowVersionAsync(incoming.EmployeeId),
                outgoingJobTitle = "Former CEO Advisor",
                outgoingDepartmentId = FoundationReferenceData.Departments.MarketingId,
                outgoingRoleAssignments = new[] { new { roleCode = "Employee" } },
                reason = "CEO handover proof",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, handover.StatusCode);
        using var document = JsonDocument.Parse(await handover.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(incoming.EmployeeId, document.RootElement.GetProperty("id").GetGuid());
        Assert.Contains(
            document.RootElement.GetProperty("roleHistory").EnumerateArray(),
            item => item.GetProperty("roleCode").GetString() == "CEO"
                    && item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var activeCeoCount = await (
            from assignment in database.EmployeeRoleAssignments.AsNoTracking()
            where assignment.RoleId == FoundationReferenceData.Roles.CeoId && assignment.EndedAt == null
            select assignment.Id).CountAsync(cancellationToken);
        Assert.Equal(1, activeCeoCount);
        Assert.True(await database.EmployeeRoleAssignments.AnyAsync(
            item => item.EmployeeId == incoming.EmployeeId
                    && item.RoleId == FoundationReferenceData.Roles.CeoId
                    && item.EndedAt == null,
            cancellationToken));
        Assert.False(await database.EmployeeRoleAssignments.AnyAsync(
            item => item.EmployeeId == outgoing.EmployeeId
                    && item.RoleId == FoundationReferenceData.Roles.CeoId
                    && item.EndedAt == null,
            cancellationToken));
    }

    [Fact]
    public async Task Future_effective_ceo_handover_succeeds_with_replay_and_conflict()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var facetStart = DateTimeOffset.UtcNow.AddDays(14);
        var outgoing = await SeedEmployeeAsync("EP Future Handover Outgoing", roleId: FoundationReferenceData.Roles.CeoId);
        var incoming = await SeedEmployeeAsync(
            "EP Future Handover Incoming",
            roleId: FoundationReferenceData.Roles.AdministrationId);
        await SeedJobAsync(outgoing.EmployeeId, "Chief Executive Officer");
        await SeedJobAsync(incoming.EmployeeId, "Incoming Kept Title");
        await MakeActiveFacetsFutureEffectiveAsync(outgoing.EmployeeId, facetStart);
        await MakeActiveFacetsFutureEffectiveAsync(incoming.EmployeeId, facetStart);

        using var outgoingClient = Client(outgoing);
        var correlationId = Guid.NewGuid();
        var body = new
        {
            incomingEmployeeId = incoming.EmployeeId,
            outgoingRowVersion = await LoadRowVersionAsync(outgoing.EmployeeId),
            incomingRowVersion = await LoadRowVersionAsync(incoming.EmployeeId),
            outgoingJobTitle = "Former CEO Advisor",
            outgoingDepartmentId = FoundationReferenceData.Departments.MarketingId,
            outgoingRoleAssignments = new[] { new { roleCode = "Employee" } },
            reason = "MANUAL-ACCEPT successful CEO handover.",
        };

        using var first = await SendAsync(
            outgoingClient,
            HttpMethod.Post,
            "/api/v1/employment/ceo/handover",
            body,
            correlationId,
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var firstDocument = JsonDocument.Parse(await first.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(incoming.EmployeeId, firstDocument.RootElement.GetProperty("id").GetGuid());
        Assert.Equal(
            "Incoming Kept Title",
            firstDocument.RootElement.GetProperty("currentJob").GetProperty("jobTitle").GetString());
        var incomingAfter = firstDocument.RootElement.GetProperty("rowVersion").GetGuid();
        var outgoingAfter = await LoadRowVersionAsync(outgoing.EmployeeId);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var endedJobs = await database.EmployeeJobAssignments.AsNoTracking()
                .Where(item => item.EmployeeId == outgoing.EmployeeId && item.EndedAt != null)
                .ToListAsync(cancellationToken);
            Assert.NotEmpty(endedJobs);
            Assert.All(endedJobs, job => Assert.True(job.EndedAt >= job.StartedAt));

            var activeCeoCount = await database.EmployeeRoleAssignments.AsNoTracking()
                .CountAsync(
                    item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null,
                    cancellationToken);
            Assert.Equal(1, activeCeoCount);
            Assert.Equal(
                1,
                await database.EmploymentChangeSets.CountAsync(
                    item => item.TargetEmployeeId == incoming.EmployeeId
                            && item.OperationType == EmploymentPortalOperationTypes.CeoHandover,
                    cancellationToken));
            Assert.Equal(
                0,
                await database.EmployeeStatusHistory.CountAsync(
                    item => item.EmployeeId == outgoing.EmployeeId || item.EmployeeId == incoming.EmployeeId,
                    cancellationToken));
        }

        using var incomingClient = Client(incoming);
        using var replay = await SendAsync(
            incomingClient,
            HttpMethod.Post,
            "/api/v1/employment/ceo/handover",
            body,
            correlationId,
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        using var replayDocument = JsonDocument.Parse(await replay.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(incomingAfter, replayDocument.RootElement.GetProperty("rowVersion").GetGuid());
        Assert.Equal(outgoingAfter, await LoadRowVersionAsync(outgoing.EmployeeId));

        using var conflict = await SendAsync(
            incomingClient,
            HttpMethod.Post,
            "/api/v1/employment/ceo/handover",
            new
            {
                incomingEmployeeId = incoming.EmployeeId,
                outgoingRowVersion = outgoingAfter,
                incomingRowVersion = incomingAfter,
                outgoingJobTitle = "Former CEO Advisor",
                outgoingDepartmentId = FoundationReferenceData.Departments.MarketingId,
                outgoingRoleAssignments = new[] { new { roleCode = "Employee" } },
                reason = "Conflicting correlation reuse",
            },
            correlationId,
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task Strict_duplicate_or_unknown_json_returns_400()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Strict JSON CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);

        using var unknown = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/employees",
            """
            {
              "employeeNumber":"EP-JSON-1",
              "displayName":"JSON Person",
              "workEmail":"json-unknown@example.test",
              "hiredAt":"2026-01-01T00:00:00Z",
              "jobTitle":"Engineer",
              "initialRoleAssignments":[{"roleCode":"Employee"}],
              "reason":"Unknown prop",
              "unexpected":true
            }
            """,
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken,
            rawJson: true);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        using var duplicate = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/employees",
            """
            {
              "employeeNumber":"EP-JSON-2",
              "displayName":"JSON Person",
              "workEmail":"json-dup@example.test",
              "hiredAt":"2026-01-01T00:00:00Z",
              "jobTitle":"Engineer",
              "initialRoleAssignments":[{"roleCode":"Employee"}],
              "reason":"One",
              "Reason":"Two"
            }
            """,
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken,
            rawJson: true);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
    }

    [Fact]
    public async Task Auth_ordering_matrix_enforces_privacy_safe_denials()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var missingId = Guid.NewGuid();
        var nonCeo = await SeedEmployeeAsync(
            "EP Auth Matrix NonCEO",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var nonCeoClient = Client(nonCeo);

        var denialBefore = await CountAuditsAsync(
            nonCeo.EmployeeId,
            EmploymentPortalAuditCodes.EmploymentPortalAccessDenied);
        var changeSetsBefore = await CountChangeSetsAsync();

        using (var denied = await nonCeoClient.PostAsync(
                   $"/api/v1/employment/employees/{missingId}/activate",
                   new StringContent("{not-json", Encoding.UTF8, "application/json"),
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }

        Assert.Equal(
            denialBefore + 1,
            await CountAuditsAsync(nonCeo.EmployeeId, EmploymentPortalAuditCodes.EmploymentPortalAccessDenied));
        Assert.Equal(changeSetsBefore, await CountChangeSetsAsync());

        var ceo = await SeedEmployeeAsync("EP Auth Matrix CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var ceoClient = Client(ceo);

        using (var missing = await ceoClient.PostAsync(
                   $"/api/v1/employment/employees/{missingId}/activate",
                   new StringContent("{}", Encoding.UTF8, "application/json"),
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }

        Assert.Equal(
            0,
            await CountAuditsAsync(ceo.EmployeeId, EmploymentPortalAuditCodes.EmploymentPortalAccessDenied));
        Assert.Equal(changeSetsBefore, await CountChangeSetsAsync());

        var pending = await HireAsync(ceoClient, cancellationToken);
        var employeeId = pending.GetProperty("id").GetGuid();

        using (var missingCorrelation = new HttpRequestMessage(
                   HttpMethod.Post,
                   $"/api/v1/employment/employees/{employeeId}/activate")
        {
            Content = JsonContent.Create(new
            {
                rowVersion = pending.GetProperty("rowVersion").GetGuid(),
                reason = "Missing correlation",
            }),
        })
        {
            using var response = await ceoClient.SendAsync(missingCorrelation, cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        using (var missingOperation = await SendAsync(
                   ceoClient,
                   HttpMethod.Post,
                   $"/api/v1/employment/employees/{employeeId}/activate",
                   new
                   {
                       rowVersion = pending.GetProperty("rowVersion").GetGuid(),
                       reason = "Missing operation",
                   },
                   Guid.NewGuid(),
                   operationId: null,
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.BadRequest, missingOperation.StatusCode);
        }

        using (var badJson = await SendAsync(
                   ceoClient,
                   HttpMethod.Post,
                   $"/api/v1/employment/employees/{employeeId}/activate",
                   "{not-json",
                   Guid.NewGuid(),
                   Guid.NewGuid(),
                   cancellationToken,
                   rawJson: true))
        {
            Assert.Equal(HttpStatusCode.BadRequest, badJson.StatusCode);
        }

        var inactiveCeo = await SeedEmployeeAsync(
            "EP Inactive CEO Role",
            status: EmploymentStatus.Deactivated,
            roleId: FoundationReferenceData.Roles.CeoId);
        using var inactiveClient = Client(inactiveCeo);
        using var inactiveResponse = await inactiveClient.GetAsync(
            "/api/v1/employment/employees",
            cancellationToken);
        Assert.Equal(HttpStatusCode.Unauthorized, inactiveResponse.StatusCode);
    }

    [Fact]
    public async Task Head_deactivate_via_api_ends_facets_and_preserves_histories()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Head Deactivate CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        await EndActiveHeadsForDepartmentAsync(FoundationReferenceData.Departments.EventsId);

        var head = await SeedEmployeeAsync(
            "EP Head Deactivate Target",
            departmentId: FoundationReferenceData.Departments.EventsId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.EventsId);
        await SeedJobAsync(head.EmployeeId, "Events Head");
        await SeedCommitteeMembershipAsync(head.EmployeeId);
        var credentialCountBefore = await CountIdentityCredentialsAsync(head.EmployeeId);
        var rowVersionBefore = await LoadRowVersionAsync(head.EmployeeId);

        using var deactivate = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{head.EmployeeId}/deactivate",
            new { rowVersion = rowVersionBefore, reason = "Deactivate head proof" },
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        using var document = JsonDocument.Parse(await deactivate.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal("Deactivated", document.RootElement.GetProperty("employmentStatus").GetString());
        Assert.DoesNotContain(
            document.RootElement.GetProperty("jobHistory").EnumerateArray(),
            item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
        Assert.DoesNotContain(
            document.RootElement.GetProperty("departmentHistory").EnumerateArray(),
            item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
        Assert.DoesNotContain(
            document.RootElement.GetProperty("roleHistory").EnumerateArray(),
            item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
        Assert.DoesNotContain(
            document.RootElement.GetProperty("committeeHistory").EnumerateArray(),
            item => item.GetProperty("endedAt").ValueKind == JsonValueKind.Null);
        Assert.True(document.RootElement.GetProperty("jobHistory").GetArrayLength() >= 1);
        Assert.True(document.RootElement.GetProperty("departmentHistory").GetArrayLength() >= 1);
        Assert.True(document.RootElement.GetProperty("roleHistory").GetArrayLength() >= 1);
        Assert.True(document.RootElement.GetProperty("committeeHistory").GetArrayLength() >= 1);
        Assert.Equal(credentialCountBefore, await CountIdentityCredentialsAsync(head.EmployeeId));
        Assert.NotEqual(rowVersionBefore, document.RootElement.GetProperty("rowVersion").GetGuid());

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        Assert.Equal(
            1,
            await database.EmploymentChangeSets.CountAsync(
                item => item.TargetEmployeeId == head.EmployeeId
                        && item.OperationType == "Deactivate",
                cancellationToken));
        Assert.Equal(
            1,
            await database.EmployeeStatusHistory.CountAsync(
                item => item.EmployeeId == head.EmployeeId
                        && item.NewStatus == EmploymentStatus.Deactivated,
                cancellationToken));
    }

    [Fact]
    public async Task Patch_validation_ordering_rejects_number_empty_and_duplicate_before_ceo_json_errors()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Patch Validation CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var nonCeo = await SeedEmployeeAsync(
            "EP Patch Validation NonCEO",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        using var nonCeoClient = Client(nonCeo);

        var pending = await HireAsync(ceoClient, cancellationToken);
        var employeeId = pending.GetProperty("id").GetGuid();

        using (var employeeNumber = await SendAsync(
                   ceoClient,
                   HttpMethod.Patch,
                   $"/api/v1/employment/employees/{employeeId}",
                   new
                   {
                       rowVersion = pending.GetProperty("rowVersion").GetGuid(),
                       displayName = "Should Fail",
                       employeeNumber = "HACK-1",
                       reason = "Reject number",
                   },
                   Guid.NewGuid(),
                   operationId: null,
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.BadRequest, employeeNumber.StatusCode);
        }

        using (var emptyEditable = await SendAsync(
                   ceoClient,
                   HttpMethod.Patch,
                   $"/api/v1/employment/employees/{employeeId}",
                   new
                   {
                       rowVersion = pending.GetProperty("rowVersion").GetGuid(),
                       reason = "Empty editable",
                   },
                   Guid.NewGuid(),
                   operationId: null,
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.BadRequest, emptyEditable.StatusCode);
        }

        using (var duplicateDisplayName = await SendAsync(
                   ceoClient,
                   HttpMethod.Patch,
                   $"/api/v1/employment/employees/{employeeId}",
                   """
                   {
                     "rowVersion":"00000000-0000-0000-0000-000000000001",
                     "displayName":"One",
                     "DisplayName":"Two",
                     "reason":"Duplicate displayName"
                   }
                   """,
                   Guid.NewGuid(),
                   operationId: null,
                   cancellationToken,
                   rawJson: true))
        {
            Assert.Equal(HttpStatusCode.BadRequest, duplicateDisplayName.StatusCode);
        }

        using (var nonCeoDenied = await nonCeoClient.SendAsync(
                   new HttpRequestMessage(
                       HttpMethod.Patch,
                       $"/api/v1/employment/employees/{employeeId}")
                   {
                       Content = new StringContent("{not-json", Encoding.UTF8, "application/json"),
                   },
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, nonCeoDenied.StatusCode);
        }
    }

    [Fact]
    public async Task Ceo_handover_supports_identical_replay_conflict_and_stale_tokens()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var outgoing = await SeedEmployeeAsync("EP Handover Replay Outgoing", roleId: FoundationReferenceData.Roles.CeoId);
        var incoming = await SeedEmployeeAsync(
            "EP Handover Replay Incoming",
            roleId: FoundationReferenceData.Roles.AdministrationId);
        await SeedJobAsync(incoming.EmployeeId, "Incoming Kept Title");
        using var outgoingClient = Client(outgoing);

        var correlationId = Guid.NewGuid();
        var outgoingVersion = await LoadRowVersionAsync(outgoing.EmployeeId);
        var incomingVersion = await LoadRowVersionAsync(incoming.EmployeeId);
        var body = new
        {
            incomingEmployeeId = incoming.EmployeeId,
            outgoingRowVersion = outgoingVersion,
            incomingRowVersion = incomingVersion,
            outgoingJobTitle = "Former CEO Advisor",
            outgoingDepartmentId = FoundationReferenceData.Departments.MarketingId,
            outgoingRoleAssignments = new[] { new { roleCode = "Employee" } },
            reason = "CEO handover replay proof",
        };

        using var first = await SendAsync(
            outgoingClient,
            HttpMethod.Post,
            "/api/v1/employment/ceo/handover",
            body,
            correlationId,
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var firstDocument = JsonDocument.Parse(await first.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(incoming.EmployeeId, firstDocument.RootElement.GetProperty("id").GetGuid());
        Assert.Equal(
            "Incoming Kept Title",
            firstDocument.RootElement.GetProperty("currentJob").GetProperty("jobTitle").GetString());
        var incomingAfter = firstDocument.RootElement.GetProperty("rowVersion").GetGuid();
        var outgoingAfter = await LoadRowVersionAsync(outgoing.EmployeeId);

        using var incomingClient = Client(incoming);
        using var replay = await SendAsync(
            incomingClient,
            HttpMethod.Post,
            "/api/v1/employment/ceo/handover",
            body,
            correlationId,
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        using var replayDocument = JsonDocument.Parse(await replay.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(incomingAfter, replayDocument.RootElement.GetProperty("rowVersion").GetGuid());
        Assert.Equal(outgoingAfter, await LoadRowVersionAsync(outgoing.EmployeeId));

        using var conflict = await SendAsync(
            incomingClient,
            HttpMethod.Post,
            "/api/v1/employment/ceo/handover",
            new
            {
                incomingEmployeeId = incoming.EmployeeId,
                outgoingRowVersion = outgoingAfter,
                incomingRowVersion = incomingAfter,
                outgoingJobTitle = "Different Advisor",
                outgoingDepartmentId = FoundationReferenceData.Departments.MarketingId,
                outgoingRoleAssignments = new[] { new { roleCode = "Employee" } },
                reason = "Different reason",
            },
            correlationId,
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);

        var third = await SeedEmployeeAsync(
            "EP Handover Stale Third",
            roleId: FoundationReferenceData.Roles.AdministrationId);
        using var stale = await SendAsync(
            incomingClient,
            HttpMethod.Post,
            "/api/v1/employment/ceo/handover",
            new
            {
                incomingEmployeeId = third.EmployeeId,
                outgoingRowVersion = incomingVersion,
                incomingRowVersion = await LoadRowVersionAsync(third.EmployeeId),
                outgoingJobTitle = "Stale Advisor",
                outgoingDepartmentId = FoundationReferenceData.Departments.MarketingId,
                outgoingRoleAssignments = new[] { new { roleCode = "Employee" } },
                reason = "Stale tokens",
            },
            Guid.NewGuid(),
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task Revoke_department_after_snapshot_has_null_department_id()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Revoke Dept Snapshot CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);

        // Seed Administration + department (Portal hire forbids this pair; revoke cleans the department facet).
        var target = await SeedEmployeeAsync(
            "EP Revoke Dept Target",
            departmentId: FoundationReferenceData.Departments.ItSolutionsId,
            roleId: FoundationReferenceData.Roles.AdministrationId);
        await SeedJobAsync(target.EmployeeId, "Administrator");

        var correlationId = Guid.NewGuid();
        var rowVersion = await LoadRowVersionAsync(target.EmployeeId);
        using var revoke = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{target.EmployeeId}/department/revoke",
            new { rowVersion, reason = "Revoke department snapshot proof" },
            correlationId,
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
        using var revoked = JsonDocument.Parse(await revoke.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(JsonValueKind.Null, revoked.RootElement.GetProperty("currentDepartment").ValueKind);

        var changeSet = revoked.RootElement.GetProperty("changeSets").EnumerateArray()
            .Single(item => item.GetProperty("operationType").GetString() == "RevokeDepartment"
                            && item.GetProperty("correlationId").GetGuid() == correlationId);
        using var before = JsonDocument.Parse(changeSet.GetProperty("beforeSnapshot").GetString()!);
        using var after = JsonDocument.Parse(changeSet.GetProperty("afterSnapshot").GetString()!);
        Assert.Equal(
            FoundationReferenceData.Departments.ItSolutionsId.ToString("D"),
            before.RootElement.GetProperty("department_id").GetString());
        Assert.True(
            !after.RootElement.TryGetProperty("department_id", out var afterDepartment)
            || afterDepartment.ValueKind is JsonValueKind.Null);

        var changeSetsAfterFirst = await CountChangeSetsForEmployeeAsync(target.EmployeeId);
        using var replay = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{target.EmployeeId}/department/revoke",
            new
            {
                rowVersion = revoked.RootElement.GetProperty("rowVersion").GetGuid(),
                reason = "Revoke department snapshot proof",
            },
            correlationId,
            operationId: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.Equal(changeSetsAfterFirst, await CountChangeSetsForEmployeeAsync(target.EmployeeId));
    }
    [Fact]
    public async Task Ceo_hire_creates_an_activation_and_sends_the_activation_email_once()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Activation Hire CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        var workEmail = $"{Guid.NewGuid():N}@example.test";
        var body = HireBody($"EP-{Guid.NewGuid():N}"[..20], "Portal Activation Hire", workEmail);
        var correlationId = Guid.NewGuid();
        var operationId = Guid.NewGuid();

        using var first = await SendAsync(
            client, HttpMethod.Post, "/api/v1/employment/employees", body, correlationId, operationId, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal("Sent", Assert.Single(first.Headers.GetValues(EmploymentPortalModuleExtensions.ActivationEmailHeader)));
        using var created = JsonDocument.Parse(await first.Content.ReadAsStringAsync(cancellationToken));
        var employeeId = created.RootElement.GetProperty("id").GetGuid();
        Assert.Equal("PendingOnboarding", created.RootElement.GetProperty("employmentStatus").GetString());

        var email = Assert.Single(factory.Emails.SentTo(workEmail));
        Assert.Contains("/", email.TextBody);
        Assert.Contains("Activate your A Square account", email.Subject);
        var activation = Assert.Single(await ActivationsForAsync(employeeId));
        Assert.Null(activation.ConsumedAt);
        Assert.True(activation.ExpiresAt > activation.CreatedAt);

        // An idempotent replay of the same hire is a 200 and must not send a second e-mail.
        using var replay = await SendAsync(
            client, HttpMethod.Post, "/api/v1/employment/employees", body, correlationId, operationId, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        Assert.False(replay.Headers.Contains(EmploymentPortalModuleExtensions.ActivationEmailHeader));
        Assert.Single(factory.Emails.SentTo(workEmail));
        Assert.Single(await ActivationsForAsync(employeeId));
    }

    [Fact]
    public async Task Ceo_hire_still_succeeds_when_the_email_provider_fails_and_the_activation_can_be_resent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Activation Outage CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        var workEmail = $"{Guid.NewGuid():N}@example.test";
        factory.Emails.FailFor(workEmail);

        using var hire = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/employees",
            HireBody($"EP-{Guid.NewGuid():N}"[..20], "Portal Outage Hire", workEmail),
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, hire.StatusCode);
        Assert.Equal("NotSent", Assert.Single(hire.Headers.GetValues(EmploymentPortalModuleExtensions.ActivationEmailHeader)));
        using var created = JsonDocument.Parse(await hire.Content.ReadAsStringAsync(cancellationToken));
        var employeeId = created.RootElement.GetProperty("id").GetGuid();
        Assert.Empty(factory.Emails.SentTo(workEmail));

        // The failed attempt burned its token (consumed) but still counts for the 5-minute resend window.
        var failed = Assert.Single(await ActivationsForAsync(employeeId));
        Assert.NotNull(failed.ConsumedAt);
        factory.Emails.StopFailing(workEmail);
        using var tooSoon = await client.PostAsync($"/api/v1/employment/employees/{employeeId}/activation", null, cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, tooSoon.StatusCode);

        await BackdateActivationsAsync(employeeId, TimeSpan.FromMinutes(10));
        using var resend = await client.PostAsync($"/api/v1/employment/employees/{employeeId}/activation", null, cancellationToken);
        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
        Assert.Single(factory.Emails.SentTo(workEmail));
        Assert.Equal(2, (await ActivationsForAsync(employeeId)).Count);
    }

    [Fact]
    public async Task Activation_resend_is_ceo_only_and_only_for_pending_employees()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("EP Resend CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var nonCeo = await SeedEmployeeAsync("EP Resend NonCEO", departmentId: FoundationReferenceData.Departments.MarketingId);
        var active = await SeedEmployeeAsync("EP Resend Active Target");
        using var ceoClient = Client(ceo);
        using var nonCeoClient = Client(nonCeo);
        using var anonymous = factory.CreateClient();
        var pending = await HireAsync(ceoClient, cancellationToken);
        var pendingId = pending.GetProperty("id").GetGuid();
        var emailsBefore = factory.Emails.SentTo(pending.GetProperty("workEmail").GetString()!).Count;

        using (var response = await anonymous.PostAsync($"/api/v1/employment/employees/{pendingId}/activation", null, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        using (var response = await nonCeoClient.PostAsync($"/api/v1/employment/employees/{pendingId}/activation", null, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        using (var response = await ceoClient.PostAsync($"/api/v1/employment/employees/{Guid.NewGuid()}/activation", null, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        using (var response = await ceoClient.PostAsync($"/api/v1/employment/employees/{active.EmployeeId}/activation", null, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        Assert.Equal(emailsBefore, factory.Emails.SentTo(pending.GetProperty("workEmail").GetString()!).Count);
    }

    private async Task<IReadOnlyList<EmployeeActivation>> ActivationsForAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.Set<EmployeeActivation>()
            .AsNoTracking()
            .Where(item => item.EmployeeId == employeeId)
            .OrderBy(item => item.CreatedAt)
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private async Task BackdateActivationsAsync(Guid employeeId, TimeSpan age)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        foreach (var activation in await database.Set<EmployeeActivation>()
                     .Where(item => item.EmployeeId == employeeId)
                     .ToListAsync(TestContext.Current.CancellationToken))
        {
            activation.CreatedAt -= age;
            activation.ExpiresAt -= age;
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private HttpClient Client(SeededEmployee employee) =>
        factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

    private async Task<JsonElement> HireAsync(
        HttpClient client,
        CancellationToken cancellationToken,
        Guid? departmentId = null,
        string roleCode = "Employee")
    {
        var employeeNumber = $"EP-{Guid.NewGuid():N}"[..20];
        var workEmail = $"{Guid.NewGuid():N}@example.test";
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/v1/employment/employees",
            HireBody(employeeNumber, "Portal Hire", workEmail, departmentId, roleCode),
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.Clone();
    }

    private async Task<JsonElement> ActivateAsync(
        HttpClient client,
        Guid employeeId,
        Guid rowVersion,
        CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/employment/employees/{employeeId}/activate",
            new { rowVersion, reason = "Activate for portal test" },
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.Clone();
    }

    private static object HireBody(
        string employeeNumber,
        string displayName,
        string workEmail,
        Guid? departmentId = null,
        string roleCode = "Employee") =>
        new
        {
            employeeNumber,
            displayName,
            workEmail,
            hiredAt = DateTimeOffset.UtcNow,
            jobTitle = "Engineer",
            departmentId = departmentId ?? FoundationReferenceData.Departments.ItSolutionsId,
            initialRoleAssignments = new[] { new { roleCode } },
            reason = "Hire for portal test",
        };

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        object body,
        Guid correlationId,
        Guid? operationId,
        CancellationToken cancellationToken,
        bool rawJson = false)
    {
        using var request = new HttpRequestMessage(method, url)
        {
            Content = rawJson
                ? new StringContent((string)body, Encoding.UTF8, "application/json")
                : JsonContent.Create(body),
        };
        request.Headers.Add("X-Correlation-Id", correlationId.ToString("D"));
        if (operationId is Guid op)
        {
            request.Headers.Add("X-Operation-Id", op.ToString("D"));
        }

        return await client.SendAsync(request, cancellationToken);
    }

    private async Task<SeededEmployee> SeedEmployeeAsync(
        string displayName,
        EmploymentStatus status = EmploymentStatus.Active,
        Guid? departmentId = null,
        Guid? roleId = null,
        Guid? roleScopeDepartmentId = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var subjectId = Guid.NewGuid().ToString("N");
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = Provider,
            TenantId = Tenant,
            SubjectId = subjectId,
            LinkedAt = now,
        });
        database.Set<EmployeeCredential>().Add(NewCredential(employee.Id, now));

        if (departmentId is Guid department)
        {
            database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                DepartmentId = department,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        if (roleId is Guid role)
        {
            if (role == FoundationReferenceData.Roles.CeoId)
            {
                var activeAssignments = await database.EmployeeRoleAssignments
                    .Where(item => item.RoleId == role && item.EndedAt == null)
                    .ToListAsync(cancellationToken: TestContext.Current.CancellationToken);
                activeAssignments.ForEach(item =>
                    item.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(now, item.StartedAt));
            }

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = role,
                ScopeDepartmentId = roleScopeDepartmentId,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new SeededEmployee(employee.Id, subjectId);
    }

    private async Task EndActiveHeadsForDepartmentAsync(Guid departmentId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var heads = await database.EmployeeRoleAssignments
            .Where(item =>
                item.RoleId == FoundationReferenceData.Roles.HeadOfDepartmentId
                && item.ScopeDepartmentId == departmentId
                && item.EndedAt == null)
            .ToListAsync(TestContext.Current.CancellationToken);
        foreach (var head in heads)
        {
            head.EndedAt = now;
        }

        if (heads.Count > 0)
        {
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    private async Task SeedJobAsync(Guid employeeId, string jobTitle)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        database.EmployeeJobAssignments.Add(new EmployeeJobAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            JobTitle = jobTitle,
            StartedAt = now,
            AssignedByEmployeeId = employeeId,
            CreatedAt = now,
        });
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task MakeActiveFacetsFutureEffectiveAsync(Guid employeeId, DateTimeOffset startedAt)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        foreach (var job in await database.EmployeeJobAssignments
                     .Where(item => item.EmployeeId == employeeId && item.EndedAt == null)
                     .ToListAsync(TestContext.Current.CancellationToken))
        {
            job.StartedAt = startedAt;
        }

        foreach (var membership in await database.EmployeeDepartmentMemberships
                     .Where(item => item.EmployeeId == employeeId && item.EndedAt == null)
                     .ToListAsync(TestContext.Current.CancellationToken))
        {
            membership.StartedAt = startedAt;
        }

        foreach (var assignment in await database.EmployeeRoleAssignments
                     .Where(item => item.EmployeeId == employeeId && item.EndedAt == null)
                     .ToListAsync(TestContext.Current.CancellationToken))
        {
            assignment.StartedAt = startedAt;
        }

        foreach (var membership in await database.OrganizationalGroupMemberships
                     .Where(item => item.EmployeeId == employeeId && item.EndedAt == null)
                     .ToListAsync(TestContext.Current.CancellationToken))
        {
            membership.StartedAt = startedAt;
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task SeedCommitteeMembershipAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        database.OrganizationalGroupMemberships.Add(new OrganizationalGroupMembership
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            OrganizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
            StartedAt = now,
            AssignedByEmployeeId = employeeId,
            CreatedAt = now,
        });
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>D-028: activation, reactivation and CEO handover require an active Identity credential.</summary>
    private async Task AddIdentityCredentialAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        database.Set<EmployeeCredential>().Add(NewCredential(employeeId, DateTimeOffset.UtcNow));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static EmployeeCredential NewCredential(Guid employeeId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        EmployeeId = employeeId,
        PasswordHash = "test-password-hash",
        AuthenticationVersion = 1,
        CreatedAt = now,
        UpdatedAt = now,
    };

    private async Task<Guid> LoadRowVersionAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.Employees.AsNoTracking()
            .Where(item => item.Id == employeeId)
            .Select(item => item.RowVersion)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> CountIdentityCredentialsAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.Set<EmployeeCredential>().CountAsync(
            item => item.EmployeeId == employeeId,
            TestContext.Current.CancellationToken);
    }

    private async Task<int> CountAuditsAsync(Guid actorEmployeeId, string actionCode)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.SharedAuditEvents.CountAsync(
            item => item.ActorEmployeeId == actorEmployeeId && item.ActionCode == actionCode,
            TestContext.Current.CancellationToken);
    }

    private async Task<int> CountChangeSetsAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.EmploymentChangeSets.CountAsync(TestContext.Current.CancellationToken);
    }

    private async Task<int> CountChangeSetsForEmployeeAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.EmploymentChangeSets.CountAsync(
            item => item.TargetEmployeeId == employeeId,
            TestContext.Current.CancellationToken);
    }

    private sealed record SeededEmployee(Guid EmployeeId, string SubjectId);
}
