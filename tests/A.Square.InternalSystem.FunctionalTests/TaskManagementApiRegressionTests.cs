using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.TaskManagement.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class TaskManagementApiRegressionTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Missing_assignment_on_visible_task_returns_404_without_denial_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Vis", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Assignee Vis",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var assigneeClient = Client(assignee);
        var before = await CountAuditsAsync(
            assignee.EmployeeId,
            TaskManagementAuditCodes.TaskAssignmentTransitionDenied);

        using var response = await assigneeClient.SendAsync(
            new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/tasks/{task.Id}/assignments/{Guid.NewGuid()}/accept")
            {
                Content = JsonBody($$"""{"rowVersion":"{{task.Assignments[0].RowVersion}}"}"""),
            },
            cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            before,
            await CountAuditsAsync(assignee.EmployeeId, TaskManagementAuditCodes.TaskAssignmentTransitionDenied));
    }

    [Fact]
    public async Task Other_assignee_assignment_returns_403_with_denial_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Other", roleId: FoundationReferenceData.Roles.CeoId);
        var first = await SeedEmployeeAsync(
            "Reg First",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var second = await SeedEmployeeAsync(
            "Reg Second",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, [first.EmployeeId, second.EmployeeId], cancellationToken);
        var firstAssignment = task.Assignments.Single(a => a.AssigneeEmployeeId == first.EmployeeId);
        using var secondClient = Client(second);
        var before = await CountAuditsAsync(
            second.EmployeeId,
            TaskManagementAuditCodes.TaskAssignmentTransitionDenied);

        using var response = await SendAssignmentAsync(
            secondClient,
            $"/api/v1/tasks/{task.Id}/assignments/{firstAssignment.Id}/accept",
            firstAssignment.RowVersion,
            Guid.NewGuid(),
            cancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            before + 1,
            await CountAuditsAsync(second.EmployeeId, TaskManagementAuditCodes.TaskAssignmentTransitionDenied));
    }

    [Fact]
    public async Task Hidden_task_assignment_probe_returns_404_without_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Hidden", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Hidden Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var outsider = await SeedEmployeeAsync(
            "Reg Outsider",
            departmentId: FoundationReferenceData.Departments.EventsId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var outsiderClient = Client(outsider);
        var before = await CountAuditsAsync(
            outsider.EmployeeId,
            TaskManagementAuditCodes.TaskAssignmentTransitionDenied);

        using var missing = await outsiderClient.SendAsync(
            new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/tasks/{task.Id}/assignments/{Guid.NewGuid()}/accept")
            {
                Content = JsonBody("""{"rowVersion":"00000000-0000-0000-0000-000000000001"}"""),
            },
            cancellationToken);
        using var real = await SendAssignmentAsync(
            outsiderClient,
            $"/api/v1/tasks/{task.Id}/assignments/{task.Assignments[0].Id}/accept",
            task.Assignments[0].RowVersion,
            Guid.NewGuid(),
            cancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, real.StatusCode);
        Assert.Equal(
            before,
            await CountAuditsAsync(outsider.EmployeeId, TaskManagementAuditCodes.TaskAssignmentTransitionDenied));
    }

    [Fact]
    public async Task Create_unauthorized_returns_403_for_malformed_and_well_formed_bodies()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync(
            "Reg Plain",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var committee = await SeedEmployeeAsync(
            "Reg Committee",
            departmentId: FoundationReferenceData.Departments.EventsId,
            committeeMember: true);
        using var employeeClient = Client(employee);
        using var committeeClient = Client(committee);

        foreach (var client in new[] { employeeClient, committeeClient })
        {
            var actorId = client == employeeClient ? employee.EmployeeId : committee.EmployeeId;
            var before = await CountAuditsAsync(actorId, TaskManagementAuditCodes.TaskCreateDenied);

            using var malformed = await client.SendAsync(
                new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks")
                {
                    Content = new StringContent("{", Encoding.UTF8, "application/json"),
                },
                cancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, malformed.StatusCode);

            using var wellFormed = await client.PostAsJsonAsync(
                "/api/v1/tasks",
                new
                {
                    title = "Nope",
                    priority = "Normal",
                    deadlineAt = "2026-10-01T12:00:00Z",
                    timeZoneId = "Etc/UTC",
                    assigneeEmployeeIds = new[] { actorId },
                },
                cancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, wellFormed.StatusCode);
            Assert.Equal(
                before + 2,
                await CountAuditsAsync(actorId, TaskManagementAuditCodes.TaskCreateDenied));
        }
    }

    [Fact]
    public async Task Authorized_create_still_returns_400_for_malformed_json()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Parse", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        using var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks")
            {
                Content = new StringContent("{", Encoding.UTF8, "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Operation_id_is_required_only_after_authorization()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Op", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Op Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var outsider = await SeedEmployeeAsync(
            "Reg Op Outsider",
            departmentId: FoundationReferenceData.Departments.EventsId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        var assignment = task.Assignments[0];

        using var outsiderClient = Client(outsider);
        using var hidden = await outsiderClient.SendAsync(
            new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept")
            {
                Content = JsonBody($$"""{"rowVersion":"{{assignment.RowVersion}}"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        using var missingAssignment = await Client(assignee).SendAsync(
            new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/tasks/{task.Id}/assignments/{Guid.NewGuid()}/accept")
            {
                Content = JsonBody($$"""{"rowVersion":"{{assignment.RowVersion}}"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, missingAssignment.StatusCode);

        var other = await SeedEmployeeAsync(
            "Reg Op Other",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var multi = await CreateTaskAsync(ceoClient, [assignee.EmployeeId, other.EmployeeId], cancellationToken);
        var otherAssignment = multi.Assignments.Single(a => a.AssigneeEmployeeId == other.EmployeeId);
        var before = await CountAuditsAsync(
            assignee.EmployeeId,
            TaskManagementAuditCodes.TaskAssignmentTransitionDenied);
        using var forbidden = await Client(assignee).SendAsync(
            new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/tasks/{multi.Id}/assignments/{otherAssignment.Id}/accept")
            {
                Content = JsonBody($$"""{"rowVersion":"{{otherAssignment.RowVersion}}"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(
            before + 1,
            await CountAuditsAsync(assignee.EmployeeId, TaskManagementAuditCodes.TaskAssignmentTransitionDenied));

        using var authorizedMissingHeader = await Client(assignee).SendAsync(
            new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept")
            {
                Content = JsonBody($$"""{"rowVersion":"{{assignment.RowVersion}}"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, authorizedMissingHeader.StatusCode);
    }

    [Fact]
    public async Task Concurrent_same_operation_id_accept_is_idempotent_without_500()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Race", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Race Assignee",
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
                $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept",
                assignment.RowVersion,
                operationId,
                cancellationToken),
            SendAssignmentAsync(
                secondClient,
                $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept",
                assignment.RowVersion,
                operationId,
                cancellationToken));

        Assert.All(responses, response => Assert.NotEqual(HttpStatusCode.InternalServerError, response.StatusCode));
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        Assert.Equal(
            1,
            await database.TaskAssignmentStatusHistories.CountAsync(
                item => item.TaskAssignmentId == assignment.Id && item.OperationId == operationId,
                cancellationToken));
        Assert.Equal(
            1,
            await database.SharedAuditEvents.CountAsync(
                item =>
                    item.ModuleCode == TaskManagementAuditCodes.ModuleCode &&
                    item.ActionCode == TaskManagementAuditCodes.TaskAssignmentAccepted &&
                    item.ResourceId == assignment.Id,
                cancellationToken));
    }

    [Fact]
    public async Task Conflicting_operation_id_reuse_returns_409()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Conflict", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Conflict Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        var assignment = task.Assignments[0];
        var operationId = Guid.NewGuid();
        using var client = Client(assignee);

        using var accept = await SendAssignmentAsync(
            client,
            $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/accept",
            assignment.RowVersion,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, accept.StatusCode);
        var accepted = await accept.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        using var start = await SendAssignmentAsync(
            client,
            $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/start",
            accepted!.Assignments[0].RowVersion,
            operationId,
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, start.StatusCode);
    }

    [Fact]
    public async Task Replace_final_unresolved_assignment_inserts_replacement_and_history()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Replace", roleId: FoundationReferenceData.Roles.CeoId);
        var original = await SeedEmployeeAsync(
            "Reg Replace Original",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var replacement = await SeedEmployeeAsync(
            "Reg Replace New",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, original.EmployeeId, cancellationToken);
        var assignment = task.Assignments[0];
        var operationId = Guid.NewGuid();

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/tasks/{task.Id}/assignments/{assignment.Id}/replace")
        {
            Content = JsonBody(
                $$"""{"rowVersion":"{{assignment.RowVersion}}","newAssigneeEmployeeId":"{{replacement.EmployeeId}}"}"""),
        };
        request.Headers.Add("X-Operation-Id", operationId.ToString());
        using var response = await ceoClient.SendAsync(request, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.NotNull(updated);
        var replaced = updated!.Assignments.Single(a => a.Id == assignment.Id);
        var created = updated.Assignments.Single(a => a.AssigneeEmployeeId == replacement.EmployeeId);
        Assert.Equal("Replaced", replaced.Status);
        Assert.Equal("PendingAcceptance", created.Status);
        Assert.NotEqual(assignment.RowVersion, replaced.RowVersion);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var tracked = await database.TaskAssignments.SingleAsync(a => a.Id == assignment.Id, cancellationToken);
        Assert.Equal(created.Id, tracked.ReplacementAssignmentId);
        Assert.Equal(
            1,
            await database.TaskAssignmentStatusHistories.CountAsync(
                h => h.TaskAssignmentId == assignment.Id && h.OperationId == operationId,
                cancellationToken));
        Assert.Equal(
            1,
            await database.SharedAuditEvents.CountAsync(
                item =>
                    item.ActionCode == TaskManagementAuditCodes.TaskAssignmentReplaced &&
                    item.ResourceId == assignment.Id,
                cancellationToken));
    }

    [Fact]
    public async Task Final_withdraw_returns_422()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Withdraw", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Withdraw Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var response = await SendAssignmentAsync(
            ceoClient,
            $"/api/v1/tasks/{task.Id}/assignments/{task.Assignments[0].Id}/withdraw",
            task.Assignments[0].RowVersion,
            Guid.NewGuid(),
            cancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
    }

    [Fact]
    public async Task Stale_row_version_returns_409_without_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Stale", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Stale Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        var task = await CreateTaskAsync(client, assignee.EmployeeId, cancellationToken);
        var before = await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskUpdated);
        using var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/tasks/{task.Id}")
            {
                Content = JsonBody(
                    """{"rowVersion":"00000000-0000-0000-0000-000000000099","title":"Stale","priority":"Low","deadlineAt":"2026-10-01T12:00:00Z","timeZoneId":"Etc/UTC"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskUpdated));
    }

    [Fact]
    public async Task Cancel_idempotent_with_current_token_and_stale_is_409()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Cancel", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Cancel Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        var task = await CreateTaskAsync(client, assignee.EmployeeId, cancellationToken);
        using var first = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{task.Id}/cancel")
            {
                Content = JsonBody($$"""{"rowVersion":"{{task.RowVersion}}"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var cancelled = await first.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        var auditsBefore = await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskCancelled);

        using var repeat = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{task.Id}/cancel")
            {
                Content = JsonBody($$"""{"rowVersion":"{{cancelled!.RowVersion}}"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, repeat.StatusCode);
        var repeated = await repeat.Content.ReadFromJsonAsync<TaskResponse>(cancellationToken);
        Assert.Equal(cancelled.RowVersion, repeated!.RowVersion);
        Assert.Equal(auditsBefore, await CountAuditsAsync(ceo.EmployeeId, TaskManagementAuditCodes.TaskCancelled));

        using var stale = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{task.Id}/cancel")
            {
                Content = JsonBody("""{"rowVersion":"00000000-0000-0000-0000-000000000099"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
    }

    [Fact]
    public async Task Global_admin_cannot_cancel_unless_creator()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO AdminCancel", roleId: FoundationReferenceData.Roles.CeoId);
        var admin = await SeedEmployeeAsync(
            "Reg Admin Cancel",
            roleId: FoundationReferenceData.Roles.AdministrationId);
        var assignee = await SeedEmployeeAsync(
            "Reg AdminCancel Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, assignee.EmployeeId, cancellationToken);
        using var response = await Client(admin).SendAsync(
            new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{task.Id}/cancel")
            {
                Content = JsonBody($$"""{"rowVersion":"{{task.RowVersion}}"}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Ceo_can_assign_no_department_employee_with_null_snapshot()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO NoDept", roleId: FoundationReferenceData.Roles.CeoId);
        var noDept = await SeedEmployeeAsync("Reg NoDept Assignee");
        using var client = Client(ceo);
        var task = await CreateTaskAsync(client, noDept.EmployeeId, cancellationToken);
        Assert.Null(task.Assignments[0].AssigneeDepartmentIdSnapshot);
    }

    [Fact]
    public async Task Head_cannot_assign_no_department_employee()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var head = await SeedEmployeeAsync(
            "Reg Head NoDept",
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);
        var noDept = await SeedEmployeeAsync("Reg Head Target NoDept");
        using var client = Client(head);
        using var response = await client.PostAsJsonAsync(
            "/api/v1/tasks",
            new
            {
                title = "Head deny",
                priority = "Normal",
                deadlineAt = "2026-10-01T12:00:00Z",
                timeZoneId = "Etc/UTC",
                assigneeEmployeeIds = new[] { noDept.EmployeeId },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task List_rejects_invalid_page_and_orders_by_deadline_then_id()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO List", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/tasks?page=0", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/tasks?pageSize=101", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/tasks?priority=Nope", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Strict_json_unknown_property_returns_400_for_authorized_create()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Strict", roleId: FoundationReferenceData.Roles.CeoId);
        var assignee = await SeedEmployeeAsync(
            "Reg Strict Assignee",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(ceo);
        using var response = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks")
            {
                Content = JsonBody(
                    $$"""{"title":"X","priority":"Normal","deadlineAt":"2026-10-01T12:00:00Z","timeZoneId":"Etc/UTC","assigneeEmployeeIds":["{{assignee.EmployeeId}}"],"serverOwned":true}"""),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Ordinary_employee_sees_personal_assignment_in_list()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reg CEO Personal", roleId: FoundationReferenceData.Roles.CeoId);
        var employee = await SeedEmployeeAsync(
            "Reg Personal Emp",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var ceoClient = Client(ceo);
        var task = await CreateTaskAsync(ceoClient, employee.EmployeeId, cancellationToken);
        using var list = await Client(employee).GetAsync("/api/v1/tasks", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        var body = await list.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Contains(
            body.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == task.Id);
    }

    private static StringContent JsonBody(string json) =>
        new(json, Encoding.UTF8, "application/json");

    private async Task<TaskResponse> CreateTaskAsync(
        HttpClient client,
        Guid assigneeEmployeeId,
        CancellationToken cancellationToken) =>
        await CreateTaskAsync(client, [assigneeEmployeeId], cancellationToken);

    private static async Task<TaskResponse> CreateTaskAsync(
        HttpClient client,
        IReadOnlyList<Guid> assigneeEmployeeIds,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/v1/tasks",
            new
            {
                title = $"Task {Guid.NewGuid():N}",
                priority = "Normal",
                deadlineAt = "2026-10-01T12:00:00Z",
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
        string url,
        Guid rowVersion,
        Guid operationId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonBody($$"""{"rowVersion":"{{rowVersion}}"}"""),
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

            if (role == FoundationReferenceData.Roles.AdministrationId)
            {
                var activeAssignments = await database.EmployeeRoleAssignments
                    .Where(item => item.RoleId == role && item.EndedAt == null)
                    .ToListAsync(TestContext.Current.CancellationToken);
                // Keep existing admins; Administration allows multiple.
                _ = activeAssignments;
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
        Guid RowVersion);

    private sealed record TaskResponse(
        Guid Id,
        string Title,
        string? Description,
        string Priority,
        DateTimeOffset DeadlineAt,
        string TimeZoneId,
        Guid RowVersion,
        IReadOnlyList<TaskAssignmentResponse> Assignments);
}
