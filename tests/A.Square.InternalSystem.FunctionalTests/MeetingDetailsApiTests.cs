using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.MeetingDetails.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class MeetingDetailsApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Production_style_anonymous_returns_401_and_flat_route_is_absent()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync($"/api/v1/calendar/{Guid.NewGuid()}/details", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await anonymous.GetAsync("/api/v1/meeting-details", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Ceo_can_create_get_and_patch_department_meeting_details_with_parent_object()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync($"MD CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();

        var createCalendar = await client.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.DepartmentMeeting,
                title = $"MD Dept {suffix}",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
                departmentId = FoundationReferenceData.Departments.MarketingId,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createCalendar.StatusCode);
        using var calendarDoc = JsonDocument.Parse(await createCalendar.Content.ReadAsStringAsync(cancellationToken));
        var entryId = calendarDoc.RootElement.GetProperty("id").GetGuid();

        var post = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details",
            new
            {
                summary = "Kickoff summary",
                discussionPoints = new[] { new { content = "Point one" } },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        Assert.Equal($"/api/v1/calendar/{entryId}/details", post.Headers.Location?.ToString());
        using var created = JsonDocument.Parse(await post.Content.ReadAsStringAsync(cancellationToken));
        AssertParentAllowlist(created.RootElement.GetProperty("parent"), timed: false);
        var rowVersion = created.RootElement.GetProperty("rowVersion").GetGuid();

        var get = await client.GetAsync($"/api/v1/calendar/{entryId}/details", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);

        var patch = await client.PatchAsync(
            $"/api/v1/calendar/{entryId}/details",
            new StringContent(
                JsonSerializer.Serialize(new
                {
                    rowVersion,
                    additionalNotes = "Follow-up notes",
                }),
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);

        Assert.Equal(
            1,
            await CountAuditsAsync(ceo.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsCreated));
        Assert.Equal(
            1,
            await CountAuditsAsync(ceo.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsUpdated));
    }

    [Fact]
    public async Task Hidden_and_missing_parents_return_identical_empty_404()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var committee = await SeedEmployeeAsync(
            $"MD Committee {suffix}",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);
        var outsider = await SeedEmployeeAsync(
            $"MD Outsider {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.EmployeeId);

        using var creatorClient = factory.WithVerifiedIdentity(Provider, Tenant, committee.SubjectId).CreateClient();
        var createCalendar = await creatorClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.ClientMeeting,
                title = $"Hidden {suffix}",
                clientNameSnapshot = "Acme",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-05",
                endDate = "2026-10-05",
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createCalendar.StatusCode);
        using var calendarDoc = JsonDocument.Parse(await createCalendar.Content.ReadAsStringAsync(cancellationToken));
        var hiddenId = calendarDoc.RootElement.GetProperty("id").GetGuid();
        var missingId = Guid.NewGuid();

        using var outsiderClient = factory.WithVerifiedIdentity(Provider, Tenant, outsider.SubjectId).CreateClient();
        var hidden = await outsiderClient.GetAsync($"/api/v1/calendar/{hiddenId}/details", cancellationToken);
        var missing = await outsiderClient.GetAsync($"/api/v1/calendar/{missingId}/details", cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(
            await missing.Content.ReadAsByteArrayAsync(cancellationToken),
            await hidden.Content.ReadAsByteArrayAsync(cancellationToken));
    }

    [Fact]
    public async Task Hidden_malformed_mutations_match_nonexistent_404_without_manage_denied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var committee = await SeedEmployeeAsync(
            $"MD Hidden Body Committee {suffix}",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);
        var outsider = await SeedEmployeeAsync(
            $"MD Hidden Body Outsider {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.EmployeeId);

        using var creatorClient = factory.WithVerifiedIdentity(Provider, Tenant, committee.SubjectId).CreateClient();
        var createCalendar = await creatorClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.ClientMeeting,
                title = $"Hidden Body {suffix}",
                clientNameSnapshot = "Acme",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-06",
                endDate = "2026-10-06",
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createCalendar.StatusCode);
        using var calendarDoc = JsonDocument.Parse(await createCalendar.Content.ReadAsStringAsync(cancellationToken));
        var hiddenId = calendarDoc.RootElement.GetProperty("id").GetGuid();
        var missingId = Guid.NewGuid();

        using var outsiderClient = factory.WithVerifiedIdentity(Provider, Tenant, outsider.SubjectId).CreateClient();
        using var malformedBody = new StringContent("{not-json", Encoding.UTF8, "application/json");

        var hiddenPost = await outsiderClient.PostAsync(
            $"/api/v1/calendar/{hiddenId}/details",
            malformedBody,
            cancellationToken);
        var missingPost = await outsiderClient.PostAsync(
            $"/api/v1/calendar/{missingId}/details",
            new StringContent("{not-json", Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, hiddenPost.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingPost.StatusCode);
        Assert.Equal(
            await missingPost.Content.ReadAsByteArrayAsync(cancellationToken),
            await hiddenPost.Content.ReadAsByteArrayAsync(cancellationToken));

        var hiddenPatch = await outsiderClient.PatchAsync(
            $"/api/v1/calendar/{hiddenId}/details",
            new StringContent("{not-json", Encoding.UTF8, "application/json"),
            cancellationToken);
        var missingPatch = await outsiderClient.PatchAsync(
            $"/api/v1/calendar/{missingId}/details",
            new StringContent("{not-json", Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, hiddenPatch.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingPatch.StatusCode);
        Assert.Equal(
            await missingPatch.Content.ReadAsByteArrayAsync(cancellationToken),
            await hiddenPatch.Content.ReadAsByteArrayAsync(cancellationToken));

        Assert.Equal(0, await CountAuditsAsync(outsider.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsManageDenied));
    }

    [Fact]
    public async Task Visible_EventDate_returns_409_and_successor_head_can_manage()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var eventsHead = await SeedEmployeeAsync(
            $"Events Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.EventsId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.EventsId);
        var marketingHead = await SeedEmployeeAsync(
            $"Marketing Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);

        using var eventsClient = factory.WithVerifiedIdentity(Provider, Tenant, eventsHead.SubjectId).CreateClient();
        var eventCreate = await eventsClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.EventDate,
                title = $"Event {suffix}",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-02",
                endDate = "2026-10-02",
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, eventCreate.StatusCode);
        using var eventDoc = JsonDocument.Parse(await eventCreate.Content.ReadAsStringAsync(cancellationToken));
        var eventId = eventDoc.RootElement.GetProperty("id").GetGuid();
        var eventDetails = await eventsClient.GetAsync($"/api/v1/calendar/{eventId}/details", cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, eventDetails.StatusCode);
        using var conflictDoc = JsonDocument.Parse(await eventDetails.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            MeetingDetailsAggregateValidation.ParentIneligibleDetail,
            conflictDoc.RootElement.GetProperty("detail").GetString());

        using var headClient = factory.WithVerifiedIdentity(Provider, Tenant, marketingHead.SubjectId).CreateClient();
        var deptCreate = await headClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.DepartmentMeeting,
                title = $"Dept {suffix}",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
                departmentId = FoundationReferenceData.Departments.MarketingId,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, deptCreate.StatusCode);
        using var deptDoc = JsonDocument.Parse(await deptCreate.Content.ReadAsStringAsync(cancellationToken));
        var deptId = deptDoc.RootElement.GetProperty("id").GetGuid();

        var post = await headClient.PostAsJsonAsync(
            $"/api/v1/calendar/{deptId}/details",
            new { summary = "Head authored" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
    }

    [Fact]
    public async Task Patch_malformed_before_missing_details_returns_400_valid_missing_returns_404()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync($"MD Patch CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        var createCalendar = await client.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.OnSiteMeeting,
                title = $"OnSite {suffix}",
                isAllDay = false,
                locationType = CalendarLocationTypes.Unspecified,
                startsAt = "2026-10-03T09:00:00Z",
                endsAt = "2026-10-03T10:00:00Z",
                timeZoneId = "Etc/UTC",
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createCalendar.StatusCode);
        using var calendarDoc = JsonDocument.Parse(await createCalendar.Content.ReadAsStringAsync(cancellationToken));
        var entryId = calendarDoc.RootElement.GetProperty("id").GetGuid();

        var malformed = await client.PatchAsync(
            $"/api/v1/calendar/{entryId}/details",
            new StringContent("""{"rowVersion":"not-a-guid","summary":"x"}""", Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);

        var missing = await client.PatchAsync(
            $"/api/v1/calendar/{entryId}/details",
            new StringContent(
                """{"rowVersion":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","summary":"x"}""",
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Manage_denial_writes_audit_before_body_parse()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync($"MD Deny CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        var employee = await SeedEmployeeAsync(
            $"MD Deny Emp {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.EmployeeId);

        using var ceoClient = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        var createCalendar = await ceoClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.OnSiteMeeting,
                title = $"Deny OnSite {suffix}",
                isAllDay = false,
                locationType = CalendarLocationTypes.Unspecified,
                startsAt = "2026-10-03T09:00:00Z",
                endsAt = "2026-10-03T10:00:00Z",
                timeZoneId = "Etc/UTC",
            },
            cancellationToken);
        using var calendarDoc = JsonDocument.Parse(await createCalendar.Content.ReadAsStringAsync(cancellationToken));
        var entryId = calendarDoc.RootElement.GetProperty("id").GetGuid();

        using var employeeClient = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        var denied = await employeeClient.PostAsync(
            $"/api/v1/calendar/{entryId}/details",
            new StringContent("{not-json", Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(
            1,
            await CountAuditsAsync(employee.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsManageDenied));
    }

    [Fact]
    public async Task Former_head_fails_after_successor_takes_over()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var formerHead = await SeedEmployeeAsync(
            $"Former Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);

        using var formerClient = factory.WithVerifiedIdentity(Provider, Tenant, formerHead.SubjectId).CreateClient();
        var createCalendar = await formerClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.DepartmentMeeting,
                title = $"Former Head Dept {suffix}",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
                departmentId = FoundationReferenceData.Departments.MarketingId,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createCalendar.StatusCode);
        using var calendarDoc = JsonDocument.Parse(await createCalendar.Content.ReadAsStringAsync(cancellationToken));
        var entryId = calendarDoc.RootElement.GetProperty("id").GetGuid();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var assignment = await database.EmployeeRoleAssignments.SingleAsync(
                item =>
                    item.EmployeeId == formerHead.EmployeeId &&
                    item.RoleId == FoundationReferenceData.Roles.HeadOfDepartmentId &&
                    item.EndedAt == null,
                cancellationToken);
            assignment.EndedAt = DateTimeOffset.UtcNow;
            await database.SaveChangesAsync(cancellationToken);
        }

        _ = await SeedEmployeeAsync(
            $"Successor Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);

        var denied = await formerClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details",
            new { summary = "Should fail" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(
            1,
            await CountAuditsAsync(formerHead.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsManageDenied));
    }

    [Fact]
    public async Task Client_creator_after_committee_loss_and_non_committee_participant_are_hidden()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var creator = await SeedEmployeeAsync(
            $"MD Client Creator {suffix}",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);
        var participant = await SeedEmployeeAsync(
            $"MD Client Participant {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.EmployeeId);

        using var creatorClient = factory.WithVerifiedIdentity(Provider, Tenant, creator.SubjectId).CreateClient();
        var createCalendar = await creatorClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.ClientMeeting,
                title = $"Client Hidden {suffix}",
                clientNameSnapshot = "Acme",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-05",
                endDate = "2026-10-05",
                internalParticipants = new[]
                {
                    new { employeeId = participant.EmployeeId, participantRole = "Attendee" },
                },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createCalendar.StatusCode);
        using var calendarDoc = JsonDocument.Parse(await createCalendar.Content.ReadAsStringAsync(cancellationToken));
        var entryId = calendarDoc.RootElement.GetProperty("id").GetGuid();

        var createDetails = await creatorClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details",
            new { summary = "Client notes" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createDetails.StatusCode);

        using var participantClient = factory.WithVerifiedIdentity(Provider, Tenant, participant.SubjectId).CreateClient();
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await participantClient.GetAsync($"/api/v1/calendar/{entryId}/details", cancellationToken)).StatusCode);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var membership = await database.OrganizationalGroupMemberships.SingleAsync(
                item =>
                    item.EmployeeId == creator.EmployeeId &&
                    item.OrganizationalGroupId == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId &&
                    item.EndedAt == null,
                cancellationToken);
            membership.EndedAt = DateTimeOffset.UtcNow;
            await database.SaveChangesAsync(cancellationToken);
        }

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await creatorClient.GetAsync($"/api/v1/calendar/{entryId}/details", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await creatorClient.PostAsJsonAsync(
                $"/api/v1/calendar/{entryId}/details",
                new { summary = "Nope" },
                cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Duplicate_empty_project_cancelled_soft_replace_noop_stale_owner_and_parent_matrix()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync($"MD Matrix CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        var inactiveOwner = await SeedEmployeeAsync(
            $"MD Inactive Owner {suffix}",
            Guid.NewGuid().ToString("N"),
            status: EmploymentStatus.Deactivated,
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var assignedOwner = await SeedEmployeeAsync(
            $"MD Assigned Owner {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.ItSolutionsId,
            roleId: FoundationReferenceData.Roles.EmployeeId);
        var committee = await SeedEmployeeAsync(
            $"MD Assign Committee {suffix}",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);

        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        using var committeeClient = factory.WithVerifiedIdentity(Provider, Tenant, committee.SubjectId).CreateClient();

        var clientMeetingCreate = await committeeClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.ClientMeeting,
                title = $"MD Assign Client {suffix}",
                clientNameSnapshot = "Acme",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-06",
                endDate = "2026-10-06",
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, clientMeetingCreate.StatusCode);
        using var clientMeetingDoc = JsonDocument.Parse(await clientMeetingCreate.Content.ReadAsStringAsync(cancellationToken));
        var clientMeetingId = clientMeetingDoc.RootElement.GetProperty("id").GetGuid();
        var assignDetails = await committeeClient.PostAsJsonAsync(
            $"/api/v1/calendar/{clientMeetingId}/details",
            new
            {
                actionItems = new[]
                {
                    new { description = "Assigned but not visible", ownerEmployeeId = assignedOwner.EmployeeId },
                },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, assignDetails.StatusCode);
        using var ownerClient = factory.WithVerifiedIdentity(Provider, Tenant, assignedOwner.SubjectId).CreateClient();
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await ownerClient.GetAsync($"/api/v1/calendar/{clientMeetingId}/details", cancellationToken)).StatusCode);

        var projectCreate = await client.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.Project,
                title = $"MD Project {suffix}",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                projectScope = "CompanyWide",
                startDate = "2026-10-01",
                endDate = "2026-10-15",
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, projectCreate.StatusCode);
        using var projectDoc = JsonDocument.Parse(await projectCreate.Content.ReadAsStringAsync(cancellationToken));
        var projectId = projectDoc.RootElement.GetProperty("id").GetGuid();
        var projectDetails = await client.GetAsync($"/api/v1/calendar/{projectId}/details", cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, projectDetails.StatusCode);
        using var projectConflict = JsonDocument.Parse(await projectDetails.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            MeetingDetailsAggregateValidation.ParentIneligibleDetail,
            projectConflict.RootElement.GetProperty("detail").GetString());

        var allDayCreate = await client.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.DepartmentMeeting,
                title = $"MD AllDay {suffix}",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
                departmentId = FoundationReferenceData.Departments.MarketingId,
            },
            cancellationToken);
        using var allDayCalendar = JsonDocument.Parse(await allDayCreate.Content.ReadAsStringAsync(cancellationToken));
        var allDayId = allDayCalendar.RootElement.GetProperty("id").GetGuid();

        var emptyPost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{allDayId}/details",
            new { },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, emptyPost.StatusCode);
        using var emptyDoc = JsonDocument.Parse(await emptyPost.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            MeetingDetailsAggregateValidation.EmptyAggregateDetail,
            emptyDoc.RootElement.GetProperty("detail").GetString());

        var inactiveOwnerPost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{allDayId}/details",
            new
            {
                actionItems = new[]
                {
                    new { description = "Owned by inactive", ownerEmployeeId = inactiveOwner.EmployeeId },
                },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, inactiveOwnerPost.StatusCode);
        using var inactiveDoc = JsonDocument.Parse(await inactiveOwnerPost.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail,
            inactiveDoc.RootElement.GetProperty("detail").GetString());

        var emptyOwnerPost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{allDayId}/details",
            new
            {
                actionItems = new[]
                {
                    new
                    {
                        description = "Empty owner uuid",
                        ownerEmployeeId = "00000000-0000-0000-0000-000000000000",
                    },
                },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, emptyOwnerPost.StatusCode);
        using var emptyOwnerDoc = JsonDocument.Parse(await emptyOwnerPost.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail,
            emptyOwnerDoc.RootElement.GetProperty("detail").GetString());

        var created = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{allDayId}/details",
            new
            {
                summary = "Stable summary",
                discussionPoints = new[]
                {
                    new { content = "Point A" },
                    new { content = "Point B" },
                },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdDoc = JsonDocument.Parse(await created.Content.ReadAsStringAsync(cancellationToken));
        AssertParentAllowlist(createdDoc.RootElement.GetProperty("parent"), timed: false);
        var rowVersion = createdDoc.RootElement.GetProperty("rowVersion").GetGuid();
        Assert.Equal(2, createdDoc.RootElement.GetProperty("discussionPoints").GetArrayLength());

        var duplicate = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{allDayId}/details",
            new { summary = "Second" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        using var duplicateDoc = JsonDocument.Parse(await duplicate.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains("already exist", duplicateDoc.RootElement.GetProperty("detail").GetString(), StringComparison.OrdinalIgnoreCase);

        var softReplace = await client.PatchAsync(
            $"/api/v1/calendar/{allDayId}/details",
            new StringContent(
                JsonSerializer.Serialize(new
                {
                    rowVersion,
                    discussionPoints = new[] { new { content = "Only remaining" } },
                }),
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, softReplace.StatusCode);
        using var softDoc = JsonDocument.Parse(await softReplace.Content.ReadAsStringAsync(cancellationToken));
        rowVersion = softDoc.RootElement.GetProperty("rowVersion").GetGuid();
        var points = softDoc.RootElement.GetProperty("discussionPoints").EnumerateArray().ToArray();
        Assert.Single(points);
        Assert.Equal("Only remaining", points[0].GetProperty("content").GetString());
        Assert.DoesNotContain(
            softDoc.RootElement.GetProperty("discussionPoints").EnumerateArray(),
            item => item.GetProperty("content").GetString() is "Point A" or "Point B");

        var updatedBeforeNoOp = await CountAuditsAsync(ceo.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsUpdated);
        var noOp = await client.PatchAsync(
            $"/api/v1/calendar/{allDayId}/details",
            new StringContent(
                JsonSerializer.Serialize(new
                {
                    rowVersion,
                    summary = "Stable summary",
                }),
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, noOp.StatusCode);
        using var noOpDoc = JsonDocument.Parse(await noOp.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(rowVersion, noOpDoc.RootElement.GetProperty("rowVersion").GetGuid());
        Assert.Equal(
            updatedBeforeNoOp,
            await CountAuditsAsync(ceo.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsUpdated));

        var stale = await client.PatchAsync(
            $"/api/v1/calendar/{allDayId}/details",
            new StringContent(
                JsonSerializer.Serialize(new
                {
                    rowVersion = Guid.NewGuid(),
                    summary = "Stable summary",
                }),
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        var timedCreate = await client.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.OnSiteMeeting,
                title = $"MD Timed {suffix}",
                isAllDay = false,
                locationType = CalendarLocationTypes.Unspecified,
                startsAt = "2026-10-03T09:00:00Z",
                endsAt = "2026-10-03T10:00:00Z",
                timeZoneId = "Etc/UTC",
            },
            cancellationToken);
        using var timedCalendar = JsonDocument.Parse(await timedCreate.Content.ReadAsStringAsync(cancellationToken));
        var timedId = timedCalendar.RootElement.GetProperty("id").GetGuid();
        var timedDetails = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{timedId}/details",
            new { summary = "Timed parent" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, timedDetails.StatusCode);
        using var timedDoc = JsonDocument.Parse(await timedDetails.Content.ReadAsStringAsync(cancellationToken));
        AssertParentAllowlist(timedDoc.RootElement.GetProperty("parent"), timed: true);
        var timedVersion = timedDoc.RootElement.GetProperty("rowVersion").GetGuid();
        var timedCalendarVersion = timedCalendar.RootElement.GetProperty("rowVersion").GetGuid();

        var cancel = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{timedId}/cancel",
            new { rowVersion = timedCalendarVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        using var cancelledDoc = JsonDocument.Parse(await cancel.Content.ReadAsStringAsync(cancellationToken));
        var cancelledVersion = cancelledDoc.RootElement.GetProperty("rowVersion").GetGuid();

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/calendar/{timedId}/details", cancellationToken)).StatusCode);
        var cancelledPatch = await client.PatchAsync(
            $"/api/v1/calendar/{timedId}/details",
            new StringContent(
                JsonSerializer.Serialize(new { rowVersion = timedVersion, additionalNotes = "Nope" }),
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, cancelledPatch.StatusCode);

        var archive = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{timedId}/archive",
            new { rowVersion = cancelledVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/calendar/{timedId}/details", cancellationToken)).StatusCode);
        var archivedPatch = await client.PatchAsync(
            $"/api/v1/calendar/{timedId}/details",
            new StringContent(
                JsonSerializer.Serialize(new { rowVersion = timedVersion, additionalNotes = "Still nope" }),
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, archivedPatch.StatusCode);
    }

    private static void AssertParentAllowlist(JsonElement parent, bool timed)
    {
        var names = parent.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal).ToArray();
        string[] expected =
        [
            "endDate",
            "endsAt",
            "entryType",
            "isAllDay",
            "startDate",
            "startsAt",
            "status",
            "timeZoneId",
            "title",
        ];
        Assert.Equal(expected.Order(StringComparer.Ordinal), names);
        Assert.False(parent.TryGetProperty("departmentId", out _));
        Assert.False(parent.TryGetProperty("createdByEmployeeId", out _));
        if (timed)
        {
            Assert.Equal(JsonValueKind.Null, parent.GetProperty("startDate").ValueKind);
            Assert.Equal(JsonValueKind.Null, parent.GetProperty("endDate").ValueKind);
            Assert.NotEqual(JsonValueKind.Null, parent.GetProperty("startsAt").ValueKind);
        }
        else
        {
            Assert.Equal(JsonValueKind.Null, parent.GetProperty("startsAt").ValueKind);
            Assert.Equal(JsonValueKind.Null, parent.GetProperty("endsAt").ValueKind);
            Assert.Equal(JsonValueKind.Null, parent.GetProperty("timeZoneId").ValueKind);
            Assert.NotEqual(JsonValueKind.Null, parent.GetProperty("startDate").ValueKind);
        }
    }

    private async Task<int> CountAuditsAsync(Guid actorEmployeeId, string actionCode)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.SharedAuditEvents.CountAsync(
            item => item.ActorEmployeeId == actorEmployeeId && item.ActionCode == actionCode,
            TestContext.Current.CancellationToken);
    }

    private async Task<SeededEmployee> SeedEmployeeAsync(
        string displayName,
        string subjectId,
        EmploymentStatus status = EmploymentStatus.Active,
        Guid? departmentId = null,
        Guid? roleId = null,
        Guid? roleScopeDepartmentId = null,
        bool committeeMember = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();

        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = DateTimeOffset.UtcNow,
            ActivatedAt = status == EmploymentStatus.Active ? DateTimeOffset.UtcNow : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? DateTimeOffset.UtcNow : null,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        database.Employees.Add(employee);
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = Provider,
            TenantId = Tenant,
            SubjectId = subjectId,
            LinkedAt = DateTimeOffset.UtcNow,
        });

        if (departmentId is not null)
        {
            database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                DepartmentId = departmentId.Value,
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

        if (roleId is not null)
        {
            var now = DateTimeOffset.UtcNow;
            if (roleId == FoundationReferenceData.Roles.CeoId)
            {
                var activeCeoAssignments = await database.EmployeeRoleAssignments
                    .Where(assignment =>
                        assignment.RoleId == FoundationReferenceData.Roles.CeoId &&
                        assignment.EndedAt == null)
                    .ToListAsync(TestContext.Current.CancellationToken);
                foreach (var assignment in activeCeoAssignments)
                {
                    assignment.EndedAt = now;
                }
            }

            if (roleId == FoundationReferenceData.Roles.HeadOfDepartmentId &&
                roleScopeDepartmentId is Guid headDepartmentId)
            {
                var activeHeadAssignments = await database.EmployeeRoleAssignments
                    .Where(assignment =>
                        assignment.RoleId == FoundationReferenceData.Roles.HeadOfDepartmentId &&
                        assignment.ScopeDepartmentId == headDepartmentId &&
                        assignment.EndedAt == null)
                    .ToListAsync(TestContext.Current.CancellationToken);
                foreach (var assignment in activeHeadAssignments)
                {
                    assignment.EndedAt = now;
                }
            }

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = roleId.Value,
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
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new SeededEmployee(employee.Id, subjectId);
    }

    private sealed record SeededEmployee(Guid EmployeeId, string SubjectId);
}
