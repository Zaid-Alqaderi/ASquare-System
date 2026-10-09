using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class ReportsAndNotesApiTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public async Task Private_notes_are_owner_only_and_preserve_archive_and_concurrency_rules()
    {
        var ct = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Note owner");
        var outsider = await SeedEmployeeAsync("Note outsider");
        using var ownerClient = Client(owner);
        using var outsiderClient = Client(outsider);

        using var create = await ownerClient.PostAsJsonAsync("/api/v1/notes", new { title = "  Plan  ", body = "  Private details  " }, ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(ct));
        var noteId = created.RootElement.GetProperty("id").GetGuid();
        var version = created.RootElement.GetProperty("rowVersion").GetGuid();
        Assert.Equal("Plan", created.RootElement.GetProperty("title").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await outsiderClient.GetAsync($"/api/v1/notes/{noteId}", ct)).StatusCode);
        using var outsiderList = JsonDocument.Parse(await outsiderClient.GetStringAsync("/api/v1/notes", ct));
        Assert.Equal(0, outsiderList.RootElement.GetProperty("totalCount").GetInt32());

        using var stale = await ownerClient.PatchAsJsonAsync($"/api/v1/notes/{noteId}", new { rowVersion = Guid.NewGuid(), title = "Stale", body = "Rejected" }, ct);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        using var archive = await ownerClient.PostAsJsonAsync($"/api/v1/notes/{noteId}/archive", new { rowVersion = version }, ct);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        using var archived = JsonDocument.Parse(await archive.Content.ReadAsStringAsync(ct));
        Assert.True(archived.RootElement.GetProperty("isArchived").GetBoolean());
        var archivedVersion = archived.RootElement.GetProperty("rowVersion").GetGuid();

        using var defaultList = JsonDocument.Parse(await ownerClient.GetStringAsync("/api/v1/notes", ct));
        Assert.Equal(0, defaultList.RootElement.GetProperty("totalCount").GetInt32());
        using var allList = JsonDocument.Parse(await ownerClient.GetStringAsync("/api/v1/notes?includeArchived=true", ct));
        Assert.Contains(allList.RootElement.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == noteId);

        using var restore = await ownerClient.PostAsJsonAsync($"/api/v1/notes/{noteId}/restore", new { rowVersion = archivedVersion }, ct);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
    }

    [Fact]
    public async Task Employee_report_routes_to_department_head_and_only_assigned_reviewer_can_return_and_approve()
    {
        var ct = TestContext.Current.CancellationToken;
        var department = FoundationReferenceData.Departments.MarketingId;
        var head = await SeedEmployeeAsync("Report head", department, FoundationReferenceData.Roles.HeadOfDepartmentId, department);
        var employee = await SeedEmployeeAsync("Report author", department, FoundationReferenceData.Roles.EmployeeId);
        var outsider = await SeedEmployeeAsync("Report outsider", FoundationReferenceData.Departments.EventsId, FoundationReferenceData.Roles.EmployeeId);
        using var authorClient = Client(employee);
        using var headClient = Client(head);
        using var outsiderClient = Client(outsider);

        using var create = await authorClient.PostAsJsonAsync("/api/v1/reports", new { title = "Weekly", body = "Delivery summary" }, ct);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var draft = JsonDocument.Parse(await create.Content.ReadAsStringAsync(ct));
        var reportId = draft.RootElement.GetProperty("id").GetGuid();
        var draftVersion = draft.RootElement.GetProperty("rowVersion").GetGuid();

        using var upload = new MultipartFormDataContent();
        var pdf = new ByteArrayContent("%PDF-1.4\nreport attachment"u8.ToArray());
        pdf.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
        upload.Add(pdf, "file", "evidence.pdf");
        upload.Add(new StringContent(draftVersion.ToString("D")), "rowVersion");
        using var uploadResponse = await authorClient.PostAsync($"/api/v1/reports/{reportId}/attachments", upload, ct);
        Assert.Equal(HttpStatusCode.OK, uploadResponse.StatusCode);
        using var withAttachment = JsonDocument.Parse(await uploadResponse.Content.ReadAsStringAsync(ct));
        draftVersion = withAttachment.RootElement.GetProperty("rowVersion").GetGuid();
        var attachmentId = Assert.Single(withAttachment.RootElement.GetProperty("attachments").EnumerateArray()).GetProperty("id").GetGuid();

        using var submit = await authorClient.PostAsJsonAsync($"/api/v1/reports/{reportId}/submit", new { rowVersion = draftVersion }, ct);
        Assert.Equal(HttpStatusCode.OK, submit.StatusCode);
        using var submitted = JsonDocument.Parse(await submit.Content.ReadAsStringAsync(ct));
        Assert.Equal(head.EmployeeId, Assert.Single(submitted.RootElement.GetProperty("recipients").EnumerateArray()).GetProperty("reviewerEmployeeId").GetGuid());
        var submittedVersion = submitted.RootElement.GetProperty("rowVersion").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await outsiderClient.GetAsync($"/api/v1/reports/{reportId}", ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsiderClient.GetAsync($"/api/v1/reports/{reportId}/attachments/{attachmentId}/download", ct)).StatusCode);
        using var headDownload = await headClient.GetAsync($"/api/v1/reports/{reportId}/attachments/{attachmentId}/download", ct);
        Assert.Equal(HttpStatusCode.OK, headDownload.StatusCode);
        Assert.Equal("no-store", headDownload.Headers.CacheControl?.ToString());
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(await headDownload.Content.ReadAsByteArrayAsync(ct)));
        Assert.Equal(HttpStatusCode.NotFound, (await outsiderClient.PostAsJsonAsync($"/api/v1/reports/{reportId}/review", new { rowVersion = submittedVersion, decision = "Approved" }, ct)).StatusCode);
        using var inbox = JsonDocument.Parse(await headClient.GetStringAsync("/api/v1/reports?view=inbox", ct));
        Assert.Contains(inbox.RootElement.GetProperty("items").EnumerateArray(), item => item.GetProperty("id").GetGuid() == reportId);

        using var returned = await headClient.PostAsJsonAsync($"/api/v1/reports/{reportId}/review", new { rowVersion = submittedVersion, decision = "Returned", comment = "Add the delivery date." }, ct);
        Assert.Equal(HttpStatusCode.OK, returned.StatusCode);
        using var returnedBody = JsonDocument.Parse(await returned.Content.ReadAsStringAsync(ct));
        Assert.Equal("Returned", returnedBody.RootElement.GetProperty("status").GetString());
        var returnedVersion = returnedBody.RootElement.GetProperty("rowVersion").GetGuid();
        using var returnedList = JsonDocument.Parse(await authorClient.GetStringAsync("/api/v1/reports?view=mine", ct));
        var returnedSummary = returnedList.RootElement.GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("id").GetGuid() == reportId);
        Assert.Equal("Add the delivery date.", returnedSummary.GetProperty("latestReturnComment").GetString());

        using var edit = await authorClient.PatchAsJsonAsync($"/api/v1/reports/{reportId}", new { rowVersion = returnedVersion, title = "Weekly", body = "Delivery summary for Friday" }, ct);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);
        using var edited = JsonDocument.Parse(await edit.Content.ReadAsStringAsync(ct));
        using var resubmit = await authorClient.PostAsJsonAsync($"/api/v1/reports/{reportId}/submit", new { rowVersion = edited.RootElement.GetProperty("rowVersion").GetGuid() }, ct);
        using var resubmitted = JsonDocument.Parse(await resubmit.Content.ReadAsStringAsync(ct));
        Assert.Equal(2, resubmitted.RootElement.GetProperty("submissionNumber").GetInt32());

        using var approve = await headClient.PostAsJsonAsync($"/api/v1/reports/{reportId}/review", new { rowVersion = resubmitted.RootElement.GetProperty("rowVersion").GetGuid(), decision = "Approved", comment = "Complete." }, ct);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        using var approved = JsonDocument.Parse(await approve.Content.ReadAsStringAsync(ct));
        Assert.Equal("Approved", approved.RootElement.GetProperty("status").GetString());
        Assert.Equal(2, approved.RootElement.GetProperty("recipients").EnumerateArray().Count());
    }

    [Fact]
    public async Task Upward_routes_and_ceo_downward_cascade_follow_the_locked_hierarchy()
    {
        var ct = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Reports CEO", roleId: FoundationReferenceData.Roles.CeoId);
        var admin = await SeedEmployeeAsync("Reports admin", roleId: FoundationReferenceData.Roles.AdministrationId);
        var head = await SeedEmployeeAsync("Reports head upper", FoundationReferenceData.Departments.EventsId, FoundationReferenceData.Roles.HeadOfDepartmentId, FoundationReferenceData.Departments.EventsId);
        var employee = await SeedEmployeeAsync("Reports employee lower", FoundationReferenceData.Departments.ItSolutionsId, FoundationReferenceData.Roles.EmployeeId);
        var committee = await SeedEmployeeAsync("Reports committee", committeeMember: true);

        var headRecipients = await CreateAndSubmitAsync(head, ct);
        Assert.Contains(headRecipients, item => item.EmployeeId == ceo.EmployeeId && item.Kind == "CEO");
        Assert.Contains(headRecipients, item => item.EmployeeId == admin.EmployeeId && item.Kind == "Administration");
        var committeeRecipients = await CreateAndSubmitAsync(committee, ct);
        Assert.Equal(new Recipient(ceo.EmployeeId, "CEO"), Assert.Single(committeeRecipients));

        using var ceoClient = Client(ceo);
        using var ceoCreate = await ceoClient.PostAsJsonAsync("/api/v1/reports", new { title = "CEO cascade", body = "Company direction" }, ct);
        using var ceoDraft = JsonDocument.Parse(await ceoCreate.Content.ReadAsStringAsync(ct));
        using var ceoSubmit = await ceoClient.PostAsJsonAsync($"/api/v1/reports/{ceoDraft.RootElement.GetProperty("id").GetGuid()}/submit", new { rowVersion = ceoDraft.RootElement.GetProperty("rowVersion").GetGuid() }, ct);
        Assert.Equal(HttpStatusCode.OK, ceoSubmit.StatusCode);
        var reportId = ceoDraft.RootElement.GetProperty("id").GetGuid();
        var cascade = JsonDocument.Parse(await ceoSubmit.Content.ReadAsStringAsync(ct));
        Assert.Contains(CurrentRecipients(cascade), item => item.EmployeeId == admin.EmployeeId && item.Kind == "Administration");

        cascade = await ApproveCurrentStageAsync(reportId, cascade, "Administration", ct);
        Assert.Contains(CurrentRecipients(cascade), item => item.EmployeeId == head.EmployeeId && item.Kind == "DepartmentHead");

        cascade = await ApproveCurrentStageAsync(reportId, cascade, "DepartmentHead", ct);
        Assert.Contains(CurrentRecipients(cascade), item => item.EmployeeId == employee.EmployeeId && item.Kind == "Employee");

        cascade = await ApproveCurrentStageAsync(reportId, cascade, "Employee", ct);
        Assert.Equal("Approved", cascade.RootElement.GetProperty("status").GetString());
        cascade.Dispose();
    }

    private async Task<JsonDocument> ApproveCurrentStageAsync(Guid reportId, JsonDocument current, string expectedKind, CancellationToken ct)
    {
        var recipients = CurrentRecipients(current);
        Assert.NotEmpty(recipients);
        Assert.All(recipients, recipient => Assert.Equal(expectedKind, recipient.Kind));
        foreach (var recipient in recipients)
        {
            using var reviewerClient = Client(new SeededEmployee(recipient.EmployeeId));
            using var response = await reviewerClient.PostAsJsonAsync(
                $"/api/v1/reports/{reportId}/review",
                new { rowVersion = current.RootElement.GetProperty("rowVersion").GetGuid(), decision = "Approved" },
                ct);
            response.EnsureSuccessStatusCode();
            var next = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            current.Dispose();
            current = next;
        }

        return current;
    }

    private static List<Recipient> CurrentRecipients(JsonDocument report)
    {
        var submissionNumber = report.RootElement.GetProperty("submissionNumber").GetInt32();
        return report.RootElement.GetProperty("recipients").EnumerateArray()
            .Where(item => item.GetProperty("submissionNumber").GetInt32() == submissionNumber)
            .Select(item => new Recipient(
                item.GetProperty("reviewerEmployeeId").GetGuid(),
                item.GetProperty("recipientKind").GetString()!))
            .ToList();
    }

    private async Task<List<Recipient>> CreateAndSubmitAsync(SeededEmployee author, CancellationToken ct)
    {
        using var client = Client(author);
        using var create = await client.PostAsJsonAsync("/api/v1/reports", new { title = "Routing", body = "Routing proof" }, ct);
        create.EnsureSuccessStatusCode();
        using var draft = JsonDocument.Parse(await create.Content.ReadAsStringAsync(ct));
        using var submit = await client.PostAsJsonAsync($"/api/v1/reports/{draft.RootElement.GetProperty("id").GetGuid()}/submit", new { rowVersion = draft.RootElement.GetProperty("rowVersion").GetGuid() }, ct);
        submit.EnsureSuccessStatusCode();
        using var submitted = JsonDocument.Parse(await submit.Content.ReadAsStringAsync(ct));
        return submitted.RootElement.GetProperty("recipients").EnumerateArray().Select(item => new Recipient(item.GetProperty("reviewerEmployeeId").GetGuid(), item.GetProperty("recipientKind").GetString()!)).ToList();
    }

    private HttpClient Client(SeededEmployee employee) => factory.WithVerifiedIdentity("reports-tests", "tenant", employee.EmployeeId.ToString()).CreateClient();

    private async Task<SeededEmployee> SeedEmployeeAsync(string displayName, Guid? departmentId = null, Guid? roleId = null, Guid? roleScopeDepartmentId = null, bool committeeMember = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee { Id = Guid.NewGuid(), EmployeeNumber = Guid.NewGuid().ToString("N")[..8], Username = $"test-{Guid.NewGuid():N}", DisplayName = displayName, WorkEmail = $"{Guid.NewGuid():N}@example.test", EmploymentStatus = EmploymentStatus.Active, HiredAt = now, ActivatedAt = now, CreatedAt = now, UpdatedAt = now, RowVersion = Guid.NewGuid() };
        database.Employees.Add(employee);
        if (departmentId is Guid department) database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership { Id = Guid.NewGuid(), EmployeeId = employee.Id, DepartmentId = department, StartedAt = now, AssignedByEmployeeId = employee.Id, CreatedAt = now });
        if (roleId is Guid role)
        {
            if (role == FoundationReferenceData.Roles.CeoId) (await database.EmployeeRoleAssignments.Where(x => x.RoleId == role && x.EndedAt == null).ToListAsync(TestContext.Current.CancellationToken)).ForEach(x => x.EndedAt = now);
            if (role == FoundationReferenceData.Roles.HeadOfDepartmentId && roleScopeDepartmentId is Guid scopeDepartment) (await database.EmployeeRoleAssignments.Where(x => x.RoleId == role && x.ScopeDepartmentId == scopeDepartment && x.EndedAt == null).ToListAsync(TestContext.Current.CancellationToken)).ForEach(x => x.EndedAt = now);
            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment { Id = Guid.NewGuid(), EmployeeId = employee.Id, RoleId = role, ScopeDepartmentId = roleScopeDepartmentId, StartedAt = now, AssignedByEmployeeId = employee.Id, CreatedAt = now });
        }
        if (committeeMember) database.OrganizationalGroupMemberships.Add(new OrganizationalGroupMembership { Id = Guid.NewGuid(), OrganizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId, EmployeeId = employee.Id, StartedAt = now, AssignedByEmployeeId = employee.Id, CreatedAt = now });
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new SeededEmployee(employee.Id);
    }

    private sealed record SeededEmployee(Guid EmployeeId);
    private sealed record Recipient(Guid EmployeeId, string Kind);
}
