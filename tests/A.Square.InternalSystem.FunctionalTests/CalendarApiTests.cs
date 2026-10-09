using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Calendar.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class CalendarApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Production_style_anonymous_and_forged_headers_return_401()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/calendar", cancellationToken)).StatusCode);

        using var forged = factory.CreateClient();
        forged.DefaultRequestHeaders.Add("X-Employee-Id", Guid.NewGuid().ToString());
        forged.DefaultRequestHeaders.Add("CF-Access-Authenticated-User-Email", "ceo@example.test");
        Assert.Equal(HttpStatusCode.Unauthorized, (await forged.GetAsync("/api/v1/calendar", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Inactive_caller_returns_403()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var inactive = await SeedEmployeeAsync(
            "Inactive Calendar Caller",
            Guid.NewGuid().ToString("N"),
            status: EmploymentStatus.Deactivated);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, inactive.SubjectId).CreateClient();
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await client.GetAsync("/api/v1/calendar", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Timed_create_and_patch_preserve_exact_rfc3339_utc_instants()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "Instant Parsing CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();

        using var create = await client.PostAsync(
            "/api/v1/calendar",
            new StringContent(
                """
                {
                  "entryType":"OnSiteMeeting",
                  "title":"Instant Guard Create",
                  "isAllDay":false,
                  "locationType":"Unspecified",
                  "startsAt":"2026-10-15T09:00:00Z",
                  "endsAt":"2026-10-15T10:00:00Z",
                  "timeZoneId":"Asia/Riyadh"
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            new DateTimeOffset(2026, 10, 15, 9, 0, 0, TimeSpan.Zero),
            created.RootElement.GetProperty("startsAt").GetDateTimeOffset().ToUniversalTime());
        Assert.Equal(
            new DateTimeOffset(2026, 10, 15, 10, 0, 0, TimeSpan.Zero),
            created.RootElement.GetProperty("endsAt").GetDateTimeOffset().ToUniversalTime());
        Assert.Equal("Asia/Riyadh", created.RootElement.GetProperty("timeZoneId").GetString());

        var entryId = created.RootElement.GetProperty("id").GetGuid();
        var rowVersion = created.RootElement.GetProperty("rowVersion").GetGuid();

        using var patch = await client.PatchAsync(
            $"/api/v1/calendar/{entryId}",
            new StringContent(
                $$"""
                {
                  "startsAt":"2026-10-16T09:00:00+03:00",
                  "endsAt":"2026-10-16T10:00:00-05:00",
                  "rowVersion":"{{rowVersion}}"
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        using var patched = JsonDocument.Parse(await patch.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            new DateTimeOffset(2026, 10, 16, 6, 0, 0, TimeSpan.Zero),
            patched.RootElement.GetProperty("startsAt").GetDateTimeOffset().ToUniversalTime());
        Assert.Equal(
            new DateTimeOffset(2026, 10, 16, 15, 0, 0, TimeSpan.Zero),
            patched.RootElement.GetProperty("endsAt").GetDateTimeOffset().ToUniversalTime());

        using var get = await client.GetAsync($"/api/v1/calendar/{entryId}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        using var fetched = JsonDocument.Parse(await get.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            new DateTimeOffset(2026, 10, 16, 6, 0, 0, TimeSpan.Zero),
            fetched.RootElement.GetProperty("startsAt").GetDateTimeOffset().ToUniversalTime());
        Assert.Equal(
            new DateTimeOffset(2026, 10, 16, 15, 0, 0, TimeSpan.Zero),
            fetched.RootElement.GetProperty("endsAt").GetDateTimeOffset().ToUniversalTime());
    }

    [Fact]
    public async Task Authorized_actors_can_create_supported_entry_types()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];

        var head = await SeedEmployeeAsync(
            $"Marketing Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);
        var eventsHead = await SeedEmployeeAsync(
            $"Events Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.EventsId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.EventsId);
        var admin = await SeedEmployeeAsync(
            $"Admin Role {suffix}",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.AdministrationId);
        var committee = await SeedEmployeeAsync(
            $"Committee {suffix}",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);
        var ceo = await SeedEmployeeAsync(
            $"CEO {suffix}",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);

        await AssertCreatedAsync(
            head,
            AllDayMeetingBody(CalendarEntryTypes.DepartmentMeeting, $"Dept {suffix}", departmentId: FoundationReferenceData.Departments.MarketingId),
            cancellationToken);
        await AssertCreatedAsync(
            eventsHead,
            AllDayMeetingBody(CalendarEntryTypes.EventDate, $"Event {suffix}"),
            cancellationToken);
        await AssertCreatedAsync(
            head,
            ProjectBody($"Dept Project {suffix}", CalendarProjectScopes.Department, FoundationReferenceData.Departments.MarketingId),
            cancellationToken);
        await AssertCreatedAsync(
            admin,
            ProjectBody($"Company Project {suffix}", CalendarProjectScopes.CompanyWide, departmentId: null),
            cancellationToken);
        await AssertCreatedAsync(
            committee,
            ClientMeetingBody($"Client {suffix}"),
            cancellationToken);
        await AssertCreatedAsync(
            ceo,
            TimedMeetingBody(CalendarEntryTypes.OnSiteMeeting, $"OnSite {suffix}"),
            cancellationToken);
    }

    [Fact]
    public async Task CreateDenied_returns_403_with_audit_for_valid_unauthorized_json()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync(
            "Ordinary Employee",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId);
        var deniedBefore = await CountAuditsAsync(
            employee.EmployeeId,
            CalendarAuditCodes.CalendarEntryCreateDenied);

        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        using var response = await client.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(ClientMeetingBody("Hidden Attempt")),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountAuditsAsync(employee.EmployeeId, CalendarAuditCodes.CalendarEntryCreateDenied));
    }

    [Fact]
    public async Task ClientMeeting_is_hidden_from_non_committee_with_identical_404_and_no_ManageDenied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var committee = await SeedEmployeeAsync(
            "Committee Creator",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);
        var outsider = await SeedEmployeeAsync(
            "Outsider Viewer",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId);

        using var creatorClient = factory.WithVerifiedIdentity(Provider, Tenant, committee.SubjectId).CreateClient();
        using var create = await creatorClient.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(ClientMeetingBody("Secret Client")),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        var entryId = created.RootElement.GetProperty("id").GetGuid();
        var rowVersion = created.RootElement.GetProperty("rowVersion").GetGuid();

        var manageDeniedBefore = await CountAuditsAsync(
            outsider.EmployeeId,
            CalendarAuditCodes.CalendarEntryManageDenied);

        using var outsiderClient = factory.WithVerifiedIdentity(Provider, Tenant, outsider.SubjectId).CreateClient();
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await outsiderClient.GetAsync($"/api/v1/calendar/{entryId}", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await outsiderClient.PatchAsync(
                $"/api/v1/calendar/{entryId}",
                JsonContent.Create(new { title = "Nope", rowVersion }),
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await outsiderClient.PostAsync(
                $"/api/v1/calendar/{entryId}/cancel",
                JsonContent.Create(new { rowVersion }),
                cancellationToken)).StatusCode);

        using var list = await outsiderClient.GetAsync("/api/v1/calendar?filter=ClientMeetings&status=Any", cancellationToken);
        using var listDocument = JsonDocument.Parse(await list.Content.ReadAsStringAsync(cancellationToken));
        Assert.DoesNotContain(
            listDocument.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == entryId);

        Assert.Equal(
            manageDeniedBefore,
            await CountAuditsAsync(outsider.EmployeeId, CalendarAuditCodes.CalendarEntryManageDenied));
    }

    [Fact]
    public async Task List_filters_status_search_department_pagination_and_query_validation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync(
            $"List CEO {suffix}",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        var committee = await SeedEmployeeAsync(
            $"List Committee {suffix}",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);

        using var ceoClient = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        using var committeeClient = factory.WithVerifiedIdentity(Provider, Tenant, committee.SubjectId).CreateClient();

        var deptId = await CreateAndReadIdAsync(
            ceoClient,
            AllDayMeetingBody(CalendarEntryTypes.DepartmentMeeting, $"Alpha Dept {suffix}", FoundationReferenceData.Departments.MarketingId),
            cancellationToken);
        var eventId = await CreateAndReadIdAsync(
            ceoClient,
            AllDayMeetingBody(CalendarEntryTypes.EventDate, $"Beta Event {suffix}"),
            cancellationToken);
        var projectId = await CreateAndReadIdAsync(
            ceoClient,
            ProjectBody($"Gamma Project {suffix}", CalendarProjectScopes.CompanyWide, null),
            cancellationToken);
        var clientId = await CreateAndReadIdAsync(
            committeeClient,
            ClientMeetingBody($"Delta Client {suffix}"),
            cancellationToken);

        await AssertFilterContainsAsync(ceoClient, "All", deptId, cancellationToken);
        await AssertFilterContainsAsync(ceoClient, "Events", eventId, cancellationToken);
        await AssertFilterContainsAsync(ceoClient, "Projects", projectId, cancellationToken);
        await AssertFilterContainsAsync(ceoClient, "ClientMeetings", clientId, cancellationToken);

        using var search = await ceoClient.GetAsync(
            $"/api/v1/calendar?search={Uri.EscapeDataString($"Gamma Project {suffix}")}&status=Any",
            cancellationToken);
        using var searchDocument = JsonDocument.Parse(await search.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains(
            searchDocument.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == projectId);

        using var department = await ceoClient.GetAsync(
            $"/api/v1/calendar?departmentId={FoundationReferenceData.Departments.MarketingId}&status=Any&search={Uri.EscapeDataString(suffix)}",
            cancellationToken);
        using var departmentDocument = JsonDocument.Parse(await department.Content.ReadAsStringAsync(cancellationToken));
        Assert.All(
            departmentDocument.RootElement.GetProperty("items").EnumerateArray(),
            item => Assert.Equal(
                FoundationReferenceData.Departments.MarketingId,
                item.GetProperty("department").GetProperty("id").GetGuid()));

        using var page = await ceoClient.GetAsync(
            $"/api/v1/calendar?page=1&pageSize=1&status=Any&search={Uri.EscapeDataString(suffix)}",
            cancellationToken);
        using var pageDocument = JsonDocument.Parse(await page.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(1, pageDocument.RootElement.GetProperty("items").GetArrayLength());
        Assert.True(pageDocument.RootElement.GetProperty("totalCount").GetInt32() >= 1);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ceoClient.GetAsync("/api/v1/calendar?filter=All&filter=Events", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ceoClient.GetAsync("/api/v1/calendar?filter=NotAFilter", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ceoClient.GetAsync("/api/v1/calendar?status=Weird", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Patch_cancel_archive_restore_enforce_concurrency_409()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "Lifecycle CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();

        using var create = await client.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(AllDayMeetingBody(
                CalendarEntryTypes.DepartmentMeeting,
                "Lifecycle Entry",
                FoundationReferenceData.Departments.MarketingId)),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        var entryId = created.RootElement.GetProperty("id").GetGuid();
        var version = created.RootElement.GetProperty("rowVersion").GetGuid();
        var stale = Guid.NewGuid();

        using var stalePatch = await client.PatchAsync(
            $"/api/v1/calendar/{entryId}",
            JsonContent.Create(new { title = "Stale", rowVersion = stale }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stalePatch.StatusCode);

        using var patch = await client.PatchAsync(
            $"/api/v1/calendar/{entryId}",
            JsonContent.Create(new { title = "Updated Lifecycle", rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        using var patched = JsonDocument.Parse(await patch.Content.ReadAsStringAsync(cancellationToken));
        version = patched.RootElement.GetProperty("rowVersion").GetGuid();

        using var staleCancel = await client.PostAsync(
            $"/api/v1/calendar/{entryId}/cancel",
            JsonContent.Create(new { rowVersion = stale }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleCancel.StatusCode);

        using var cancel = await client.PostAsync(
            $"/api/v1/calendar/{entryId}/cancel",
            JsonContent.Create(new { rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        using var cancelled = JsonDocument.Parse(await cancel.Content.ReadAsStringAsync(cancellationToken));
        version = cancelled.RootElement.GetProperty("rowVersion").GetGuid();
        Assert.Equal(CalendarEntryStatuses.Cancelled, cancelled.RootElement.GetProperty("status").GetString());

        using var archive = await client.PostAsync(
            $"/api/v1/calendar/{entryId}/archive",
            JsonContent.Create(new { rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        using var archived = JsonDocument.Parse(await archive.Content.ReadAsStringAsync(cancellationToken));
        version = archived.RootElement.GetProperty("rowVersion").GetGuid();

        using var restore = await client.PostAsync(
            $"/api/v1/calendar/{entryId}/restore",
            JsonContent.Create(new { rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);
        using var restored = JsonDocument.Parse(await restore.Content.ReadAsStringAsync(cancellationToken));
        // D-009 D: cancel then archive then restore retains cancellation → Cancelled.
        Assert.Equal(CalendarEntryStatuses.Cancelled, restored.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Put_participants_enforces_organizer_rules()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "Participants CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        var attendee = await SeedEmployeeAsync(
            "Participant Attendee",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId);

        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        using var create = await client.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(TimedMeetingBody(CalendarEntryTypes.OnSiteMeeting, "Participants Entry")),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        var entryId = created.RootElement.GetProperty("id").GetGuid();
        var version = created.RootElement.GetProperty("rowVersion").GetGuid();

        using var missingOrganizer = await client.PutAsync(
            $"/api/v1/calendar/{entryId}/participants",
            JsonContent.Create(new
            {
                rowVersion = version,
                internalParticipants = new[]
                {
                    new { employeeId = attendee.EmployeeId, participantRole = CalendarParticipantRoles.Attendee },
                },
                externalParticipants = Array.Empty<object>(),
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, missingOrganizer.StatusCode);

        using var withOrganizer = await client.PutAsync(
            $"/api/v1/calendar/{entryId}/participants",
            JsonContent.Create(new
            {
                rowVersion = version,
                internalParticipants = new[]
                {
                    new { employeeId = ceo.EmployeeId, participantRole = CalendarParticipantRoles.Organizer },
                    new { employeeId = attendee.EmployeeId, participantRole = CalendarParticipantRoles.Attendee },
                },
                externalParticipants = Array.Empty<object>(),
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, withOrganizer.StatusCode);
        using var body = JsonDocument.Parse(await withOrganizer.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains(
            body.RootElement.GetProperty("internalParticipants").EnumerateArray(),
            item => item.GetProperty("participantRole").GetString() == CalendarParticipantRoles.Organizer);
    }

    [Fact]
    public async Task Meeting_Details_routes_are_not_registered()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "No Details CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync("/api/v1/meeting-details", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsync(
                "/api/v1/meeting-details",
                new StringContent("{}", Encoding.UTF8, "application/json"),
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/calendar/{Guid.NewGuid()}/meeting-details", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Missing_type_required_create_fields_return_400_for_every_actor_without_CreateDenied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var ceo = await SeedEmployeeAsync($"Req CEO {suffix}", Guid.NewGuid().ToString("N"), roleId: FoundationReferenceData.Roles.CeoId);
        var head = await SeedEmployeeAsync(
            $"Req Head {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.MarketingId);
        var admin = await SeedEmployeeAsync(
            $"Req Admin {suffix}",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.AdministrationId);
        var employee = await SeedEmployeeAsync(
            $"Req Employee {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId);

        var incompleteBodies = new object[]
        {
            new
            {
                entryType = CalendarEntryTypes.DepartmentMeeting,
                title = "Missing Dept",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
            },
            new
            {
                entryType = CalendarEntryTypes.Project,
                title = "Missing Scope",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
            },
            new
            {
                entryType = CalendarEntryTypes.ClientMeeting,
                title = "Missing Client",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-05",
                endDate = "2026-10-05",
            },
        };

        foreach (var actor in new[] { ceo, head, admin, employee })
        {
            var deniedBefore = await CountAuditsAsync(actor.EmployeeId, CalendarAuditCodes.CalendarEntryCreateDenied);
            using var client = factory.WithVerifiedIdentity(Provider, Tenant, actor.SubjectId).CreateClient();
            foreach (var body in incompleteBodies)
            {
                using var response = await client.PostAsync(
                    "/api/v1/calendar",
                    JsonContent.Create(body),
                    cancellationToken);
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            }

            Assert.Equal(
                deniedBefore,
                await CountAuditsAsync(actor.EmployeeId, CalendarAuditCodes.CalendarEntryCreateDenied));
        }
    }

    [Fact]
    public async Task Creator_losing_committee_membership_keeps_participant_visibility_but_loses_management()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var creator = await SeedEmployeeAsync(
            "Former Committee Creator",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);
        using var creatorClient = factory.WithVerifiedIdentity(Provider, Tenant, creator.SubjectId).CreateClient();
        using var create = await creatorClient.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(ClientMeetingBody("Committee Then Hidden")),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        var entryId = created.RootElement.GetProperty("id").GetGuid();
        var rowVersion = created.RootElement.GetProperty("rowVersion").GetGuid();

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

        var manageDeniedBefore = await CountAuditsAsync(
            creator.EmployeeId,
            CalendarAuditCodes.CalendarEntryManageDenied);

        using var visibleGet = await creatorClient.GetAsync($"/api/v1/calendar/{entryId}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, visibleGet.StatusCode);

        using var list = await creatorClient.GetAsync("/api/v1/calendar?filter=ClientMeetings&status=Any", cancellationToken);
        using var listDocument = JsonDocument.Parse(await list.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains(
            listDocument.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == entryId);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await creatorClient.PatchAsync(
                $"/api/v1/calendar/{entryId}",
                JsonContent.Create(new { title = "Nope", rowVersion }),
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await creatorClient.PostAsync(
                $"/api/v1/calendar/{entryId}/cancel",
                JsonContent.Create(new { rowVersion }),
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await creatorClient.PostAsync(
                $"/api/v1/calendar/{entryId}/archive",
                JsonContent.Create(new { rowVersion }),
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await creatorClient.PutAsync(
                $"/api/v1/calendar/{entryId}/participants",
                JsonContent.Create(new
                {
                    rowVersion,
                    internalParticipants = Array.Empty<object>(),
                    externalParticipants = Array.Empty<object>(),
                }),
                cancellationToken)).StatusCode);

        Assert.Equal(
            manageDeniedBefore + 4,
            await CountAuditsAsync(creator.EmployeeId, CalendarAuditCodes.CalendarEntryManageDenied));
    }

    [Fact]
    public async Task Active_internal_participant_sees_ClientMeeting_but_cannot_manage_it()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var committee = await SeedEmployeeAsync(
            "Committee Host",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);
        var attendee = await SeedEmployeeAsync(
            "Non Committee Attendee",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId);

        using var creatorClient = factory.WithVerifiedIdentity(Provider, Tenant, committee.SubjectId).CreateClient();
        using var create = await creatorClient.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(new
            {
                entryType = CalendarEntryTypes.ClientMeeting,
                title = "Private Client",
                clientNameSnapshot = "Acme Corp",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-05",
                endDate = "2026-10-05",
                internalParticipants = new[]
                {
                    new { employeeId = attendee.EmployeeId, participantRole = CalendarParticipantRoles.Attendee },
                },
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        var entryId = created.RootElement.GetProperty("id").GetGuid();

        using var attendeeClient = factory.WithVerifiedIdentity(Provider, Tenant, attendee.SubjectId).CreateClient();
        Assert.Equal(
            HttpStatusCode.OK,
            (await attendeeClient.GetAsync($"/api/v1/calendar/{entryId}", cancellationToken)).StatusCode);
        using var list = await attendeeClient.GetAsync("/api/v1/calendar?filter=ClientMeetings&status=Any", cancellationToken);
        using var listDocument = JsonDocument.Parse(await list.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains(
            listDocument.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == entryId);
        var rowVersion = created.RootElement.GetProperty("rowVersion").GetGuid();
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await attendeeClient.PostAsync(
                $"/api/v1/calendar/{entryId}/cancel",
                JsonContent.Create(new { rowVersion }),
                cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Existing_entry_authorization_precedes_malformed_body_validation()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "Order CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        var committee = await SeedEmployeeAsync(
            "Order Committee",
            Guid.NewGuid().ToString("N"),
            committeeMember: true);
        var employee = await SeedEmployeeAsync(
            "Order Employee",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId);

        using var committeeClient = factory.WithVerifiedIdentity(Provider, Tenant, committee.SubjectId).CreateClient();
        using var hiddenCreate = await committeeClient.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(ClientMeetingBody("Hidden For Order")),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, hiddenCreate.StatusCode);
        using var hiddenCreated = JsonDocument.Parse(await hiddenCreate.Content.ReadAsStringAsync(cancellationToken));
        var hiddenId = hiddenCreated.RootElement.GetProperty("id").GetGuid();

        using var ceoClient = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        using var visibleCreate = await ceoClient.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(TimedMeetingBody(CalendarEntryTypes.OnSiteMeeting, "Visible Unmanageable")),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, visibleCreate.StatusCode);
        using var visibleCreated = JsonDocument.Parse(await visibleCreate.Content.ReadAsStringAsync(cancellationToken));
        var visibleId = visibleCreated.RootElement.GetProperty("id").GetGuid();
        var visibleVersion = visibleCreated.RootElement.GetProperty("rowVersion").GetGuid();

        var missingId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        using var employeeClient = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

        var lifecycleAndPut = new (HttpMethod Method, string Suffix)[]
        {
            (HttpMethod.Post, "cancel"),
            (HttpMethod.Post, "archive"),
            (HttpMethod.Post, "restore"),
            (HttpMethod.Put, "participants"),
        };

        foreach (var (method, suffix) in lifecycleAndPut)
        {
            using var hiddenMalformed = await SendCalendarBodyAsync(
                employeeClient,
                method,
                $"/api/v1/calendar/{hiddenId}/{suffix}",
                "{",
                cancellationToken);
            using var missingMalformed = await SendCalendarBodyAsync(
                employeeClient,
                method,
                $"/api/v1/calendar/{missingId}/{suffix}",
                "{",
                cancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, hiddenMalformed.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missingMalformed.StatusCode);
            Assert.Equal(
                await hiddenMalformed.Content.ReadAsStringAsync(cancellationToken),
                await missingMalformed.Content.ReadAsStringAsync(cancellationToken));

            using var hiddenUnknown = await SendCalendarBodyAsync(
                employeeClient,
                method,
                $"/api/v1/calendar/{hiddenId}/{suffix}",
                """{"rowVersion":"11111111-1111-1111-1111-111111111111","notAField":true}""",
                cancellationToken);
            using var missingUnknown = await SendCalendarBodyAsync(
                employeeClient,
                method,
                $"/api/v1/calendar/{missingId}/{suffix}",
                """{"rowVersion":"11111111-1111-1111-1111-111111111111","notAField":true}""",
                cancellationToken);
            Assert.Equal(HttpStatusCode.NotFound, hiddenUnknown.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missingUnknown.StatusCode);
            Assert.Equal(
                await hiddenUnknown.Content.ReadAsStringAsync(cancellationToken),
                await missingUnknown.Content.ReadAsStringAsync(cancellationToken));
        }

        var manageDeniedBefore = await CountAuditsAsync(employee.EmployeeId, CalendarAuditCodes.CalendarEntryManageDenied);
        using var unmanageableMalformed = await SendCalendarBodyAsync(
            employeeClient,
            HttpMethod.Post,
            $"/api/v1/calendar/{visibleId}/cancel",
            "{",
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, unmanageableMalformed.StatusCode);
        using var unmanageableUnknown = await SendCalendarBodyAsync(
            employeeClient,
            HttpMethod.Put,
            $"/api/v1/calendar/{visibleId}/participants",
            """{"rowVersion":"11111111-1111-1111-1111-111111111111","visibility":"All"}""",
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, unmanageableUnknown.StatusCode);
        Assert.Equal(
            manageDeniedBefore + 2,
            await CountAuditsAsync(employee.EmployeeId, CalendarAuditCodes.CalendarEntryManageDenied));

        using var manageableMalformed = await SendCalendarBodyAsync(
            ceoClient,
            HttpMethod.Post,
            $"/api/v1/calendar/{visibleId}/cancel",
            "{",
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, manageableMalformed.StatusCode);
        using var manageableUnknown = await SendCalendarBodyAsync(
            ceoClient,
            HttpMethod.Put,
            $"/api/v1/calendar/{visibleId}/participants",
            $$"""{"rowVersion":"{{visibleVersion}}","internalParticipants":[],"externalParticipants":[],"status":"Scheduled"}""",
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, manageableUnknown.StatusCode);
    }

    [Fact]
    public async Task Stale_value_equivalent_patch_is_409_and_matching_noop_writes_no_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "NoOp CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        using var create = await client.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(AllDayMeetingBody(
                CalendarEntryTypes.DepartmentMeeting,
                "Stable Title",
                FoundationReferenceData.Departments.MarketingId)),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        var entryId = created.RootElement.GetProperty("id").GetGuid();
        var version = created.RootElement.GetProperty("rowVersion").GetGuid();
        var updatedAt = created.RootElement.GetProperty("updatedAt").GetDateTimeOffset();

        var updatedBefore = await CountAuditsAsync(ceo.EmployeeId, CalendarAuditCodes.CalendarEntryUpdated);
        using var stale = await client.PatchAsync(
            $"/api/v1/calendar/{entryId}",
            JsonContent.Create(new { title = "Stable Title", rowVersion = Guid.NewGuid() }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(updatedBefore, await CountAuditsAsync(ceo.EmployeeId, CalendarAuditCodes.CalendarEntryUpdated));

        using var noOp = await client.PatchAsync(
            $"/api/v1/calendar/{entryId}",
            JsonContent.Create(new { title = "Stable Title", rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, noOp.StatusCode);
        using var noOpBody = JsonDocument.Parse(await noOp.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(version, noOpBody.RootElement.GetProperty("rowVersion").GetGuid());
        Assert.Equal(updatedAt, noOpBody.RootElement.GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(updatedBefore, await CountAuditsAsync(ceo.EmployeeId, CalendarAuditCodes.CalendarEntryUpdated));
    }

    [Fact]
    public async Task Duplicate_participant_identifiers_return_400()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "Dup CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        using var create = await client.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(new
            {
                entryType = CalendarEntryTypes.ClientMeeting,
                title = "Dup Participants",
                clientNameSnapshot = "Acme Corp",
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-05",
                endDate = "2026-10-05",
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(cancellationToken));
        var entryId = created.RootElement.GetProperty("id").GetGuid();
        var version = created.RootElement.GetProperty("rowVersion").GetGuid();
        var organizerId = created.RootElement
            .GetProperty("internalParticipants")[0]
            .GetProperty("employeeId")
            .GetGuid();
        using var seedExternal = await client.PutAsync(
            $"/api/v1/calendar/{entryId}/participants",
            JsonContent.Create(new
            {
                rowVersion = version,
                internalParticipants = new[]
                {
                    new { employeeId = organizerId, participantRole = CalendarParticipantRoles.Organizer },
                },
                externalParticipants = new[]
                {
                    new { displayName = "Guest One", organizationName = (string?)null, email = (string?)null },
                },
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, seedExternal.StatusCode);
        using var seeded = JsonDocument.Parse(await seedExternal.Content.ReadAsStringAsync(cancellationToken));
        version = seeded.RootElement.GetProperty("rowVersion").GetGuid();
        var persistedExternalId = seeded.RootElement
            .GetProperty("externalParticipants")[0]
            .GetProperty("externalParticipantId")
            .GetGuid();

        using var duplicateInternal = await client.PutAsync(
            $"/api/v1/calendar/{entryId}/participants",
            JsonContent.Create(new
            {
                rowVersion = version,
                internalParticipants = new[]
                {
                    new { employeeId = organizerId, participantRole = CalendarParticipantRoles.Organizer },
                    new { employeeId = organizerId, participantRole = CalendarParticipantRoles.Attendee },
                },
                externalParticipants = Array.Empty<object>(),
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, duplicateInternal.StatusCode);

        using var duplicateExternal = await client.PutAsync(
            $"/api/v1/calendar/{entryId}/participants",
            JsonContent.Create(new
            {
                rowVersion = version,
                internalParticipants = new[]
                {
                    new { employeeId = organizerId, participantRole = CalendarParticipantRoles.Organizer },
                },
                externalParticipants = new[]
                {
                    new
                    {
                        externalParticipantId = persistedExternalId,
                        displayName = "Guest One",
                        organizationName = (string?)null,
                        email = (string?)null,
                    },
                    new
                    {
                        externalParticipantId = persistedExternalId,
                        displayName = "Guest Two",
                        organizationName = (string?)null,
                        email = (string?)null,
                    },
                },
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, duplicateExternal.StatusCode);
    }

    [Fact]
    public async Task List_query_boundaries_search_time_phase_pagination_and_date_overflow()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "Bounds CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/calendar?timePhase=Upcoming", cancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/calendar?timePhase=Past", cancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/calendar?timePhase=Current", cancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/calendar?timePhase=upcoming", cancellationToken)).StatusCode);

        var search100 = new string('a', 100);
        var search101 = new string('a', 101);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/calendar?search={search100}", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync($"/api/v1/calendar?search={search101}", cancellationToken)).StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync($"/api/v1/calendar?page={int.MaxValue}&pageSize=1", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync($"/api/v1/calendar?page={int.MaxValue}&pageSize=2", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/calendar?page=1073741824&pageSize=2", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/calendar?page=1073741825&pageSize=2", cancellationToken)).StatusCode);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/calendar?to=9999-12-31", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/calendar?to=9999-12-30", cancellationToken)).StatusCode);

        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/calendar?from=2026-01-01&to=2026-07-18", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/calendar?from=2026-01-01&to=2026-07-19", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/calendar?from=2026-01-01&to=2026-07-20", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Nested_participant_unknown_properties_are_rejected_on_create_and_put()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "Nested JSON CEO",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();

        using var createUnknown = await client.PostAsync(
            "/api/v1/calendar",
            new StringContent(
                """
                {
                  "entryType":"OnSiteMeeting",
                  "title":"Nested",
                  "isAllDay":false,
                  "locationType":"Unspecified",
                  "startsAt":"2026-10-03T09:00:00Z",
                  "endsAt":"2026-10-03T10:00:00Z",
                  "timeZoneId":"Etc/UTC",
                  "internalParticipants":[{"employeeId":"aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa","participantRole":"Attendee","jobTitle":"Eng"}]
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, createUnknown.StatusCode);

        using var created = await client.PostAsync(
            "/api/v1/calendar",
            JsonContent.Create(TimedMeetingBody(CalendarEntryTypes.OnSiteMeeting, "Nested Put")),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var createdBody = JsonDocument.Parse(await created.Content.ReadAsStringAsync(cancellationToken));
        var entryId = createdBody.RootElement.GetProperty("id").GetGuid();
        var version = createdBody.RootElement.GetProperty("rowVersion").GetGuid();

        using var createExternalUnknown = await client.PostAsync(
            "/api/v1/calendar",
            new StringContent(
                """
                {
                  "entryType":"ClientMeeting",
                  "title":"Nested External",
                  "isAllDay":true,
                  "locationType":"Unspecified",
                  "startDate":"2026-10-05",
                  "endDate":"2026-10-05",
                  "clientNameSnapshot":"Acme",
                  "externalParticipants":[{"displayName":"Guest","jobTitle":"Visitor"}]
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, createExternalUnknown.StatusCode);

        using var putUnknown = await client.PutAsync(
            $"/api/v1/calendar/{entryId}/participants",
            new StringContent(
                $$"""
                {
                  "rowVersion":"{{version}}",
                  "internalParticipants":[{"employeeId":"{{ceo.EmployeeId}}","participantRole":"Organizer","displayName":"CEO"}],
                  "externalParticipants":[]
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, putUnknown.StatusCode);

        using var putExternalUnknown = await client.PutAsync(
            $"/api/v1/calendar/{entryId}/participants",
            new StringContent(
                $$"""
                {
                  "rowVersion":"{{version}}",
                  "internalParticipants":[{"employeeId":"{{ceo.EmployeeId}}","participantRole":"Organizer"}],
                  "externalParticipants":[{"displayName":"Guest","workEmail":"a@b.test"}]
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, putExternalUnknown.StatusCode);
    }

    private static async Task<HttpResponseMessage> SendCalendarBodyAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string json,
        CancellationToken cancellationToken) =>
        await client.SendAsync(
            new HttpRequestMessage(method, path)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            },
            cancellationToken);

    private async Task AssertCreatedAsync(SeededEmployee actor, object body, CancellationToken cancellationToken)
    {
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, actor.SubjectId).CreateClient();
        using var response = await client.PostAsync("/api/v1/calendar", JsonContent.Create(body), cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<Guid> CreateAndReadIdAsync(
        HttpClient client,
        object body,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsync("/api/v1/calendar", JsonContent.Create(body), cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        return document.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task AssertFilterContainsAsync(
        HttpClient client,
        string filter,
        Guid entryId,
        CancellationToken cancellationToken)
    {
        using var response = await client.GetAsync($"/api/v1/calendar?filter={filter}&status=Any", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Contains(
            document.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == entryId);
    }

    private static object AllDayMeetingBody(string entryType, string title, Guid? departmentId = null) =>
        entryType switch
        {
            CalendarEntryTypes.DepartmentMeeting => new
            {
                entryType,
                title,
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-01",
                endDate = "2026-10-01",
                departmentId,
            },
            _ => new
            {
                entryType,
                title,
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                startDate = "2026-10-02",
                endDate = "2026-10-02",
            },
        };

    private static object TimedMeetingBody(string entryType, string title) => new
    {
        entryType,
        title,
        isAllDay = false,
        locationType = CalendarLocationTypes.Unspecified,
        startsAt = "2026-10-03T09:00:00Z",
        endsAt = "2026-10-03T10:00:00Z",
        timeZoneId = "Etc/UTC",
    };

    private static object ProjectBody(string title, string projectScope, Guid? departmentId) =>
        departmentId is Guid department
            ? new
            {
                entryType = CalendarEntryTypes.Project,
                title,
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                projectScope,
                departmentId = department,
                startDate = "2026-10-01",
                endDate = "2026-10-15",
            }
            : new
            {
                entryType = CalendarEntryTypes.Project,
                title,
                isAllDay = true,
                locationType = CalendarLocationTypes.Unspecified,
                projectScope,
                startDate = "2026-10-01",
                endDate = "2026-10-15",
            };

    private static object ClientMeetingBody(string title) => new
    {
        entryType = CalendarEntryTypes.ClientMeeting,
        title,
        clientNameSnapshot = "Acme Corp",
        isAllDay = true,
        locationType = CalendarLocationTypes.Unspecified,
        startDate = "2026-10-05",
        endDate = "2026-10-05",
    };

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
