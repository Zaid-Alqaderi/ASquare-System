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
    public async Task Ceo_can_add_every_detail_kind_and_each_is_attributed_to_its_author()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync($"MD CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();

        var entryId = await CreateDepartmentMeetingAsync(client, suffix, cancellationToken);

        var notePost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Kickoff summary" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, notePost.StatusCode);
        Assert.Equal($"/api/v1/calendar/{entryId}/details", notePost.Headers.Location?.ToString());
        using var noteDoc = JsonDocument.Parse(await notePost.Content.ReadAsStringAsync(cancellationToken));
        AssertParentAllowlist(noteDoc.RootElement.GetProperty("parent"), timed: false);

        var pointPost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/discussion-points",
            new { content = "Point one" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, pointPost.StatusCode);

        var decisionPost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/decisions",
            new { content = "Ship it" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, decisionPost.StatusCode);

        var actionPost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/action-items",
            new { description = "Follow up" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, actionPost.StatusCode);

        var get = await client.GetAsync($"/api/v1/calendar/{entryId}/details", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        using var details = JsonDocument.Parse(await get.Content.ReadAsStringAsync(cancellationToken));

        AssertSingleAuthoredItem(details.RootElement, "notes", "content", "Kickoff summary", ceo.EmployeeId);
        AssertSingleAuthoredItem(details.RootElement, "discussionPoints", "content", "Point one", ceo.EmployeeId);
        AssertSingleAuthoredItem(details.RootElement, "decisions", "content", "Ship it", ceo.EmployeeId);
        AssertSingleAuthoredItem(details.RootElement, "actionItems", "description", "Follow up", ceo.EmployeeId);

        Assert.Equal(
            4,
            await CountAuditsAsync(ceo.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsItemAdded));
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
        var hiddenId = await CreateClientMeetingAsync(creatorClient, suffix, cancellationToken);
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
        var hiddenId = await CreateClientMeetingAsync(creatorClient, suffix, cancellationToken);
        var missingId = Guid.NewGuid();

        using var outsiderClient = factory.WithVerifiedIdentity(Provider, Tenant, outsider.SubjectId).CreateClient();

        var hiddenPost = await outsiderClient.PostAsync(
            $"/api/v1/calendar/{hiddenId}/details/notes",
            new StringContent("{not-json", Encoding.UTF8, "application/json"),
            cancellationToken);
        var missingPost = await outsiderClient.PostAsync(
            $"/api/v1/calendar/{missingId}/details/notes",
            new StringContent("{not-json", Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, hiddenPost.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingPost.StatusCode);
        Assert.Equal(
            await missingPost.Content.ReadAsByteArrayAsync(cancellationToken),
            await hiddenPost.Content.ReadAsByteArrayAsync(cancellationToken));

        Assert.Equal(0, await CountAuditsAsync(outsider.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsManageDenied));
    }

    [Fact]
    public async Task EventDate_and_Project_remain_ineligible_for_details()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var eventsHead = await SeedEmployeeAsync(
            $"Events Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.EventsId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.EventsId);
        var ceo = await SeedEmployeeAsync($"MD Project CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);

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

        using var ceoClient = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        var projectCreate = await ceoClient.PostAsJsonAsync(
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
        var projectDetails = await ceoClient.GetAsync($"/api/v1/calendar/{projectId}/details", cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, projectDetails.StatusCode);
        using var projectConflict = JsonDocument.Parse(await projectDetails.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            MeetingDetailsAggregateValidation.ParentIneligibleDetail,
            projectConflict.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Missing_required_field_in_add_body_returns_400()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync($"MD Validation CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        var entryId = await CreateDepartmentMeetingAsync(client, suffix, cancellationToken);

        var emptyNote = await client.PostAsJsonAsync($"/api/v1/calendar/{entryId}/details/notes", new { }, cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, emptyNote.StatusCode);
        using var emptyNoteDoc = JsonDocument.Parse(await emptyNote.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains("content", emptyNoteDoc.RootElement.GetProperty("detail").GetString(), StringComparison.Ordinal);

        var emptyAction = await client.PostAsJsonAsync($"/api/v1/calendar/{entryId}/details/action-items", new { }, cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, emptyAction.StatusCode);

        var inactiveOwner = await SeedEmployeeAsync(
            $"MD Inactive Owner {suffix}",
            Guid.NewGuid().ToString("N"),
            status: EmploymentStatus.Deactivated,
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var inactiveOwnerPost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/action-items",
            new { description = "Owned by inactive", ownerEmployeeId = inactiveOwner.EmployeeId },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, inactiveOwnerPost.StatusCode);
        using var inactiveDoc = JsonDocument.Parse(await inactiveOwnerPost.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail,
            inactiveDoc.RootElement.GetProperty("detail").GetString());

        var emptyOwnerPost = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/action-items",
            new { description = "Empty owner uuid", ownerEmployeeId = "00000000-0000-0000-0000-000000000000" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, emptyOwnerPost.StatusCode);
        using var emptyOwnerDoc = JsonDocument.Parse(await emptyOwnerPost.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            MeetingDetailsAggregateValidation.OwnerMustBeActiveDetail,
            emptyOwnerDoc.RootElement.GetProperty("detail").GetString());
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
        var entryId = await CreateOnSiteMeetingAsync(ceoClient, suffix, cancellationToken);

        using var employeeClient = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        var denied = await employeeClient.PostAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new StringContent("{not-json", Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(
            1,
            await CountAuditsAsync(employee.EmployeeId, MeetingDetailsAuditCodes.MeetingDetailsManageDenied));
    }

    [Fact]
    public async Task Only_participants_or_ceo_administration_can_manage_details_not_mere_department_heads()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var creatorHead = await SeedEmployeeAsync(
            $"Creator Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);
        var otherHead = await SeedEmployeeAsync(
            $"Other Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.ItSolutionsId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.ItSolutionsId);

        using var creatorClient = factory.WithVerifiedIdentity(Provider, Tenant, creatorHead.SubjectId).CreateClient();
        var entryId = await CreateDepartmentMeetingAsync(creatorClient, suffix, cancellationToken);

        // The creator is auto-added as the Organizer participant, so they can manage details even though
        // being a department head alone no longer grants that authority.
        var byCreator = await creatorClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Creator's note" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, byCreator.StatusCode);

        // A head of a different department, who is not a participant and not CEO/Administration, is denied -
        // department-head status by itself no longer grants management authority over someone else's meeting.
        using var otherHeadClient = factory.WithVerifiedIdentity(Provider, Tenant, otherHead.SubjectId).CreateClient();
        var byOutsiderHead = await otherHeadClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Should be denied" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, byOutsiderHead.StatusCode);
    }

    [Fact]
    public async Task Adding_a_participant_grants_management_removing_them_revokes_it()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        // Only CEO/Administration can manage a meeting itself (edit, cancel, change participants) once it
        // exists, even though a department head can still create one; CEO is used here so the PUT
        // /participants calls below succeed, keeping the test focused on meeting-details authorization.
        var creator = await SeedEmployeeAsync($"MD Owner {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        var colleague = await SeedEmployeeAsync(
            $"MD Colleague {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.EmployeeId);

        using var creatorClient = factory.WithVerifiedIdentity(Provider, Tenant, creator.SubjectId).CreateClient();
        var createResponse = await creatorClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.DepartmentMeeting,
                title = $"MD Participant Swap {suffix}",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
                departmentId = FoundationReferenceData.Departments.MarketingId,
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var createDoc = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync(cancellationToken));
        var entryId = createDoc.RootElement.GetProperty("id").GetGuid();
        var rowVersion = createDoc.RootElement.GetProperty("rowVersion").GetGuid();

        using var colleagueClient = factory.WithVerifiedIdentity(Provider, Tenant, colleague.SubjectId).CreateClient();
        var beforeAdd = await colleagueClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Should be denied" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, beforeAdd.StatusCode);

        var addParticipant = await creatorClient.PutAsJsonAsync(
            $"/api/v1/calendar/{entryId}/participants",
            new
            {
                rowVersion,
                internalParticipants = new[]
                {
                    new { employeeId = creator.EmployeeId, participantRole = "Organizer" },
                    new { employeeId = colleague.EmployeeId, participantRole = "Attendee" },
                },
                externalParticipants = Array.Empty<object>(),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, addParticipant.StatusCode);
        using var addDoc = JsonDocument.Parse(await addParticipant.Content.ReadAsStringAsync(cancellationToken));
        rowVersion = addDoc.RootElement.GetProperty("rowVersion").GetGuid();

        var afterAdd = await colleagueClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Colleague's note" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, afterAdd.StatusCode);

        var removeParticipant = await creatorClient.PutAsJsonAsync(
            $"/api/v1/calendar/{entryId}/participants",
            new
            {
                rowVersion,
                internalParticipants = new[]
                {
                    new { employeeId = creator.EmployeeId, participantRole = "Organizer" },
                },
                externalParticipants = Array.Empty<object>(),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, removeParticipant.StatusCode);

        var afterRemove = await colleagueClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Should be denied again" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, afterRemove.StatusCode);
    }

    [Fact]
    public async Task Two_participants_append_discussion_points_and_both_contributions_survive()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var organizer = await SeedEmployeeAsync($"MD Organizer {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        var attendee = await SeedEmployeeAsync(
            $"MD Attendee {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.EmployeeId);

        using var organizerClient = factory.WithVerifiedIdentity(Provider, Tenant, organizer.SubjectId).CreateClient();
        var createResponse = await organizerClient.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.DepartmentMeeting,
                title = $"MD Multi-author {suffix}",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
                departmentId = FoundationReferenceData.Departments.MarketingId,
                internalParticipants = new[]
                {
                    new { employeeId = attendee.EmployeeId, participantRole = "Attendee" },
                },
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var createDoc = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync(cancellationToken));
        var entryId = createDoc.RootElement.GetProperty("id").GetGuid();

        var organizerAdd = await organizerClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/discussion-points",
            new { content = "Organizer's point" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, organizerAdd.StatusCode);

        using var attendeeClient = factory.WithVerifiedIdentity(Provider, Tenant, attendee.SubjectId).CreateClient();
        var attendeeAdd = await attendeeClient.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/discussion-points",
            new { content = "Attendee's point" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, attendeeAdd.StatusCode);
        using var attendeeDoc = JsonDocument.Parse(await attendeeAdd.Content.ReadAsStringAsync(cancellationToken));

        var points = attendeeDoc.RootElement.GetProperty("discussionPoints").EnumerateArray().ToArray();
        Assert.Equal(2, points.Length);
        Assert.Equal("Organizer's point", points[0].GetProperty("content").GetString());
        Assert.Equal(organizer.EmployeeId, points[0].GetProperty("authorEmployeeId").GetGuid());
        Assert.Equal("Attendee's point", points[1].GetProperty("content").GetString());
        Assert.Equal(attendee.EmployeeId, points[1].GetProperty("authorEmployeeId").GetGuid());
    }

    [Fact]
    public async Task Cancelled_and_archived_meetings_reject_new_appends_but_remain_viewable()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync($"MD Lifecycle CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();

        var createResponse = await client.PostAsJsonAsync(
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
        using var calendar = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync(cancellationToken));
        var entryId = calendar.RootElement.GetProperty("id").GetGuid();
        var calendarVersion = calendar.RootElement.GetProperty("rowVersion").GetGuid();

        var firstNote = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Timed parent note" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, firstNote.StatusCode);
        using var firstNoteDoc = JsonDocument.Parse(await firstNote.Content.ReadAsStringAsync(cancellationToken));
        AssertParentAllowlist(firstNoteDoc.RootElement.GetProperty("parent"), timed: true);

        var cancel = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/cancel",
            new { rowVersion = calendarVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        using var cancelledDoc = JsonDocument.Parse(await cancel.Content.ReadAsStringAsync(cancellationToken));
        var cancelledVersion = cancelledDoc.RootElement.GetProperty("rowVersion").GetGuid();

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/calendar/{entryId}/details", cancellationToken)).StatusCode);
        var cancelledAdd = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Nope" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, cancelledAdd.StatusCode);

        var archive = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/archive",
            new { rowVersion = cancelledVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/calendar/{entryId}/details", cancellationToken)).StatusCode);
        var archivedAdd = await client.PostAsJsonAsync(
            $"/api/v1/calendar/{entryId}/details/notes",
            new { content = "Still nope" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, archivedAdd.StatusCode);

        // Exactly the one note from before cancellation survives; nothing from the rejected attempts was persisted.
        var get = await client.GetAsync($"/api/v1/calendar/{entryId}/details", cancellationToken);
        using var details = JsonDocument.Parse(await get.Content.ReadAsStringAsync(cancellationToken));
        var notes = details.RootElement.GetProperty("notes").EnumerateArray().ToArray();
        Assert.Equal(["Timed parent note"], notes.Select(note => note.GetProperty("content").GetString()));
    }

    private static async Task<Guid> CreateDepartmentMeetingAsync(
        HttpClient client,
        string suffix,
        CancellationToken cancellationToken)
    {
        var response = await client.PostAsJsonAsync(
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
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateClientMeetingAsync(
        HttpClient client,
        string suffix,
        CancellationToken cancellationToken)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.ClientMeeting,
                title = $"MD Client {suffix}",
                clientNameSnapshot = "Acme",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-05",
                endDate = "2026-10-05",
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateOnSiteMeetingAsync(
        HttpClient client,
        string suffix,
        CancellationToken cancellationToken)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/calendar",
            new
            {
                entryType = CalendarEntryTypes.OnSiteMeeting,
                title = $"MD OnSite {suffix}",
                isAllDay = false,
                locationType = CalendarLocationTypes.Unspecified,
                startsAt = "2026-10-03T09:00:00Z",
                endsAt = "2026-10-03T10:00:00Z",
                timeZoneId = "Etc/UTC",
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    private static void AssertSingleAuthoredItem(
        JsonElement details,
        string collectionName,
        string contentField,
        string expectedContent,
        Guid expectedAuthor)
    {
        var item = Assert.Single(details.GetProperty(collectionName).EnumerateArray());
        Assert.Equal(expectedContent, item.GetProperty(contentField).GetString());
        Assert.Equal(expectedAuthor, item.GetProperty("authorEmployeeId").GetGuid());
        Assert.True(item.TryGetProperty("createdAt", out _));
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
            Username = $"test-{Guid.NewGuid():N}",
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
