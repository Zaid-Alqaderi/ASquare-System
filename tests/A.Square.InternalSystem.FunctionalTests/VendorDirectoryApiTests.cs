using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.VendorDirectory.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class VendorDirectoryApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Anonymous_inactive_and_unauthorized_callers_are_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/v1/vendors", cancellationToken)).StatusCode);

        var inactive = await SeedEmployeeAsync("Inactive Vendor Caller", EmploymentStatus.Deactivated);
        using var inactiveClient = Client(inactive);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await inactiveClient.GetAsync("/api/v1/vendors", cancellationToken)).StatusCode);

        var marketing = await SeedEmployeeAsync(
            "Marketing Vendor Caller",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var marketingClient = Client(marketing);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await marketingClient.GetAsync("/api/v1/vendors", cancellationToken)).StatusCode);
        var deniedBefore = await CountAuditsAsync(
            marketing.EmployeeId,
            VendorDirectoryAuditCodes.VendorCreateDenied);
        using var deniedCreate = await marketingClient.PostAsJsonAsync(
            "/api/v1/vendors",
            new { displayName = "Denied Vendor", category = "Denied" },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, deniedCreate.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountAuditsAsync(marketing.EmployeeId, VendorDirectoryAuditCodes.VendorCreateDenied));
    }

    [Fact]
    public async Task Events_employee_committee_and_global_administration_can_view()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Vendor View CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var ceoClient = Client(ceo);
        var vendor = await CreateVendorAsync(ceoClient, $"View Vendor {Guid.NewGuid():N}", cancellationToken);

        var eventsEmployee = await SeedEmployeeAsync(
            "Events Vendor Viewer",
            departmentId: FoundationReferenceData.Departments.EventsId);
        var committee = await SeedEmployeeAsync("Committee Vendor Viewer", committeeMember: true);
        var administration = await SeedEmployeeAsync(
            "Administration Role Only",
            roleId: FoundationReferenceData.Roles.AdministrationId);

        foreach (var viewer in new[] { eventsEmployee, committee })
        {
            using var client = Client(viewer);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/vendors", cancellationToken)).StatusCode);
            Assert.Equal(
                HttpStatusCode.OK,
                (await client.GetAsync($"/api/v1/vendors/{vendor.Id}", cancellationToken)).StatusCode);
        }

        using var administrationClient = Client(administration);
        Assert.Equal(
            HttpStatusCode.OK,
            (await administrationClient.GetAsync("/api/v1/vendors", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await administrationClient.GetAsync($"/api/v1/vendors/{vendor.Id}", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Capabilities_reflect_baseline_view_and_manage_limbs()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/v1/vendors/capabilities", cancellationToken)).StatusCode);

        var cases = new (SeededEmployee Employee, bool CanView, bool CanOpen, bool CanManage)[]
        {
            (await SeedEmployeeAsync("Caps CEO", roleId: FoundationReferenceData.Roles.CeoId), true, true, true),
            (await SeedEmployeeAsync(
                "Caps Events Head",
                departmentId: FoundationReferenceData.Departments.EventsId,
                roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
                roleScopeDepartmentId: FoundationReferenceData.Departments.EventsId), true, true, true),
            (await SeedEmployeeAsync(
                "Caps Events Employee",
                departmentId: FoundationReferenceData.Departments.EventsId), true, true, false),
            (await SeedEmployeeAsync("Caps Committee Member", committeeMember: true), true, true, false),
            (await SeedEmployeeAsync(
                "Caps Administration Role",
                roleId: FoundationReferenceData.Roles.AdministrationId), true, true, true),
            (await SeedEmployeeAsync(
                "Caps Marketing Employee",
                departmentId: FoundationReferenceData.Departments.MarketingId), false, false, false),
            (await SeedEmployeeAsync("Caps Inactive", EmploymentStatus.Deactivated), false, false, false),
        };

        foreach (var (employee, canView, canOpen, canManage) in cases)
        {
            using var client = Client(employee);
            using var response = await client.GetAsync("/api/v1/vendors/capabilities", cancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            Assert.Equal(canView, document.RootElement.GetProperty("canView").GetBoolean());
            Assert.Equal(canOpen, document.RootElement.GetProperty("canOpen").GetBoolean());
            Assert.Equal(canManage, document.RootElement.GetProperty("canManage").GetBoolean());
        }
    }

    [Fact]
    public async Task List_items_are_summaries_with_active_child_counts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Vendor Summary CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        var vendor = await CreateVendorAsync(
            client,
            $"Summary Vendor {Guid.NewGuid():N}",
            cancellationToken,
            includeChildren: true);

        using var response = await client.GetAsync("/api/v1/vendors?pageSize=100", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var item = document.RootElement.GetProperty("items").EnumerateArray()
            .Single(element => element.GetProperty("id").GetGuid() == vendor.Id);
        Assert.Equal(1, item.GetProperty("contactCount").GetInt32());
        Assert.Equal(1, item.GetProperty("serviceOfferingCount").GetInt32());
        Assert.Equal(1, item.GetProperty("linkCount").GetInt32());
        foreach (var hidden in new[] { "contacts", "serviceOfferings", "links", "internalNotes", "address", "description", "rowVersion" })
        {
            Assert.False(item.TryGetProperty(hidden, out _), $"List item unexpectedly exposes '{hidden}'.");
        }
    }

    [Fact]
    public async Task Ceo_create_update_archive_restore_preserve_status_and_write_redacted_audits()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Vendor Lifecycle CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        var created = await CreateVendorAsync(
            client,
            $"Sensitive Vendor {Guid.NewGuid():N}",
            cancellationToken,
            status: "Inactive",
            includeChildren: true);

        var updateBody = FullUpdateBody(
            created,
            displayName: "Updated Secret Display Name",
            status: "Active",
            contacts:
            [
                new
                {
                    id = created.Contacts[0].GetProperty("id").GetGuid(),
                    fullName = "Updated Private Contact",
                    jobTitle = "Director",
                    email = "private@example.test",
                    phoneNumber = "+966500000001",
                    isPrimary = true,
                },
            ],
            serviceOfferings: Array.Empty<object>(),
            links: Array.Empty<object>());
        using var update = await client.PutAsJsonAsync(
            $"/api/v1/vendors/{created.Id}",
            updateBody,
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var current = await ReadVendorAsync(update, cancellationToken);
        Assert.Equal("Active", current.Status);

        current = await LifecycleAsync(client, current, "archive", cancellationToken);
        Assert.True(current.IsArchived);
        Assert.Equal("Active", current.Status);
        var archivedAuditCount = await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorArchived);

        var idempotentArchive = await LifecycleAsync(client, current, "archive", cancellationToken);
        Assert.Equal(current.RowVersion, idempotentArchive.RowVersion);
        Assert.Equal(
            archivedAuditCount,
            await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorArchived));

        current = await LifecycleAsync(client, current, "restore", cancellationToken);
        Assert.False(current.IsArchived);
        Assert.Equal("Active", current.Status);
        var restoredAuditCount = await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorRestored);

        var idempotentRestore = await LifecycleAsync(client, current, "restore", cancellationToken);
        Assert.Equal(current.RowVersion, idempotentRestore.RowVersion);
        Assert.Equal(
            restoredAuditCount,
            await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorRestored));

        Assert.Equal(1, await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorCreated));
        Assert.Equal(1, await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated));
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var snapshots = await database.SharedAuditEvents
            .Where(item => item.ActorEmployeeId == ceo.EmployeeId && item.ModuleCode == VendorDirectoryAuditCodes.ModuleCode)
            .Select(item => new { item.BeforeSnapshot, item.AfterSnapshot })
            .ToListAsync(cancellationToken);
        Assert.All(snapshots, snapshot =>
        {
            var serialized = $"{snapshot.BeforeSnapshot}{snapshot.AfterSnapshot}";
            Assert.DoesNotContain("private@example.test", serialized, StringComparison.Ordinal);
            Assert.DoesNotContain("Updated Private Contact", serialized, StringComparison.Ordinal);
            foreach (var json in new[] { snapshot.BeforeSnapshot, snapshot.AfterSnapshot }.Where(item => item is not null))
            {
                using var document = JsonDocument.Parse(json!);
                Assert.False(document.RootElement.TryGetProperty("display_name", out _));
                Assert.False(document.RootElement.TryGetProperty("full_name", out _));
                Assert.False(document.RootElement.TryGetProperty("email", out _));
                Assert.False(document.RootElement.TryGetProperty("internal_notes", out _));
            }
        });
    }

    [Fact]
    public async Task Events_head_can_manage_and_events_employee_denial_is_audited()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventsHead = await SeedEmployeeAsync(
            "Vendor Events Head",
            departmentId: FoundationReferenceData.Departments.EventsId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.EventsId);
        using var headClient = Client(eventsHead);
        var vendor = await CreateVendorAsync(headClient, $"Head Vendor {Guid.NewGuid():N}", cancellationToken);

        var eventsEmployee = await SeedEmployeeAsync(
            "Vendor Events Employee",
            departmentId: FoundationReferenceData.Departments.EventsId);
        using var employeeClient = Client(eventsEmployee);
        var deniedBefore = await CountAuditsAsync(
            eventsEmployee.EmployeeId,
            VendorDirectoryAuditCodes.VendorManageDenied);
        using var denied = await employeeClient.PutAsJsonAsync(
            $"/api/v1/vendors/{vendor.Id}",
            FullUpdateBody(vendor, "Forbidden Update"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountAuditsAsync(eventsEmployee.EmployeeId, VendorDirectoryAuditCodes.VendorManageDenied));

        using var headUpdate = await headClient.PutAsJsonAsync(
            $"/api/v1/vendors/{vendor.Id}",
            FullUpdateBody(vendor, "Events Head Updated"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, headUpdate.StatusCode);
    }

    [Fact]
    public async Task Get_then_put_with_exact_current_row_version_succeeds_rotates_once_and_denial_does_not_rotate()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventsHead = await SeedEmployeeAsync(
            "Vendor Exact Token Head",
            departmentId: FoundationReferenceData.Departments.EventsId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.EventsId);
        using var headClient = Client(eventsHead);
        var created = await CreateVendorAsync(
            headClient,
            $"Exact Token Vendor {Guid.NewGuid():N}",
            cancellationToken,
            includeChildren: true);

        var committee = await SeedEmployeeAsync("Vendor Exact Token Committee", committeeMember: true);
        using var committeeClient = Client(committee);
        var versionBeforeDenial = created.RowVersion;
        using var denied = await committeeClient.PutAsJsonAsync(
            $"/api/v1/vendors/{created.Id}",
            FullUpdateBody(created, "Committee Forbidden"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        using var get = await headClient.GetAsync($"/api/v1/vendors/{created.Id}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var current = await ReadVendorAsync(get, cancellationToken);
        Assert.Equal(versionBeforeDenial, current.RowVersion);

        var hardcodedToken = current.RowVersion;
        using var put = await headClient.PutAsync(
            $"/api/v1/vendors/{created.Id}",
            new StringContent(
                $$"""
                {
                  "rowVersion":"{{hardcodedToken:D}}",
                  "displayName":"Exact Token Updated",
                  "category":"Production",
                  "description":"Sensitive description",
                  "address":"Sensitive address",
                  "internalNotes":"Sensitive notes",
                  "status":"Active",
                  "contacts":[{"id":"{{current.Contacts[0].GetProperty("id").GetGuid():D}}","fullName":"Updated Contact","jobTitle":"Manager","email":"contact@example.test","phoneNumber":"+966500000000","isPrimary":true}],
                  "serviceOfferings":[],
                  "links":[]
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await ReadVendorAsync(put, cancellationToken);
        Assert.NotEqual(hardcodedToken, updated.RowVersion);

        using var stale = await headClient.PutAsync(
            $"/api/v1/vendors/{created.Id}",
            new StringContent(
                $$"""
                {
                  "rowVersion":"{{hardcodedToken:D}}",
                  "displayName":"Stale Exact Token",
                  "category":"Production",
                  "description":"Sensitive description",
                  "address":"Sensitive address",
                  "internalNotes":"Sensitive notes",
                  "status":"Active",
                  "contacts":[],
                  "serviceOfferings":[],
                  "links":[]
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(
            1,
            await CountAuditsAsync(eventsHead.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated));
        Assert.Equal(
            1,
            await CountAuditsAsync(committee.EmployeeId, VendorDirectoryAuditCodes.VendorManageDenied));
    }

    [Fact]
    public async Task Host_get_then_put_inserts_children_with_exact_token_then_stale_token_conflicts()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var eventsHead = await SeedEmployeeAsync(
            "Vendor Child Insert Head",
            departmentId: FoundationReferenceData.Departments.EventsId,
            roleId: FoundationReferenceData.Roles.HeadOfDepartmentId,
            roleScopeDepartmentId: FoundationReferenceData.Departments.EventsId);
        using var client = Client(eventsHead);

        var created = await CreateVendorAsync(
            client,
            $"Child Insert Vendor {Guid.NewGuid():N}",
            cancellationToken,
            includeChildren: false);
        Assert.Empty(created.Contacts);
        Assert.Empty(created.ServiceOfferings);
        Assert.Empty(created.Links);

        using var get = await client.GetAsync($"/api/v1/vendors/{created.Id}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        var current = await ReadVendorAsync(get, cancellationToken);
        Assert.Equal(created.RowVersion, current.RowVersion);
        Assert.Empty(current.Contacts);

        var exactToken = current.RowVersion;
        var updatedBefore = await CountAuditsAsync(eventsHead.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated);
        using var put = await client.PutAsync(
            $"/api/v1/vendors/{created.Id}",
            new StringContent(
                $$"""
                {
                  "rowVersion":"{{exactToken:D}}",
                  "displayName":"Child Insert Updated",
                  "category":"Production",
                  "description":"After child insert",
                  "address":"Address",
                  "internalNotes":"Notes",
                  "status":"Active",
                  "contacts":[{"fullName":"Inserted Contact","jobTitle":"Manager","email":"inserted@example.test","phoneNumber":"+966500000010","isPrimary":true}],
                  "serviceOfferings":[{"serviceName":"Inserted Offering","description":"Offering notes"}],
                  "links":[{"linkType":"Website","url":"https://example.test/inserted"}]
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var updated = await ReadVendorAsync(put, cancellationToken);
        Assert.NotEqual(exactToken, updated.RowVersion);
        Assert.Equal("Child Insert Updated", updated.DisplayName);
        Assert.Single(updated.Contacts);
        Assert.Equal("Inserted Contact", updated.Contacts[0].GetProperty("fullName").GetString());
        Assert.Single(updated.ServiceOfferings);
        Assert.Equal("Inserted Offering", updated.ServiceOfferings[0].GetProperty("serviceName").GetString());
        Assert.Single(updated.Links);
        Assert.Equal("https://example.test/inserted", updated.Links[0].GetProperty("url").GetString());
        Assert.Equal(
            updatedBefore + 1,
            await CountAuditsAsync(eventsHead.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated));

        using var verifyGet = await client.GetAsync($"/api/v1/vendors/{created.Id}", cancellationToken);
        var verified = await ReadVendorAsync(verifyGet, cancellationToken);
        Assert.Equal(updated.RowVersion, verified.RowVersion);
        Assert.Single(verified.Contacts);
        Assert.Single(verified.ServiceOfferings);
        Assert.Single(verified.Links);

        using var stale = await client.PutAsync(
            $"/api/v1/vendors/{created.Id}",
            new StringContent(
                $$"""
                {
                  "rowVersion":"{{exactToken:D}}",
                  "displayName":"Stale Child Insert",
                  "category":"Production",
                  "description":"Should not apply",
                  "address":"Address",
                  "internalNotes":"Notes",
                  "status":"Active",
                  "contacts":[],
                  "serviceOfferings":[],
                  "links":[]
                }
                """,
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal(
            updatedBefore + 1,
            await CountAuditsAsync(eventsHead.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated));

        using var afterStale = await client.GetAsync($"/api/v1/vendors/{created.Id}", cancellationToken);
        var unchanged = await ReadVendorAsync(afterStale, cancellationToken);
        Assert.Equal(updated.RowVersion, unchanged.RowVersion);
        Assert.Equal("Child Insert Updated", unchanged.DisplayName);
        Assert.Single(unchanged.Contacts);
        Assert.Single(unchanged.ServiceOfferings);
        Assert.Single(unchanged.Links);
    }

    [Fact]
    public async Task Unauthorized_direct_lookup_and_mutation_are_blind_404_without_denial_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Vendor Blind CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var ceoClient = Client(ceo);
        var vendor = await CreateVendorAsync(ceoClient, $"Blind Vendor {Guid.NewGuid():N}", cancellationToken);
        var outsider = await SeedEmployeeAsync(
            "Vendor Blind Outsider",
            departmentId: FoundationReferenceData.Departments.MarketingId);
        using var client = Client(outsider);
        var auditsBefore = await CountAuditsAsync(outsider.EmployeeId, VendorDirectoryAuditCodes.VendorManageDenied);

        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/vendors/{vendor.Id}", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync(
                $"/api/v1/vendors/{vendor.Id}",
                FullUpdateBody(vendor, "Blind Update"),
                cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.PostAsJsonAsync(
                $"/api/v1/vendors/{vendor.Id}/archive",
                new { rowVersion = vendor.RowVersion },
                cancellationToken)).StatusCode);
        Assert.Equal(
            auditsBefore,
            await CountAuditsAsync(outsider.EmployeeId, VendorDirectoryAuditCodes.VendorManageDenied));
    }

    [Fact]
    public async Task Strict_json_validation_concurrency_and_validation_failures_write_no_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Vendor Validation CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        var createDeniedBefore = await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorCreateDenied);
        var createdBefore = await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorCreated);

        using var unknownCreate = await client.PostAsync(
            "/api/v1/vendors",
            new StringContent(
                """{"displayName":"Unknown","category":"Test","unexpected":true}""",
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, unknownCreate.StatusCode);
        using var nestedUnknown = await client.PostAsync(
            "/api/v1/vendors",
            new StringContent(
                """{"displayName":"Nested","category":"Test","contacts":[{"fullName":"Contact","displayName":"Leak"}]}""",
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, nestedUnknown.StatusCode);
        Assert.Equal(createDeniedBefore, await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorCreateDenied));
        Assert.Equal(createdBefore, await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorCreated));

        var vendor = await CreateVendorAsync(client, $"Concurrency Vendor {Guid.NewGuid():N}", cancellationToken);
        var updatedBefore = await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated);
        using var stale = await client.PutAsJsonAsync(
            $"/api/v1/vendors/{vendor.Id}",
            FullUpdateBody(vendor, "Stale", rowVersion: Guid.NewGuid()),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        using var invalid = await client.PutAsJsonAsync(
            $"/api/v1/vendors/{vendor.Id}",
            FullUpdateBody(vendor, "Invalid", status: "Archived"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(updatedBefore, await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated));
    }

    [Fact]
    public async Task Full_put_soft_removes_omitted_children_and_rejects_foreign_or_removed_ids()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Vendor Children CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        var first = await CreateVendorAsync(
            client,
            $"Children One {Guid.NewGuid():N}",
            cancellationToken,
            includeChildren: true);
        var second = await CreateVendorAsync(
            client,
            $"Children Two {Guid.NewGuid():N}",
            cancellationToken,
            includeChildren: true);
        var removedContactId = first.Contacts[0].GetProperty("id").GetGuid();

        using var replace = await client.PutAsJsonAsync(
            $"/api/v1/vendors/{first.Id}",
            FullUpdateBody(
                first,
                "Children Replaced",
                contacts: Array.Empty<object>(),
                serviceOfferings: Array.Empty<object>(),
                links: Array.Empty<object>()),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replace.StatusCode);
        var replaced = await ReadVendorAsync(replace, cancellationToken);
        Assert.Empty(replaced.Contacts);
        Assert.Empty(replaced.ServiceOfferings);
        Assert.Empty(replaced.Links);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            Assert.NotNull((await database.VendorContacts.SingleAsync(item => item.Id == removedContactId, cancellationToken)).RemovedAt);
            Assert.Equal(1, await database.VendorContacts.CountAsync(item => item.VendorId == first.Id, cancellationToken));
        }

        var updatedBefore = await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated);
        foreach (var invalidId in new[] { removedContactId, second.Contacts[0].GetProperty("id").GetGuid() })
        {
            using var invalid = await client.PutAsJsonAsync(
                $"/api/v1/vendors/{first.Id}",
                FullUpdateBody(
                    replaced,
                    "Rejected Child",
                    contacts:
                    [
                        new
                        {
                            id = invalidId,
                            fullName = "Invalid Existing Contact",
                            jobTitle = (string?)null,
                            email = (string?)null,
                            phoneNumber = (string?)null,
                            isPrimary = true,
                        },
                    ]),
                cancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        }

        Assert.Equal(updatedBefore, await CountAuditsAsync(ceo.EmployeeId, VendorDirectoryAuditCodes.VendorUpdated));
    }

    [Fact]
    public async Task List_enforces_page_bounds_and_deterministic_display_name_then_id_order()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync("Vendor Paging CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var client = Client(ceo);
        _ = await CreateVendorAsync(client, $"aaa paging {Guid.NewGuid():N}", cancellationToken);
        _ = await CreateVendorAsync(client, $"ZZZ paging {Guid.NewGuid():N}", cancellationToken);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/vendors?pageSize=101", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync("/api/v1/vendors?page=0", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.GetAsync($"/api/v1/vendors?page={int.MaxValue}&pageSize=2", cancellationToken)).StatusCode);

        using var response = await client.GetAsync("/api/v1/vendors?page=1&pageSize=100&includeArchived=true", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var items = document.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => (
                Name: item.GetProperty("displayName").GetString()!,
                Id: item.GetProperty("id").GetGuid()))
            .ToArray();
        var expected = items
            .OrderBy(item => item.Name.ToLowerInvariant(), StringComparer.Ordinal)
            .ThenBy(item => item.Id)
            .ToArray();
        Assert.Equal(expected, items);
    }

    private HttpClient Client(SeededEmployee employee) =>
        factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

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
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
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

    private static async Task<VendorResponse> CreateVendorAsync(
        HttpClient client,
        string displayName,
        CancellationToken cancellationToken,
        string status = "Active",
        bool includeChildren = false)
    {
        object body = new
        {
            displayName,
            category = "Production",
            description = "Sensitive description",
            address = "Sensitive address",
            internalNotes = "Sensitive notes",
            status,
            contacts = includeChildren
                ? new object[]
                {
                    new
                    {
                        fullName = "Private Contact",
                        jobTitle = "Manager",
                        email = "contact@example.test",
                        phoneNumber = "+966500000000",
                        isPrimary = true,
                    },
                }
                : [],
            serviceOfferings = includeChildren
                ? new object[] { new { serviceName = "Catering", description = "Private offering" } }
                : [],
            links = includeChildren
                ? new object[] { new { linkType = "Website", url = "https://example.test/vendor" } }
                : [],
        };
        using var response = await client.PostAsJsonAsync("/api/v1/vendors", body, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadVendorAsync(response, cancellationToken);
    }

    private static object FullUpdateBody(
        VendorResponse vendor,
        string displayName,
        string? status = null,
        Guid? rowVersion = null,
        object[]? contacts = null,
        object[]? serviceOfferings = null,
        object[]? links = null) =>
        new
        {
            rowVersion = rowVersion ?? vendor.RowVersion,
            displayName,
            category = "Production",
            description = "Sensitive description",
            address = "Sensitive address",
            internalNotes = "Sensitive notes",
            status = status ?? vendor.Status,
            contacts = contacts ?? Array.Empty<object>(),
            serviceOfferings = serviceOfferings ?? Array.Empty<object>(),
            links = links ?? Array.Empty<object>(),
        };

    private static async Task<VendorResponse> LifecycleAsync(
        HttpClient client,
        VendorResponse vendor,
        string action,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/v1/vendors/{vendor.Id}/{action}",
            new { rowVersion = vendor.RowVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadVendorAsync(response, cancellationToken);
    }

    private static async Task<VendorResponse> ReadVendorAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var root = document.RootElement;
        return new VendorResponse(
            root.GetProperty("id").GetGuid(),
            root.GetProperty("displayName").GetString()!,
            root.GetProperty("status").GetString()!,
            root.GetProperty("isArchived").GetBoolean(),
            root.GetProperty("rowVersion").GetGuid(),
            root.GetProperty("contacts").EnumerateArray().Select(item => item.Clone()).ToArray(),
            root.GetProperty("serviceOfferings").EnumerateArray().Select(item => item.Clone()).ToArray(),
            root.GetProperty("links").EnumerateArray().Select(item => item.Clone()).ToArray());
    }

    private async Task<int> CountAuditsAsync(Guid actorEmployeeId, string actionCode)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.SharedAuditEvents.CountAsync(
            item => item.ActorEmployeeId == actorEmployeeId && item.ActionCode == actionCode,
            TestContext.Current.CancellationToken);
    }

    private sealed record SeededEmployee(Guid EmployeeId, string SubjectId);

    private sealed record VendorResponse(
        Guid Id,
        string DisplayName,
        string Status,
        bool IsArchived,
        Guid RowVersion,
        JsonElement[] Contacts,
        JsonElement[] ServiceOfferings,
        JsonElement[] Links);
}
