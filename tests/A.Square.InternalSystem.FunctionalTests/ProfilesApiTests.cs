using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class ProfilesApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Production_style_anonymous_and_forged_headers_return_401()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);

        using var forged = factory.CreateClient();
        forged.DefaultRequestHeaders.Add("X-Employee-Id", Guid.NewGuid().ToString());
        forged.DefaultRequestHeaders.Add("CF-Access-Authenticated-User-Email", "ceo@example.test");
        Assert.Equal(HttpStatusCode.Unauthorized, (await forged.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Unlinked_and_inactive_callers_return_403()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var unlinkedSubject = Guid.NewGuid().ToString("N");
        using (var unlinkedClient = factory.WithVerifiedIdentity(Provider, Tenant, unlinkedSubject).CreateClient())
        {
            Assert.Equal(
                HttpStatusCode.Forbidden,
                (await unlinkedClient.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);
        }

        var inactive = await SeedEmployeeAsync(
            displayName: "Inactive Caller",
            subjectId: Guid.NewGuid().ToString("N"),
            status: EmploymentStatus.Deactivated);
        using var inactiveClient = factory.WithVerifiedIdentity(Provider, Tenant, inactive.SubjectId).CreateClient();
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await inactiveClient.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task List_detail_and_me_return_allowlisted_active_directory_data()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync(
            "Directory Viewer",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            jobTitle: "Marketer");
        var inactive = await SeedEmployeeAsync(
            "Hidden Inactive",
            Guid.NewGuid().ToString("N"),
            status: EmploymentStatus.Deactivated);

        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        using var listResponse = await client.GetAsync("/api/v1/profiles?page=1&pageSize=100", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        using var listDocument = JsonDocument.Parse(await listResponse.Content.ReadAsStringAsync(cancellationToken));
        AssertAllowlistedDirectoryPayload(listDocument.RootElement.GetProperty("items").EnumerateArray().First());
        Assert.DoesNotContain(
            listDocument.RootElement.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("employeeId").GetGuid() == inactive.EmployeeId);

        using var meResponse = await client.GetAsync("/api/v1/profiles/me", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        using var meDocument = JsonDocument.Parse(await meResponse.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(employee.EmployeeId, meDocument.RootElement.GetProperty("employeeId").GetGuid());
        Assert.Equal("Marketer", meDocument.RootElement.GetProperty("jobTitle").GetString());
        AssertAllowlistedDirectoryPayload(meDocument.RootElement);

        using var detailResponse = await client.GetAsync($"/api/v1/profiles/{employee.EmployeeId}", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);

        using var inactiveDetail = await client.GetAsync($"/api/v1/profiles/{inactive.EmployeeId}", cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, inactiveDetail.StatusCode);
    }

    [Fact]
    public async Task By_username_returns_public_safe_profile_and_404_for_unknown()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync(
            "Username Lookup Target",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId,
            jobTitle: "Marketer");

        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        using var meResponse = await client.GetAsync("/api/v1/profiles/me", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, meResponse.StatusCode);
        using var meDocument = JsonDocument.Parse(await meResponse.Content.ReadAsStringAsync(cancellationToken));
        var username = meDocument.RootElement.GetProperty("username").GetString();
        Assert.False(string.IsNullOrWhiteSpace(username));

        using var byUsernameResponse = await client.GetAsync(
            $"/api/v1/profiles/by-username/{username}",
            cancellationToken);
        var body = await byUsernameResponse.Content.ReadAsStringAsync(cancellationToken);
        Assert.Equal(HttpStatusCode.OK, byUsernameResponse.StatusCode);
        using var document = JsonDocument.Parse(body);
        Assert.Equal(employee.EmployeeId, document.RootElement.GetProperty("employeeId").GetGuid());
        Assert.Equal(username, document.RootElement.GetProperty("username").GetString());
        Assert.Equal("Marketer", document.RootElement.GetProperty("jobTitle").GetString());
        Assert.False(document.RootElement.TryGetProperty("workEmail", out _));
        Assert.False(document.RootElement.TryGetProperty("workPhone", out _));
        Assert.False(document.RootElement.TryGetProperty("rowVersion", out _));

        using var unknown = await client.GetAsync(
            $"/api/v1/profiles/by-username/no-such-person-{Guid.NewGuid():N}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task Pagination_search_and_department_filters_work()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var caller = await SeedEmployeeAsync($"Caller {suffix}", Guid.NewGuid().ToString("N"));
        var marketing = await SeedEmployeeAsync(
            $"Zebra Marketing {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.MarketingId);
        _ = await SeedEmployeeAsync(
            $"Alpha IT {suffix}",
            Guid.NewGuid().ToString("N"),
            departmentId: FoundationReferenceData.Departments.ItSolutionsId);

        using var client = factory.WithVerifiedIdentity(Provider, Tenant, caller.SubjectId).CreateClient();
        using var search = await client.GetAsync(
            $"/api/v1/profiles?search={Uri.EscapeDataString($"Marketing {suffix}")}",
            cancellationToken);
        using var searchDocument = JsonDocument.Parse(await search.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(1, searchDocument.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            marketing.EmployeeId,
            searchDocument.RootElement.GetProperty("items")[0].GetProperty("employeeId").GetGuid());

        using var department = await client.GetAsync(
            $"/api/v1/profiles?departmentId={FoundationReferenceData.Departments.MarketingId}&search={Uri.EscapeDataString(suffix)}",
            cancellationToken);
        using var departmentDocument = JsonDocument.Parse(await department.Content.ReadAsStringAsync(cancellationToken));
        Assert.All(
            departmentDocument.RootElement.GetProperty("items").EnumerateArray(),
            item => Assert.Equal(
                FoundationReferenceData.Departments.MarketingId,
                item.GetProperty("department").GetProperty("id").GetGuid()));
    }

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8];

    private static MultipartFormDataContent AvatarUpload(byte[] bytes, string fileName = "me.png", string contentType = "image/png")
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        return form;
    }

    [Fact]
    public async Task Activity_lists_only_my_succeeded_actions_newest_first_without_snapshots_and_pages()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var me = await SeedEmployeeAsync("Activity Owner", Guid.NewGuid().ToString("N"));
        var other = await SeedEmployeeAsync("Activity Other", Guid.NewGuid().ToString("N"));
        var start = new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            SharedAuditEvent Event(Guid actor, string action, string outcome, int minutes, string? snapshot = null) =>
                new(
                    Guid.NewGuid(),
                    start.AddMinutes(minutes),
                    Guid.NewGuid(),
                    actor,
                    "TaskManagement",
                    action,
                    "Task",
                    Guid.NewGuid(),
                    outcome,
                    beforeSnapshot: null,
                    afterSnapshot: snapshot,
                    snapshotSchemaVersion: snapshot is null ? null : 1);

            database.SharedAuditEvents.AddRange(
                Event(me.EmployeeId, "TaskCreated", "Succeeded", 1, """{"title":"secret plan"}"""),
                Event(me.EmployeeId, "TaskUpdated", "Succeeded", 2),
                Event(me.EmployeeId, "TaskCancelled", "Succeeded", 3),
                Event(me.EmployeeId, "TaskCreateDenied", "Denied", 4),
                Event(other.EmployeeId, "TaskCreated", "Succeeded", 5));
            await database.SaveChangesAsync(cancellationToken);
        }

        using var client = factory.WithVerifiedIdentity(Provider, Tenant, me.SubjectId).CreateClient();
        using var first = await client.GetAsync("/api/v1/profiles/me/activity?pageSize=2", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var raw = await first.Content.ReadAsStringAsync(cancellationToken);
        Assert.DoesNotContain("secret plan", raw, StringComparison.Ordinal);
        using var page1 = JsonDocument.Parse(raw);
        Assert.Equal(3, page1.RootElement.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            ["TaskCancelled", "TaskUpdated"],
            page1.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("actionCode").GetString()));
        Assert.All(
            page1.RootElement.GetProperty("items").EnumerateArray(),
            item => Assert.Equal(
                ["id", "occurredAt", "moduleCode", "actionCode", "resourceType", "resourceId"],
                item.EnumerateObject().Select(property => property.Name)));

        using var second = await client.GetAsync("/api/v1/profiles/me/activity?pageSize=2&page=2", cancellationToken);
        using var page2 = JsonDocument.Parse(await second.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(
            ["TaskCreated"],
            page2.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("actionCode").GetString()));

        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/profiles/me/activity?pageSize=500", cancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/v1/profiles/me/activity?page=0", cancellationToken)).StatusCode);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/profiles/me/activity", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Avatar_requires_a_signed_in_caller()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/profiles/me/avatar", cancellationToken)).StatusCode);
        using var upload = AvatarUpload(PngBytes);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PatchAsync("/api/v1/profiles/me/avatar", upload, cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Avatar_upload_overwrites_in_place_and_is_readable_by_a_peer()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Avatar Owner", Guid.NewGuid().ToString("N"));
        var peer = await SeedEmployeeAsync("Avatar Peer", Guid.NewGuid().ToString("N"));
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, owner.SubjectId).CreateClient();
        using var peerClient = factory.WithVerifiedIdentity(Provider, Tenant, peer.SubjectId).CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/profiles/me/avatar", cancellationToken)).StatusCode);

        using (var first = AvatarUpload(PngBytes))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsync("/api/v1/profiles/me/avatar", first, cancellationToken)).StatusCode);
        }

        using (var mine = await client.GetAsync("/api/v1/profiles/me/avatar", cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
            Assert.Equal("image/png", mine.Content.Headers.ContentType?.MediaType);
            Assert.Equal("nosniff", mine.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Contains("no-cache", mine.Headers.CacheControl?.ToString());
            Assert.Equal(PngBytes, await mine.Content.ReadAsByteArrayAsync(cancellationToken));
        }

        // A different format replaces the first one, so only the JPEG is left for this employee.
        using (var second = AvatarUpload(JpegBytes, "me.jpg", "image/jpeg"))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsync("/api/v1/profiles/me/avatar", second, cancellationToken)).StatusCode);
        }

        using (var seenByPeer = await peerClient.GetAsync($"/api/v1/profiles/{owner.EmployeeId}/avatar", cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, seenByPeer.StatusCode);
            Assert.Equal("image/jpeg", seenByPeer.Content.Headers.ContentType?.MediaType);
            Assert.Equal(JpegBytes, await seenByPeer.Content.ReadAsByteArrayAsync(cancellationToken));
        }

        Assert.True(await factory.ObjectStore.ExistsAsync(
            "avatars",
            $"{owner.EmployeeId:D}.jpg",
            cancellationToken));
        Assert.False(await factory.ObjectStore.ExistsAsync(
            "avatars",
            $"{owner.EmployeeId:D}.png",
            cancellationToken));
    }

    [Fact]
    public async Task Avatar_upload_rejects_non_images_and_oversized_files_and_keeps_the_current_one()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("Avatar Validator", Guid.NewGuid().ToString("N"));
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        using (var good = AvatarUpload(PngBytes))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsync("/api/v1/profiles/me/avatar", good, cancellationToken)).StatusCode);
        }

        // The claimed type and file name say PNG; the bytes say otherwise.
        using (var svg = AvatarUpload("<svg xmlns='http://www.w3.org/2000/svg'/>"u8.ToArray()))
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsync("/api/v1/profiles/me/avatar", svg, cancellationToken)).StatusCode);
        }

        using (var tooLarge = AvatarUpload([.. PngBytes, .. new byte[ProfileAvatarPolicy.MaxBytes]]))
        {
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await client.PatchAsync("/api/v1/profiles/me/avatar", tooLarge, cancellationToken)).StatusCode);
        }

        using (var extraField = AvatarUpload(PngBytes))
        {
            extraField.Add(new StringContent("x"), "name");
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PatchAsync("/api/v1/profiles/me/avatar", extraField, cancellationToken)).StatusCode);
        }

        using var stillThere = await client.GetAsync("/api/v1/profiles/me/avatar", cancellationToken);
        Assert.Equal(PngBytes, await stillThere.Content.ReadAsByteArrayAsync(cancellationToken));
    }

    [Fact]
    public async Task Self_patch_success_rotates_token_and_writes_exact_audit_snapshots()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("Self Editor", Guid.NewGuid().ToString("N"));
        var beforeVersion = await ReadRowVersionAsync(employee.EmployeeId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

        // Supplied biography is padded so the after snapshot must record the normalized stored value.
        using var response = await client.PatchAsync(
            "/api/v1/profiles/me",
            JsonContent.Create(new
            {
                professionalBiography = "  Updated bio  ",
                workPhone = "+15551234567",
                rowVersion = beforeVersion,
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var afterVersion = body.RootElement.GetProperty("rowVersion").GetGuid();
        Assert.NotEqual(beforeVersion, afterVersion);
        Assert.Equal("Updated bio", body.RootElement.GetProperty("professionalBiography").GetString());
        Assert.Equal("+15551234567", body.RootElement.GetProperty("workPhone").GetString());

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var audit = Assert.Single(await database.SharedAuditEvents
            .Where(item => item.ResourceId == employee.EmployeeId && item.ActionCode == ProfilesAuditCodes.ProfileSelfUpdated)
            .ToListAsync(cancellationToken));
        Assert.Equal(SharedAuditOutcomes.Succeeded, audit.Outcome);
        Assert.Equal(employee.EmployeeId, audit.ActorEmployeeId);
        Assert.Equal(ProfilesAuditCodes.ModuleCode, audit.ModuleCode);
        Assert.Equal(ProfilesAuditCodes.ResourceType, audit.ResourceType);
        Assert.Equal(ProfilesAuditCodes.SnapshotSchemaVersion, audit.SnapshotSchemaVersion);
        Assert.NotEqual(Guid.Empty, audit.CorrelationId);
        AssertExactProfileSnapshots(
            audit.BeforeSnapshot,
            audit.AfterSnapshot,
            beforeBiography: null,
            beforeWorkPhone: null,
            afterBiography: "Updated bio",
            afterWorkPhone: "+15551234567");
    }

    [Fact]
    public async Task Ceo_cross_profile_patch_succeeds_with_exact_audit_and_changes_target_not_ceo()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedEmployeeAsync(
            "CEO Actor",
            Guid.NewGuid().ToString("N"),
            roleId: FoundationReferenceData.Roles.CeoId);
        var target = await SeedEmployeeAsync("CEO Target", Guid.NewGuid().ToString("N"));
        var missingId = Guid.NewGuid();
        var ceoBioBefore = await ReadBiographyAsync(ceo.EmployeeId);
        var ceoPhoneBefore = await ReadWorkPhoneAsync(ceo.EmployeeId);
        var ceoVersionBefore = await ReadRowVersionAsync(ceo.EmployeeId);

        using var ceoClient = factory.WithVerifiedIdentity(Provider, Tenant, ceo.SubjectId).CreateClient();
        var version = await ReadRowVersionAsync(target.EmployeeId);
        var auditCountBefore = await CountAuditsForResourceAsync(target.EmployeeId);

        using var ceoPatch = await ceoClient.PatchAsync(
            $"/api/v1/profiles/{target.EmployeeId}",
            JsonContent.Create(new { professionalBiography = "CEO edit", workPhone = "+15550001111", rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, ceoPatch.StatusCode);

        Assert.Equal("CEO edit", await ReadBiographyAsync(target.EmployeeId));
        Assert.Equal("+15550001111", await ReadWorkPhoneAsync(target.EmployeeId));
        Assert.Equal(ceoBioBefore, await ReadBiographyAsync(ceo.EmployeeId));
        Assert.Equal(ceoPhoneBefore, await ReadWorkPhoneAsync(ceo.EmployeeId));
        Assert.Equal(ceoVersionBefore, await ReadRowVersionAsync(ceo.EmployeeId));

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var audits = await database.SharedAuditEvents
            .Where(item =>
                item.ResourceId == target.EmployeeId &&
                item.ActionCode == ProfilesAuditCodes.ProfileCeoUpdated)
            .ToListAsync(cancellationToken);
        Assert.Equal(auditCountBefore + 1, audits.Count);
        var audit = Assert.Single(
            audits,
            item => item.ActorEmployeeId == ceo.EmployeeId);
        Assert.Equal(SharedAuditOutcomes.Succeeded, audit.Outcome);
        Assert.Equal(ceo.EmployeeId, audit.ActorEmployeeId);
        Assert.Equal(target.EmployeeId, audit.ResourceId);
        Assert.Equal(ProfilesAuditCodes.ModuleCode, audit.ModuleCode);
        Assert.Equal(ProfilesAuditCodes.ResourceType, audit.ResourceType);
        Assert.Equal(ProfilesAuditCodes.SnapshotSchemaVersion, audit.SnapshotSchemaVersion);
        Assert.NotEqual(Guid.Empty, audit.CorrelationId);
        AssertExactProfileSnapshots(
            audit.BeforeSnapshot,
            audit.AfterSnapshot,
            beforeBiography: null,
            beforeWorkPhone: null,
            afterBiography: "CEO edit",
            afterWorkPhone: "+15550001111");

        using var missing = await ceoClient.PatchAsync(
            $"/api/v1/profiles/{missingId}",
            JsonContent.Create(new
            {
                professionalBiography = "Nope",
                rowVersion = Guid.NewGuid(),
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        var inactive = await SeedEmployeeAsync(
            "Inactive Target",
            Guid.NewGuid().ToString("N"),
            status: EmploymentStatus.Deactivated);
        using var inactivePatch = await ceoClient.PatchAsync(
            $"/api/v1/profiles/{inactive.EmployeeId}",
            JsonContent.Create(new
            {
                professionalBiography = "Nope",
                rowVersion = Guid.NewGuid(),
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, inactivePatch.StatusCode);
    }

    [Fact]
    public async Task Non_ceo_cross_edit_is_forbidden_for_existing_and_missing_targets_without_loading_profile()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var nonCeo = await SeedEmployeeAsync("Non CEO", Guid.NewGuid().ToString("N"));
        var existingTarget = await SeedEmployeeAsync("Existing Target", Guid.NewGuid().ToString("N"));
        var missingId = Guid.NewGuid();
        var existingBefore = await ReadProfileStateAsync(existingTarget.EmployeeId);

        await AssertNonCeoDeniedWithoutTargetLoadAsync(
            nonCeo,
            existingTarget.EmployeeId,
            cancellationToken);
        await AssertNonCeoDeniedWithoutTargetLoadAsync(
            nonCeo,
            missingId,
            cancellationToken);

        var existingAfter = await ReadProfileStateAsync(existingTarget.EmployeeId);
        Assert.Equal(existingBefore, existingAfter);
    }

    [Fact]
    public async Task Patch_request_shape_validation_returns_400_for_forbidden_and_malformed_bodies()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("Shape Validator", Guid.NewGuid().ToString("N"));
        var version = await ReadRowVersionAsync(employee.EmployeeId);
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

        await AssertBadRequest(client, "/api/v1/profiles/me", "{}", cancellationToken);
        await AssertBadRequest(client, "/api/v1/profiles/me", $$"""{"rowVersion":"{{version}}"}""", cancellationToken);
        await AssertBadRequest(client, "/api/v1/profiles/me", """{"professionalBiography":"x"}""", cancellationToken);
        await AssertBadRequest(client, "/api/v1/profiles/me", """{"professionalBiography":"x","rowVersion":null}""", cancellationToken);
        await AssertBadRequest(client, "/api/v1/profiles/me", """{"professionalBiography":"x","rowVersion":"not-a-uuid"}""", cancellationToken);
        await AssertBadRequest(client, "/api/v1/profiles/me", """{"professionalBiography":"x","rowVersion":"00000000-0000-0000-0000-000000000000"}""", cancellationToken);
        await AssertBadRequest(
            client,
            "/api/v1/profiles/me",
            $$"""{"professionalBiography":"x","rowVersion":"{{version}}","displayName":"Nope"}""",
            cancellationToken);
        await AssertBadRequest(
            client,
            "/api/v1/profiles/me",
            $$"""{"professionalBiography":"x","rowVersion":"{{version}}","employeeNumber":"E1"}""",
            cancellationToken);
        await AssertBadRequest(
            client,
            "/api/v1/profiles/me",
            $$"""{"professionalBiography":"x","rowVersion":"{{version}}","roles":[]}""",
            cancellationToken);
        await AssertBadRequest(
            client,
            "/api/v1/profiles/me",
            $$"""{"professionalBiography":"a","professionalBiography":"b","rowVersion":"{{version}}"}""",
            cancellationToken);
        await AssertBadRequest(
            client,
            "/api/v1/profiles/me",
            $$"""{"workPhone":"+15551234567","workPhone":"+15557654321","rowVersion":"{{version}}"}""",
            cancellationToken);
        await AssertBadRequest(
            client,
            "/api/v1/profiles/me",
            $$"""{"professionalBiography":"x","rowVersion":"{{version}}","rowVersion":"{{version}}"}""",
            cancellationToken);
        await AssertBadRequest(
            client,
            "/api/v1/profiles/me",
            $$"""{"WorkPhone":"+15551234567","rowVersion":"{{version}}"}""",
            cancellationToken);
    }

    [Fact]
    public async Task Explicit_null_clears_omitted_preserves_and_invalid_values_fail()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("Clear Preserve", Guid.NewGuid().ToString("N"));
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

        var version = await ReadRowVersionAsync(employee.EmployeeId);
        using (var seed = await client.PatchAsync(
                   "/api/v1/profiles/me",
                   JsonContent.Create(new
                   {
                       professionalBiography = "Keep me",
                       workPhone = "+15557654321",
                       rowVersion = version,
                   }),
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, seed.StatusCode);
        }

        version = await ReadRowVersionAsync(employee.EmployeeId);
        using var clearBio = await client.PatchAsync(
            "/api/v1/profiles/me",
            new StringContent(
                $$"""{"professionalBiography":null,"rowVersion":"{{version}}"}""",
                Encoding.UTF8,
                "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, clearBio.StatusCode);
        using var cleared = JsonDocument.Parse(await clearBio.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(JsonValueKind.Null, cleared.RootElement.GetProperty("professionalBiography").ValueKind);
        Assert.Equal("+15557654321", cleared.RootElement.GetProperty("workPhone").GetString());

        version = await ReadRowVersionAsync(employee.EmployeeId);
        using var invalidPhone = await client.PatchAsync(
            "/api/v1/profiles/me",
            JsonContent.Create(new { workPhone = "123", rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPhone.StatusCode);

        using var invalidBio = await client.PatchAsync(
            "/api/v1/profiles/me",
            JsonContent.Create(new { professionalBiography = new string('a', 2001), rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, invalidBio.StatusCode);
    }

    [Fact]
    public async Task No_op_patch_preserves_token_and_writes_no_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("No Op", Guid.NewGuid().ToString("N"));
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        var version = await ReadRowVersionAsync(employee.EmployeeId);
        using (var seed = await client.PatchAsync(
                   "/api/v1/profiles/me",
                   JsonContent.Create(new { professionalBiography = "Same", rowVersion = version }),
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, seed.StatusCode);
        }

        version = await ReadRowVersionAsync(employee.EmployeeId);
        var updatedAt = await ReadUpdatedAtAsync(employee.EmployeeId);
        var auditCount = await CountAuditsForResourceAsync(employee.EmployeeId);

        using var noOp = await client.PatchAsync(
            "/api/v1/profiles/me",
            JsonContent.Create(new { professionalBiography = "Same", rowVersion = version }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, noOp.StatusCode);
        using var body = JsonDocument.Parse(await noOp.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(version, body.RootElement.GetProperty("rowVersion").GetGuid());
        Assert.Equal(updatedAt, await ReadUpdatedAtAsync(employee.EmployeeId));
        Assert.Equal(auditCount, await CountAuditsForResourceAsync(employee.EmployeeId));
    }

    [Fact]
    public async Task Stale_token_with_value_equivalent_body_returns_409_not_noop()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("Stale Equivalent", Guid.NewGuid().ToString("N"));
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        var stale = await ReadRowVersionAsync(employee.EmployeeId);

        using (var first = await client.PatchAsync(
                   "/api/v1/profiles/me",
                   JsonContent.Create(new { professionalBiography = "Stable value", workPhone = "+15559876543", rowVersion = stale }),
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        var currentState = await ReadProfileStateAsync(employee.EmployeeId);
        var auditCount = await CountAuditsForResourceAsync(employee.EmployeeId);

        // Body normalizes to the already-stored values; concurrency must still win over no-op.
        using var staleEquivalent = await client.PatchAsync(
            "/api/v1/profiles/me",
            JsonContent.Create(new
            {
                professionalBiography = "  Stable value  ",
                workPhone = "+15559876543",
                rowVersion = stale,
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleEquivalent.StatusCode);
        Assert.Equal(currentState, await ReadProfileStateAsync(employee.EmployeeId));
        Assert.Equal(auditCount, await CountAuditsForResourceAsync(employee.EmployeeId));
    }

    [Fact]
    public async Task Stale_and_competing_updates_return_409_without_extra_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("Conflict", Guid.NewGuid().ToString("N"));
        using var client = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        var stale = await ReadRowVersionAsync(employee.EmployeeId);

        using (var first = await client.PatchAsync(
                   "/api/v1/profiles/me",
                   JsonContent.Create(new { professionalBiography = "Winner", rowVersion = stale }),
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        }

        var auditCount = await CountAuditsForResourceAsync(employee.EmployeeId);
        using var staleResponse = await client.PatchAsync(
            "/api/v1/profiles/me",
            JsonContent.Create(new { professionalBiography = "Loser", rowVersion = stale }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, staleResponse.StatusCode);
        Assert.Equal(auditCount, await CountAuditsForResourceAsync(employee.EmployeeId));
        Assert.Equal("Winner", await ReadBiographyAsync(employee.EmployeeId));

        var current = await ReadRowVersionAsync(employee.EmployeeId);
        using var firstClient = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        using var secondClient = factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();
        var firstTask = firstClient.PatchAsync(
            "/api/v1/profiles/me",
            JsonContent.Create(new { professionalBiography = "Race A", rowVersion = current }),
            cancellationToken);
        var secondTask = secondClient.PatchAsync(
            "/api/v1/profiles/me",
            JsonContent.Create(new { professionalBiography = "Race B", rowVersion = current }),
            cancellationToken);
        var responses = await Task.WhenAll(firstTask, secondTask);
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Contains(responses, response => response.StatusCode == HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Health_endpoints_remain_available()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live", cancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready", cancellationToken)).StatusCode);
    }

    private static void AssertAllowlistedDirectoryPayload(JsonElement element)
    {
        Assert.True(element.TryGetProperty("employeeId", out _));
        Assert.True(element.TryGetProperty("displayName", out _));
        Assert.True(element.TryGetProperty("workEmail", out _));
        Assert.False(element.TryGetProperty("employeeNumber", out _));
        Assert.False(element.TryGetProperty("roles", out _));
        Assert.False(element.TryGetProperty("employmentStatus", out _));
    }

    /// <summary>
    /// Exact snapshot contract: JSON object with precisely professional_biography and work_phone (no extra keys).
    /// Empty {} fails. Values must match pre/post mutation state including JSON null.
    /// </summary>
    private static void AssertExactProfileSnapshots(
        string? beforeSnapshot,
        string? afterSnapshot,
        string? beforeBiography,
        string? beforeWorkPhone,
        string? afterBiography,
        string? afterWorkPhone)
    {
        AssertProfileFieldSnapshot(beforeSnapshot, beforeBiography, beforeWorkPhone);
        AssertProfileFieldSnapshot(afterSnapshot, afterBiography, afterWorkPhone);
    }

    private static void AssertProfileFieldSnapshot(string? snapshot, string? biography, string? workPhone)
    {
        Assert.False(string.IsNullOrWhiteSpace(snapshot));
        using var document = JsonDocument.Parse(snapshot!);
        Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);

        var properties = document.RootElement.EnumerateObject().ToArray();
        Assert.Equal(2, properties.Length);
        Assert.Equal(
            ["professional_biography", "work_phone"],
            properties.Select(property => property.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain(properties, property => property.Name is not ("professional_biography" or "work_phone"));

        var deserialized = JsonSerializer.Deserialize<ProfileFieldSnapshotContract>(
            snapshot!,
            new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower });
        Assert.NotNull(deserialized);
        Assert.Equal(biography, deserialized!.ProfessionalBiography);
        Assert.Equal(workPhone, deserialized.WorkPhone);

        AssertJsonStringOrNull(document.RootElement.GetProperty("professional_biography"), biography);
        AssertJsonStringOrNull(document.RootElement.GetProperty("work_phone"), workPhone);
    }

    private static void AssertJsonStringOrNull(JsonElement element, string? expected)
    {
        if (expected is null)
        {
            Assert.Equal(JsonValueKind.Null, element.ValueKind);
            return;
        }

        Assert.Equal(JsonValueKind.String, element.ValueKind);
        Assert.Equal(expected, element.GetString());
    }

    private static async Task AssertBadRequest(HttpClient client, string path, string json, CancellationToken cancellationToken)
    {
        using var response = await client.PatchAsync(
            path,
            new StringContent(json, Encoding.UTF8, "application/json"),
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private async Task AssertNonCeoDeniedWithoutTargetLoadAsync(
        SeededEmployee nonCeo,
        Guid opaqueTargetId,
        CancellationToken cancellationToken)
    {
        var deniedCountBefore = await CountDeniedAsync(nonCeo.EmployeeId);
        var (host, recorder) = factory.WithVerifiedIdentityAndUpdateRecorder(Provider, Tenant, nonCeo.SubjectId);
        await using (host)
        {
            using var client = host.CreateClient();
            using var denied = await client.PatchAsync(
                $"/api/v1/profiles/{opaqueTargetId}",
                JsonContent.Create(new
                {
                    professionalBiography = "Forbidden",
                    rowVersion = Guid.NewGuid(),
                }),
                cancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            // Observability beyond status: Denied path recorded once; mutators that load/update were never entered.
            Assert.Equal(0, recorder.TargetMutatingCalls);
            Assert.Equal(1, recorder.DeniedCalls);
        }

        Assert.Equal(deniedCountBefore + 1, await CountDeniedAsync(nonCeo.EmployeeId));

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var deniedEvent = await database.SharedAuditEvents
            .Where(item =>
                item.ActorEmployeeId == nonCeo.EmployeeId &&
                item.ActionCode == ProfilesAuditCodes.ProfileUpdateDenied &&
                item.ResourceId == opaqueTargetId)
            .OrderByDescending(item => item.OccurredAt)
            .FirstAsync(cancellationToken);
        Assert.Equal(SharedAuditOutcomes.Denied, deniedEvent.Outcome);
        Assert.Equal(ProfilesAuditCodes.ModuleCode, deniedEvent.ModuleCode);
        Assert.Equal(ProfilesAuditCodes.ResourceType, deniedEvent.ResourceType);
        Assert.Equal(opaqueTargetId, deniedEvent.ResourceId);
        Assert.Null(deniedEvent.BeforeSnapshot);
        Assert.Null(deniedEvent.AfterSnapshot);
        Assert.Null(deniedEvent.SnapshotSchemaVersion);
    }

    private async Task<SeededEmployee> SeedEmployeeAsync(
        string displayName,
        string subjectId,
        EmploymentStatus status = EmploymentStatus.Active,
        Guid? departmentId = null,
        Guid? roleId = null,
        string? jobTitle = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var provisioning = scope.ServiceProvider.GetRequiredService<IEmployeeProfileProvisioningService>();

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

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = roleId.Value,
                ScopeDepartmentId = null,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        if (jobTitle is not null)
        {
            database.EmployeeJobAssignments.Add(new EmployeeJobAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                JobTitle = jobTitle,
                StartedAt = DateTimeOffset.UtcNow,
                ChangeReason = "Test",
                AssignedByEmployeeId = employee.Id,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await provisioning.ProvisionEmptyProfileAsync(employee.Id, TestContext.Current.CancellationToken);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return new SeededEmployee(employee.Id, subjectId);
    }

    private async Task<Guid> ReadRowVersionAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.EmployeeProfiles
            .Where(profile => profile.EmployeeId == employeeId)
            .Select(profile => profile.RowVersion)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<DateTimeOffset> ReadUpdatedAtAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.EmployeeProfiles
            .Where(profile => profile.EmployeeId == employeeId)
            .Select(profile => profile.UpdatedAt)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string?> ReadBiographyAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.EmployeeProfiles
            .Where(profile => profile.EmployeeId == employeeId)
            .Select(profile => profile.ProfessionalBiography)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<string?> ReadWorkPhoneAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.EmployeeProfiles
            .Where(profile => profile.EmployeeId == employeeId)
            .Select(profile => profile.WorkPhone)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<(string? Biography, string? WorkPhone, DateTimeOffset UpdatedAt, Guid RowVersion)> ReadProfileStateAsync(
        Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var profile = await database.EmployeeProfiles
            .AsNoTracking()
            .SingleAsync(item => item.EmployeeId == employeeId, TestContext.Current.CancellationToken);
        return (profile.ProfessionalBiography, profile.WorkPhone, profile.UpdatedAt, profile.RowVersion);
    }

    private async Task<int> CountAuditsForResourceAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.SharedAuditEvents.CountAsync(
            item => item.ResourceId == employeeId,
            TestContext.Current.CancellationToken);
    }

    private async Task<int> CountDeniedAsync(Guid actorEmployeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.SharedAuditEvents.CountAsync(
            item =>
                item.ActorEmployeeId == actorEmployeeId &&
                item.ActionCode == ProfilesAuditCodes.ProfileUpdateDenied,
            TestContext.Current.CancellationToken);
    }

    private sealed record SeededEmployee(Guid EmployeeId, string SubjectId);

    private sealed record ProfileFieldSnapshotContract(string? ProfessionalBiography, string? WorkPhone);
}
