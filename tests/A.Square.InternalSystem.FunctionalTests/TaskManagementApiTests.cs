using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.TaskManagement.Application;
using A.Square.InternalSystem.TaskManagement.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class TaskManagementApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Anonymous_and_inactive_callers_are_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/v1/tasks", cancellationToken)).StatusCode);

        var inactive = await SeedEmployeeAsync("Inactive Task Caller", EmploymentStatus.Deactivated);
        using var inactiveClient = Client(inactive);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await inactiveClient.GetAsync("/api/v1/tasks", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Ceo_can_create_list_get_and_audit_excludes_sensitive_text()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Task CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Task Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);

        var createBody = new
        {
            title = "Secret Title Value",
            description = "Secret Description Value",
            priority = "High",
            deadlineAt = "2026-10-01T12:00:00Z",
            timeZoneId = "Etc/UTC",
            assigneeEmployeeIds = new[] { assignee.EmployeeId },
        };
        using var createResponse = await client.PostAsJsonAsync("/api/v1/tasks", createBody, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var taskId = created.GetProperty("id").GetGuid();

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/tasks", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/tasks/{taskId}", cancellationToken)).StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var audits = await database.SharedAuditEvents
            .Where(item =>
                item.ModuleCode == TaskManagementAuditCodes.ModuleCode &&
                item.ActionCode == TaskManagementAuditCodes.TaskCreated &&
                item.ResourceId == taskId)
            .ToListAsync(cancellationToken);
        Assert.Single(audits);
        Assert.DoesNotContain("Secret Title Value", audits[0].AfterSnapshot ?? string.Empty);
        Assert.DoesNotContain("Secret Description Value", audits[0].AfterSnapshot ?? string.Empty);
    }

    [Fact]
    public async Task Hidden_probe_returns_404_without_denial_audit_and_visible_forbidden_returns_403_with_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Probe CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Probe Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var outsider = await SeedEmployeeAsync(
            "Probe Outsider",
            departmentId: FoundationReferenceData.Departments.EventsId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);

        using var outsiderClient = Client(outsider);
        var deniedBefore = await CountAuditsAsync(outsider.EmployeeId, TaskManagementAuditCodes.TaskManageDenied);
        using var hidden = await outsiderClient.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/tasks/{task.Id}")
            {
                Content = new StringContent(
                    """{"rowVersion":"00000000-0000-0000-0000-000000000001","title":"x","priority":"Low","deadlineAt":"2026-10-01T12:00:00Z","timeZoneId":"Etc/UTC"}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(
            deniedBefore,
            await CountAuditsAsync(outsider.EmployeeId, TaskManagementAuditCodes.TaskManageDenied));

        var head = await SeedEmployeeAsync(
            "Probe Head",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);
        // Cross-department second assignee makes Head able to view via marketing snapshot but not manage if we add Events assignee.
        var eventsAssignee = await SeedEmployeeAsync(
            "Events Assignee",
            departmentId: FoundationReferenceData.Departments.EventsId);
        var multi = await CreateTaskAsync(
            ceoClient,
            [assignee.EmployeeId, eventsAssignee.EmployeeId],
            cancellationToken);
        using var headClient = Client(head);
        Assert.Equal(
            HttpStatusCode.OK,
            (await headClient.GetAsync($"/api/v1/tasks/{multi.Id}", cancellationToken)).StatusCode);
        var manageDeniedBefore = await CountAuditsAsync(head.EmployeeId, TaskManagementAuditCodes.TaskManageDenied);
        using var forbidden = await headClient.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/tasks/{multi.Id}")
            {
                Content = new StringContent(
                    $$"""{"rowVersion":"{{multi.RowVersion}}","title":"Nope","priority":"Low","deadlineAt":"2026-10-01T12:00:00Z","timeZoneId":"Etc/UTC"}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(
            manageDeniedBefore + 1,
            await CountAuditsAsync(head.EmployeeId, TaskManagementAuditCodes.TaskManageDenied));
    }

    [Fact]
    public async Task Assignment_accept_is_idempotent_for_same_operation_id()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Idempotent CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Idempotent Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        var assignment = task.Assignments[0];
        using var assigneeClient = Client(assignee);
        var operationId = Guid.NewGuid();

        using var first = await SendAssignmentAsync(
            assigneeClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept",
            assignment.RowVersion,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var accepted = await first.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(accepted);

        using var second = await SendAssignmentAsync(
            assigneeClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept",
            accepted!.Assignments[0].RowVersion,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        Assert.Equal(
            1,
            await database.TaskAssignmentStatusHistories.CountAsync(
                item => item.TaskAssignmentId == assignment.Id && item.OperationId == operationId,
                cancellationToken));
    }

    [Fact]
    public async Task Offset_aware_deadlines_normalize_independently_of_time_zone_id()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("TZ CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "TZ Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        var body = new
        {
            title = "TZ Task",
            priority = "Normal",
            deadlineAt = "2026-10-01T12:00:00+03:00",
            timeZoneId = "Asia/Riyadh",
            assigneeEmployeeIds = new[] { assignee.EmployeeId },
        };
        using var response = await client.PostAsJsonAsync("/api/v1/tasks", body, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.Equal(DateTimeOffset.Parse("2026-10-01T09:00:00Z"), created!.DeadlineAt);
        Assert.Equal("Asia/Riyadh", created.TimeZoneId);
    }

    [Fact]
    public async Task Visible_task_missing_assignment_accept_returns_404_without_transition_denial()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Missing Assign CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Missing Assign Owner",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var assigneeClient = Client(assignee);
        var deniedBefore = await CountAuditsAsync(
            assignee.EmployeeId,
            TaskManagementAuditCodes.TaskAssignmentTransitionDenied);

        using var response = await SendAssignmentAsync(
            assigneeClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{Guid.NewGuid()}/accept",
            task.Assignments[0].RowVersion,
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            deniedBefore,
            await CountAuditsAsync(assignee.EmployeeId, TaskManagementAuditCodes.TaskAssignmentTransitionDenied));
    }

    [Fact]
    public async Task Visible_task_other_employee_assignment_accept_returns_403_with_denial_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Other Assign CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Other Assign Owner",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var other = await SeedEmployeeAsync(
            "Other Assign Intruder",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(
            ceoClient,
            [assignee.EmployeeId, other.EmployeeId],
            cancellationToken);
        var foreignAssignment = task.Assignments.Single(item => item.AssigneeEmployeeId == assignee.EmployeeId);
        using var otherClient = Client(other);
        var deniedBefore = await CountAuditsAsync(
            other.EmployeeId,
            TaskManagementAuditCodes.TaskAssignmentTransitionDenied);

        using var response = await SendAssignmentAsync(
            otherClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{foreignAssignment.Id}/accept",
            foreignAssignment.RowVersion,
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountAuditsAsync(other.EmployeeId, TaskManagementAuditCodes.TaskAssignmentTransitionDenied));
    }

    [Fact]
    public async Task Hidden_task_assignment_accept_returns_404_without_denial_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Hidden Accept CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Hidden Accept Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var outsider = await SeedEmployeeAsync(
            "Hidden Accept Outsider",
            departmentId: FoundationReferenceData.Departments.EventsId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var outsiderClient = Client(outsider);
        var deniedBefore = await CountAuditsAsync(
            outsider.EmployeeId,
            TaskManagementAuditCodes.TaskAssignmentTransitionDenied);

        using var random = await SendAssignmentAsync(
            outsiderClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{Guid.NewGuid()}/accept",
            Guid.NewGuid(),
            Guid.NewGuid(),
            cancellationToken);
        using var real = await SendAssignmentAsync(
            outsiderClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{task.Assignments[0].Id}/accept",
            task.Assignments[0].RowVersion,
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, random.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, real.StatusCode);
        Assert.Equal(
            deniedBefore,
            await CountAuditsAsync(outsider.EmployeeId, TaskManagementAuditCodes.TaskAssignmentTransitionDenied));
    }

    [Fact]
    public async Task Create_unauthorized_malformed_and_well_formed_both_403_with_one_denial_each()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync(
            "Create Denied Employee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var committee = await SeedEmployeeAsync(
            "Create Denied Committee",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            committeeMember: true);

        foreach (var actor in new[] { employee, committee })
        {
            using var client = Client(actor);
            var deniedBefore = await CountAuditsAsync(actor.EmployeeId, TaskManagementAuditCodes.TaskCreateDenied);
            using var malformed = await client.PostAsync(
                "/api/v1/tasks",
                new StringContent("{{", Encoding.UTF8, "application/json"),
                cancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, malformed.StatusCode);
            Assert.Equal(
                deniedBefore + 1,
                await CountAuditsAsync(actor.EmployeeId, TaskManagementAuditCodes.TaskCreateDenied));

            var afterMalformed = deniedBefore + 1;
            using var wellFormed = await client.PostAsJsonAsync(
                "/api/v1/tasks",
                new
                {
                    title = "Denied",
                    priority = "Normal",
                    deadlineAt = "2026-10-01T12:00:00Z",
                    timeZoneId = "Etc/UTC",
                    assigneeEmployeeIds = new[] { actor.EmployeeId },
                },
                cancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, wellFormed.StatusCode);
            Assert.Equal(
                afterMalformed + 1,
                await CountAuditsAsync(actor.EmployeeId, TaskManagementAuditCodes.TaskCreateDenied));
        }
    }

    [Fact]
    public async Task Authorized_ceo_create_malformed_returns_400_not_403()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Malformed Create CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        var deniedBefore = await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskCreateDenied);
        using var response = await client.PostAsync(
            "/api/v1/tasks",
            new StringContent("{{", Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(
            deniedBefore,
            await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskCreateDenied));
    }

    [Fact]
    public async Task Hidden_and_missing_assignment_without_operation_id_return_404_not_400()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("OpHeader CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "OpHeader Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var outsider = await SeedEmployeeAsync(
            "OpHeader Outsider",
            departmentId: FoundationReferenceData.Departments.EventsId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);

        using var outsiderClient = Client(outsider);
        using var hidden = await SendAssignmentWithoutOperationIdAsync(
            outsiderClient,
            $"/api/v1/tasks/{task.Id}/assignments/{task.Assignments[0].Id}/accept",
            task.Assignments[0].RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        using var assigneeClient = Client(assignee);
        using var missing = await SendAssignmentWithoutOperationIdAsync(
            assigneeClient,
            $"/api/v1/tasks/{task.Id}/assignments/{Guid.NewGuid()}/accept",
            task.Assignments[0].RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Visible_forbidden_assignment_without_operation_id_returns_403_with_denial()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Forbidden OpHeader CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Forbidden OpHeader Owner",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var other = await SeedEmployeeAsync(
            "Forbidden OpHeader Other",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(
            ceoClient,
            [assignee.EmployeeId, other.EmployeeId],
            cancellationToken);
        var foreign = task.Assignments.Single(item => item.AssigneeEmployeeId == assignee.EmployeeId);
        using var otherClient = Client(other);
        var deniedBefore = await CountAuditsAsync(
            other.EmployeeId,
            TaskManagementAuditCodes.TaskAssignmentTransitionDenied);

        using var response = await SendAssignmentWithoutOperationIdAsync(
            otherClient,
            $"/api/v1/tasks/{task.Id}/assignments/{foreign.Id}/accept",
            foreign.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountAuditsAsync(other.EmployeeId, TaskManagementAuditCodes.TaskAssignmentTransitionDenied));
    }

    [Fact]
    public async Task Authorized_assignee_missing_operation_id_returns_400()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Missing Op CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Missing Op Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var assigneeClient = Client(assignee);

        using var response = await SendAssignmentWithoutOperationIdAsync(
            assigneeClient,
            $"/api/v1/tasks/{task.Id}/assignments/{task.Assignments[0].Id}/accept",
            task.Assignments[0].RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Concurrent_same_operation_id_accept_does_not_500_and_keeps_one_history()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Race Accept CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Race Accept Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        var assignment = task.Assignments[0];
        var operationId = Guid.NewGuid();
        using var firstClient = Client(assignee);
        using var secondClient = Client(assignee);

        var responses = await Task.WhenAll(
            SendAssignmentAsync(
                firstClient,
                HttpMethod.Post,
                $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept",
                assignment.RowVersion,
                operationId,
                cancellationToken),
            SendAssignmentAsync(
                secondClient,
                HttpMethod.Post,
                $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept",
                assignment.RowVersion,
                operationId,
                cancellationToken));

        Assert.All(responses, response => Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode));
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        foreach (var response in responses)
        {
            response.Dispose();
        }

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        Assert.Equal(
            1,
            await database.TaskAssignmentStatusHistories.CountAsync(
                item => item.TaskAssignmentId == assignment.Id && item.OperationId == operationId,
                cancellationToken));
        var stored = await database.TaskAssignments.SingleAsync(item => item.Id == assignment.Id, cancellationToken);
        Assert.Equal(TaskAssignmentStatuses.Accepted, stored.Status);
    }

    [Fact]
    public async Task Conflicting_operation_id_reuse_across_transitions_returns_409()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reuse Op CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reuse Op Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        var assignment = task.Assignments[0];
        using var assigneeClient = Client(assignee);
        var operationId = Guid.NewGuid();

        using var accept = await SendAssignmentAsync(
            assigneeClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept",
            assignment.RowVersion,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        var accepted = await accept.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(accepted);

        using var start = await SendAssignmentAsync(
            assigneeClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/start",
            accepted!.Assignments[0].RowVersion,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, start.StatusCode);
    }

    [Fact]
    public async Task Ceo_replace_final_assignment_inserts_replacement_and_audits_once()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Replace CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var first = await SeedEmployeeAsync(
            "Replace First",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var second = await SeedEmployeeAsync(
            "Replace Second",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        var task = await CreateTaskAsync(client, first.EmployeeId, cancellationToken);
        var original = task.Assignments[0];
        var originalToken = original.RowVersion;
        var replacedBefore = await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskAssignmentReplaced);

        using var replace = await SendReplaceAsync(
            client,
            task.Id,
            original.Id,
            original.RowVersion,
            second.EmployeeId,
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replace.StatusCode);
        var updated = await replace.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(updated);
        Assert.Equal(2, updated!.Assignments.Count);
        var replaced = updated.Assignments.Single(item => item.Id == original.Id);
        Assert.Equal(TaskAssignmentStatuses.Replaced, replaced.Status);
        Assert.NotNull(replaced.ReplacementAssignmentId);
        Assert.NotEqual(originalToken, replaced.RowVersion);
        var replacement = updated.Assignments.Single(item => item.Id == replaced.ReplacementAssignmentId);
        Assert.Equal(second.EmployeeId, replacement.AssigneeEmployeeId);
        Assert.Equal(TaskAssignmentStatuses.PendingAcceptance, replacement.Status);
        Assert.Equal(
            replacedBefore + 1,
            await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskAssignmentReplaced));

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        Assert.Equal(
            1,
            await database.TaskAssignmentStatusHistories.CountAsync(
                item =>
                    item.TaskAssignmentId == original.Id &&
                    item.NewStatus == TaskAssignmentStatuses.Replaced,
                cancellationToken));
    }

    [Fact]
    public async Task Final_unresolved_withdraw_returns_422()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Withdraw Final CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Withdraw Final Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        var task = await CreateTaskAsync(client, assignee.EmployeeId, cancellationToken);

        using var response = await SendAssignmentAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{task.Assignments[0].Id}/withdraw",
            task.Assignments[0].RowVersion,
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Stale_row_version_update_returns_409_without_manage_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Stale Update CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Stale Update Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        var task = await CreateTaskAsync(client, assignee.EmployeeId, cancellationToken);
        var updatedBefore = await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskUpdated);
        var manageDeniedBefore = await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskManageDenied);

        using var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/tasks/{task.Id}")
            {
                Content = new StringContent(
                    $$"""{"rowVersion":"{{Guid.NewGuid()}}","title":"Stale","priority":"Low","deadlineAt":"2026-10-01T12:00:00Z","timeZoneId":"Etc/UTC"}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(updatedBefore, await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskUpdated));
        Assert.Equal(
            manageDeniedBefore,
            await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskManageDenied));
    }

    [Fact]
    public async Task Creator_cancel_still_works_after_head_loses_visibility()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var head = await SeedEmployeeAsync(
            "Cancel Head Creator",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);
        var assignee = await SeedEmployeeAsync(
            "Cancel Head Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var headClient = Client(head);
        var task = await CreateTaskAsync(headClient, assignee.EmployeeId, cancellationToken);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var role = await database.EmployeeRoleAssignments.SingleAsync(
                item => item.EmployeeId == head.EmployeeId && item.EndedAt == null,
                cancellationToken);
            role.EndedAt = DateTimeOffset.UtcNow;
            await database.SaveChangesAsync(cancellationToken);
        }

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await headClient.GetAsync($"/api/v1/tasks/{task.Id}", cancellationToken)).StatusCode);

        using var cancel = await SendRowVersionAsync(
            headClient,
            $"/api/v1/tasks/{task.Id}/cancel",
            task.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var cancelled = await cancel.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(cancelled!.CancelledAt);
    }

    [Fact]
    public async Task Global_admin_cancel_when_not_creator_returns_403()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Admin Cancel CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var admin = await SeedEmployeeAsync(
            "Admin Cancel Admin",
            roleId: FoundationReferenceData.Roles.AdministrationId);
        var assignee = await SeedEmployeeAsync(
            "Admin Cancel Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var adminClient = Client(admin);
        var deniedBefore = await CountAuditsAsync(admin.EmployeeId, TaskManagementAuditCodes.TaskCancelDenied);

        using var response = await SendRowVersionAsync(
            adminClient,
            $"/api/v1/tasks/{task.Id}/cancel",
            task.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountAuditsAsync(admin.EmployeeId, TaskManagementAuditCodes.TaskCancelDenied));
    }

    [Fact]
    public async Task Cancel_preserves_assignments_and_idempotent_repeat_vs_stale_token()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Cancel Idempotent CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Cancel Idempotent Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        var task = await CreateTaskAsync(client, assignee.EmployeeId, cancellationToken);
        var assignmentToken = task.Assignments[0].RowVersion;
        var cancelledBefore = await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskCancelled);

        using var cancel = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{task.Id}/cancel",
            task.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var cancelled = await cancel.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(cancelled);
        Assert.Equal(assignmentToken, cancelled!.Assignments[0].RowVersion);
        Assert.Equal(TaskAssignmentStatuses.PendingAcceptance, cancelled.Assignments[0].Status);
        Assert.Equal(
            cancelledBefore + 1,
            await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskCancelled));

        using var repeat = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{task.Id}/cancel",
            cancelled.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        var repeated = await repeat.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.Equal(cancelled.RowVersion, repeated!.RowVersion);
        Assert.Equal(
            cancelledBefore + 1,
            await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskCancelled));

        using var stale = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{task.Id}/cancel",
            task.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(
            cancelledBefore + 1,
            await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskCancelled));
    }

    [Fact]
    public async Task Archive_restore_and_archive_noop_for_terminal_tasks()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Archive CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Archive Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        var open = await CreateTaskAsync(client, assignee.EmployeeId, cancellationToken);
        using var refuseOpen = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{open.Id}/archive",
            open.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refuseOpen.StatusCode);

        using var cancel = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{open.Id}/cancel",
            open.RowVersion,
            cancellationToken);
        var cancelled = await cancel.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(cancelled);

        using var archive = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{cancelled!.Id}/archive",
            cancelled.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        var archived = await archive.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(archived!.ArchivedAt);
        var archivedAudit = await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskArchived);

        using var archiveNoOp = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{archived.Id}/archive",
            archived.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, archiveNoOp.StatusCode);
        var stillArchived = await archiveNoOp.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.Equal(archived.RowVersion, stillArchived!.RowVersion);
        Assert.Equal(archivedAudit, await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskArchived));

        using var restore = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{archived.Id}/restore",
            archived.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        var restored = await restore.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.Null(restored!.ArchivedAt);
        Assert.NotNull(restored.CancelledAt);

        var completedTask = await CreateTaskAsync(client, assignee.EmployeeId, cancellationToken);
        using var assigneeClient = Client(assignee);
        using var accept = await SendAssignmentAsync(
            assigneeClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{completedTask.Id}/assignments/{completedTask.Assignments[0].Id}/accept",
            completedTask.Assignments[0].RowVersion,
            Guid.NewGuid(),
            cancellationToken);
        var accepted = await accept.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        using var start = await SendAssignmentAsync(
            assigneeClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{completedTask.Id}/assignments/{accepted!.Assignments[0].Id}/start",
            accepted.Assignments[0].RowVersion,
            Guid.NewGuid(),
            cancellationToken);
        var started = await start.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        using var complete = await SendAssignmentAsync(
            assigneeClient,
            HttpMethod.Post,
            $"/api/v1/tasks/{completedTask.Id}/assignments/{started!.Assignments[0].Id}/complete",
            started.Assignments[0].RowVersion,
            Guid.NewGuid(),
            cancellationToken);
        var completed = await complete.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        using var archiveCompleted = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{completed!.Id}/archive",
            completed.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, archiveCompleted.StatusCode);
    }

    [Fact]
    public async Task List_filters_paging_ordering_and_include_archived()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("List Filters CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var marketing = await SeedEmployeeAsync(
            "List Filters Marketing",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var events = await SeedEmployeeAsync(
            "List Filters Events",
            departmentId: FoundationReferenceData.Departments.EventsId);
        var noDept = await SeedEmployeeAsync("List Filters NoDept");
        using var client = Client(ceo);

        var early = await CreateTaskAsync(
            client,
            [marketing.EmployeeId],
            cancellationToken,
            deadlineAt: "2026-10-01T12:00:00Z",
            title: "Early List Task");
        var late = await CreateTaskAsync(
            client,
            [events.EmployeeId],
            cancellationToken,
            deadlineAt: "2026-10-05T12:00:00Z",
            title: "Late List Task");
        var nullSnapshot = await CreateTaskAsync(
            client,
            [noDept.EmployeeId],
            cancellationToken,
            deadlineAt: "2026-10-03T12:00:00Z",
            title: "Null Snapshot Task");
        Assert.Null(nullSnapshot.Assignments[0].AssigneeDepartmentIdSnapshot);

        using var cancelEarly = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{early.Id}/cancel",
            early.RowVersion,
            cancellationToken);
        var cancelledEarly = await cancelEarly.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        using var archiveEarly = await SendRowVersionAsync(
            client,
            $"/api/v1/tasks/{cancelledEarly!.Id}/archive",
            cancelledEarly.RowVersion,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, archiveEarly.StatusCode);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/tasks?pageSize=101", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/tasks?page=0", cancellationToken)).StatusCode);

        using var pageOne = await client.GetAsync("/api/v1/tasks?page=1&pageSize=1", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, pageOne.StatusCode);
        var pageOneBody = await pageOne.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal(1, pageOneBody.GetProperty("page").GetInt32());
        Assert.Equal(1, pageOneBody.GetProperty("pageSize").GetInt32());
        Assert.Equal(1, pageOneBody.GetProperty("items").GetArrayLength());

        using var maxPage = await client.GetAsync("/api/v1/tasks?pageSize=100", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, maxPage.StatusCode);

        using var byAssignee = await client.GetAsync(
            $"/api/v1/tasks?assigneeEmployeeId={events.EmployeeId}",
            cancellationToken);
        var assigneeBody = await byAssignee.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Contains(
            assigneeBody.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == late.Id);

        using var byDepartment = await client.GetAsync(
            $"/api/v1/tasks?departmentId={FoundationReferenceData.Departments.MarketingId}",
            cancellationToken);
        var departmentBody = await byDepartment.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.DoesNotContain(
            departmentBody.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == nullSnapshot.Id);

        using var ordered = await client.GetAsync("/api/v1/tasks", cancellationToken);
        var orderedBody = await ordered.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var orderedIds = orderedBody.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("id").GetGuid())
            .ToArray();
        Assert.DoesNotContain(early.Id, orderedIds);
        var nullIndex = Array.IndexOf(orderedIds, nullSnapshot.Id);
        var lateIndex = Array.IndexOf(orderedIds, late.Id);
        Assert.True(nullIndex >= 0 && lateIndex >= 0 && nullIndex < lateIndex);

        using var withArchived = await client.GetAsync("/api/v1/tasks?includeArchived=true", cancellationToken);
        var archivedBody = await withArchived.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Contains(
            archivedBody.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == early.Id);
    }

    [Fact]
    public async Task Strict_json_unknown_property_on_create_returns_400()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Strict Json CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Strict Json Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        using var response = await client.PostAsync(
            "/api/v1/tasks",
            new StringContent(
                $$"""{"title":"Strict","priority":"Normal","deadlineAt":"2026-10-01T12:00:00Z","timeZoneId":"Etc/UTC","assigneeEmployeeIds":["{{assignee.EmployeeId}}"],"unexpected":true}""",
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Ceo_assign_no_department_employee_stores_null_snapshot()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Null Snapshot CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var noDept = await SeedEmployeeAsync("Null Snapshot Employee");
        using var client = Client(ceo);
        var task = await CreateTaskAsync(client, noDept.EmployeeId, cancellationToken);
        Assert.Null(task.Assignments[0].AssigneeDepartmentIdSnapshot);
    }

    [Fact]
    public async Task Head_cannot_assign_no_department_employee()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var head = await SeedEmployeeAsync(
            "NoDept Head",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);
        var noDept = await SeedEmployeeAsync("NoDept Target");
        using var client = Client(head);
        var deniedBefore = await CountAuditsAsync(head.EmployeeId, TaskManagementAuditCodes.TaskCreateDenied);
        using var response = await client.PostAsJsonAsync(
            "/api/v1/tasks",
            new
            {
                title = "Head NoDept",
                priority = "Normal",
                deadlineAt = "2026-10-01T12:00:00Z",
                timeZoneId = "Etc/UTC",
                assigneeEmployeeIds = new[] { noDept.EmployeeId },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountAuditsAsync(head.EmployeeId, TaskManagementAuditCodes.TaskCreateDenied));
    }

    [Fact]
    public async Task Ordinary_employee_sees_personal_assignment_in_list()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Personal List CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Personal List Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var assigneeClient = Client(assignee);
        using var response = await assigneeClient.GetAsync("/api/v1/tasks", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Contains(
            body.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == task.Id);
    }

    [Fact]
    public async Task Head_sees_snapshot_in_scope_task()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Scope Head CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Scope Head Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var head = await SeedEmployeeAsync(
            "Scope Head",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var headClient = Client(head);
        Assert.Equal(
            HttpStatusCode.OK,
            (await headClient.GetAsync($"/api/v1/tasks/{task.Id}", cancellationToken)).StatusCode);
        using var list = await headClient.GetAsync("/api/v1/tasks", cancellationToken);
        var body = await list.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Contains(
            body.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == task.Id);
    }

    private async Task<TaskResponse> CreateTaskAsync(
        HttpClient client,
        Guid assigneeEmployeeId,
        CancellationToken cancellationToken,
        string? deadlineAt = null,
        string? title = null) =>
        await CreateTaskAsync(client, [assigneeEmployeeId], cancellationToken, deadlineAt, title);

    private static async Task<TaskResponse> CreateTaskAsync(
        HttpClient client,
        IReadOnlyList<Guid> assigneeEmployeeIds,
        CancellationToken cancellationToken,
        string? deadlineAt = null,
        string? title = null)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/tasks",
            new
            {
                title = title ?? $"Task {Guid.NewGuid():N}",
                priority = "Normal",
                deadlineAt = deadlineAt ?? "2026-10-01T12:00:00Z",
                timeZoneId = "Etc/UTC",
                assigneeEmployeeIds,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var task = await response.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(task);
        return task!;
    }

    private static async Task<HttpResponseMessage> SendAssignmentAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        Guid rowVersion,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, url)
        {
            Content = new StringContent(
                $$"""{"rowVersion":"{{rowVersion}}"}""",
                Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Add("X-Operation-Id", operationId.ToString());
        return await client.SendAsync(request, cancellationToken);
    }

    private static async Task<HttpResponseMessage> SendAssignmentWithoutOperationIdAsync(
        HttpClient client,
        string url,
        Guid rowVersion,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(
                $$"""{"rowVersion":"{{rowVersion}}"}""",
                Encoding.UTF8,
                "application/json"),
        };
        return await client.SendAsync(request, cancellationToken);
    }

    private static async Task<HttpResponseMessage> SendRowVersionAsync(
        HttpClient client,
        string url,
        Guid rowVersion,
        CancellationToken cancellationToken)
    {
        return await client.PostAsJsonAsync(url, new { rowVersion }, cancellationToken);
    }

    private static async Task<HttpResponseMessage> SendReplaceAsync(
        HttpClient client,
        Guid taskId,
        Guid assignmentId,
        Guid rowVersion,
        Guid newAssigneeEmployeeId,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/tasks/{taskId}/assignments/{assignmentId}/replace")
        {
            Content = new StringContent(
                $$"""{"rowVersion":"{{rowVersion}}","newAssigneeEmployeeId":"{{newAssigneeEmployeeId}}"}""",
                Encoding.UTF8,
                "application/json"),
        };
        request.Headers.Add("X-Operation-Id", operationId.ToString());
        return await client.SendAsync(request, cancellationToken);
    }

    private HttpClient Client(SeededEmployee employee) =>
        factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

    private async Task<int> CountAuditsAsync(Guid actorEmployeeId, string actionCode)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.SharedAuditEvents.CountAsync(
            item =>
                item.ActorEmployeeId == actorEmployeeId &&
                item.ModuleCode == TaskManagementAuditCodes.ModuleCode &&
                item.ActionCode == actionCode,
            TestContext.Current.CancellationToken);
    }

    private async Task<SeededEmployee> SeedEmployeeAsync(
        string displayName,
        EmploymentStatus status = EmploymentStatus.Active,
        Guid? departmentId = null,
        Guid? roleId = null,
        Guid? roleScopeDepartmentId = null,
        bool committeeMember = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var subjectId = Guid.NewGuid().ToString("N");
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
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
                    .ToListAsync(TestContext.Current.CancellationToken);
                activeAssignments.ForEach(item => item.EndedAt = now);
            }

            if (role == FoundationReferenceData.Roles.HeadOfDepartmentId &&
                roleScopeDepartmentId is Guid scopeDepartment)
            {
                var activeAssignments = await database.EmployeeRoleAssignments
                    .Where(item =>
                        item.RoleId == role &&
                        item.ScopeDepartmentId == scopeDepartment &&
                        item.EndedAt == null)
                    .ToListAsync(TestContext.Current.CancellationToken);
                activeAssignments.ForEach(item => item.EndedAt = now);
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
        return new SeededEmployee(employee.Id, subjectId);
    }

    private sealed record SeededEmployee(Guid EmployeeId, string SubjectId);

    private sealed record TaskAssignmentResponse(
        Guid Id,
        Guid AssigneeEmployeeId,
        Guid? AssigneeDepartmentIdSnapshot,
        string Status,
        Guid RowVersion,
        Guid? ReplacementAssignmentId);

    private sealed record TaskResponse(
        Guid Id,
        string Title,
        string? Description,
        string Priority,
        DateTimeOffset DeadlineAt,
        string TimeZoneId,
        Guid RowVersion,
        DateTimeOffset? CancelledAt,
        DateTimeOffset? ArchivedAt,
        IReadOnlyList<TaskAssignmentResponse> Assignments);
}
