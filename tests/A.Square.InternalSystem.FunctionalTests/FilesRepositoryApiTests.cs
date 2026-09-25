using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.PostgreSqlIntegrationTests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(HostCollection.Name)]
public sealed class FilesRepositoryApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string Provider = "test-provider";
    private const string Tenant = "test-tenant";

    [Fact]
    public async Task Anonymous_and_inactive_callers_are_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/files", cancellationToken)).StatusCode);

        using var malformedUpload = new MultipartFormDataContent();
        malformedUpload.Add(new ByteArrayContent("%PDF-1.4\n"u8.ToArray()), "file", "x.pdf");
        malformedUpload.Add(new StringContent("nope"), "visibility");
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.PostAsync("/api/v1/files", malformedUpload, cancellationToken)).StatusCode);

        var inactive = await SeedEmployeeAsync("Inactive Files Caller", EmploymentStatus.Deactivated);
        using var inactiveClient = Client(inactive);
        Assert.Equal(HttpStatusCode.Forbidden, (await inactiveClient.GetAsync("/api/v1/files", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (await inactiveClient.PostAsync("/api/v1/files", BuildPdfUpload("inactive.pdf"), cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Active_employee_upload_list_detail_versions_download_and_peer_reads_succeed()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Files Uploader");
        var peer = await SeedEmployeeAsync("Files Peer Reader");
        using var ownerClient = Client(owner);

        using var uploadContent = BuildPdfUpload("policy.pdf", displayName: "Secret Display Name");
        using var uploadResponse = await ownerClient.PostAsync("/api/v1/files", uploadContent, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, uploadResponse.StatusCode);
        Assert.StartsWith("/api/v1/files/", uploadResponse.Headers.Location?.OriginalString, StringComparison.Ordinal);

        var created = await uploadResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        var fileId = created.GetProperty("id").GetGuid();
        Assert.Equal(fileId.ToString(), uploadResponse.Headers.Location!.OriginalString.Split('/').Last());

        using var peerClient = Client(peer);
        Assert.Equal(HttpStatusCode.OK, (await peerClient.GetAsync("/api/v1/files", cancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await peerClient.GetAsync($"/api/v1/files/{fileId}", cancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await peerClient.GetAsync($"/api/v1/files/{fileId}/versions", cancellationToken)).StatusCode);
        using var download = await peerClient.GetAsync($"/api/v1/files/{fileId}/download", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("no-store", download.Headers.CacheControl?.ToString());
        Assert.True(download.Content.Headers.ContentLength > 0);
        Assert.Equal("application/pdf", download.Content.Headers.ContentType?.MediaType);
        Assert.Contains(
            "policy.pdf",
            download.Content.Headers.ContentDisposition?.FileNameStar
                ?? download.Content.Headers.ContentDisposition?.FileName
                ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
        var downloadedBytes = await download.Content.ReadAsByteArrayAsync(cancellationToken);
        Assert.True(downloadedBytes.Length > 0);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(downloadedBytes.AsSpan(0, Math.Min(4, downloadedBytes.Length))));
    }

    [Fact]
    public async Task Visible_non_owner_mutation_is_403_before_malformed_body_with_exactly_one_denial_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Manage Owner");
        var other = await SeedEmployeeAsync("Manage Intruder");
        using var ownerClient = Client(owner);
        var file = await UploadAsync(ownerClient, "owned.pdf", cancellationToken);

        using var otherClient = Client(other);
        var deniedBefore = await CountSharedAuditsAsync(other.EmployeeId, FilesRepositoryAuditCodes.FileManageDenied);
        using var forbidden = await otherClient.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/files/{file.Id}")
            {
                Content = new StringContent(
                    """{"rowVersion":"not-a-uuid","displayName":"x","unknown":true}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(
            deniedBefore + 1,
            await CountSharedAuditsAsync(other.EmployeeId, FilesRepositoryAuditCodes.FileManageDenied));
    }

    [Fact]
    public async Task Hidden_archived_probe_is_404_without_denial_audit()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Archive Owner");
        var other = await SeedEmployeeAsync("Archive Outsider");
        using var ownerClient = Client(owner);
        var file = await UploadAsync(ownerClient, "archive-me.pdf", cancellationToken);
        file = await ArchiveAsync(ownerClient, file, cancellationToken);

        using var otherClient = Client(other);
        var deniedBefore = await CountSharedAuditsAsync(other.EmployeeId, FilesRepositoryAuditCodes.FileManageDenied);
        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync($"/api/v1/files/{file.Id}", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await otherClient.GetAsync($"/api/v1/files/{file.Id}/versions", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await otherClient.GetAsync($"/api/v1/files/{file.Id}/download", cancellationToken)).StatusCode);
        using var mutate = await otherClient.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/files/{file.Id}")
            {
                Content = new StringContent(
                    """{"rowVersion":"00000000-0000-0000-0000-000000000001","displayName":"x"}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, mutate.StatusCode);
        Assert.Equal(
            deniedBefore,
            await CountSharedAuditsAsync(other.EmployeeId, FilesRepositoryAuditCodes.FileManageDenied));
    }

    [Fact]
    public async Task Owner_and_ceo_can_manage_metadata_replace_archive_restore_and_downloads()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Lifecycle Owner");
        var ceo = await SeedEmployeeAsync("Lifecycle CEO", roleId: FoundationReferenceData.Roles.CeoId);
        using var ownerClient = Client(owner);
        var file = await UploadAsync(ownerClient, "v1.pdf", cancellationToken);
        var version1 = file.CurrentVersionId;

        using var patch = await ownerClient.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/files/{file.Id}")
            {
                Content = new StringContent(
                    $$"""{"rowVersion":"{{file.RowVersion}}","displayName":"Renamed","description":"Updated"}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, patch.StatusCode);
        file = await ReadFileAsync(patch, cancellationToken);
        Assert.Equal("Renamed", file.DisplayName);

        using var replaceContent = BuildPdfUpload("v2.pdf");
        replaceContent.Add(new StringContent(file.RowVersion.ToString()), "rowVersion");
        using var replace = await ownerClient.PostAsync($"/api/v1/files/{file.Id}/replace", replaceContent, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, replace.StatusCode);
        file = await ReadFileAsync(replace, cancellationToken);
        Assert.NotEqual(version1, file.CurrentVersionId);

        using var historicalDownload = await ownerClient.GetAsync(
            $"/api/v1/files/{file.Id}/download?versionId={version1}",
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, historicalDownload.StatusCode);
        Assert.Equal("no-store", historicalDownload.Headers.CacheControl?.ToString());
        Assert.Equal("application/pdf", historicalDownload.Content.Headers.ContentType?.MediaType);
        Assert.Contains(
            "v1.pdf",
            historicalDownload.Content.Headers.ContentDisposition?.FileNameStar
                ?? historicalDownload.Content.Headers.ContentDisposition?.FileName
                ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
        var historicalBytes = await historicalDownload.Content.ReadAsByteArrayAsync(cancellationToken);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(historicalBytes.AsSpan(0, Math.Min(4, historicalBytes.Length))));

        using var currentDownload = await ownerClient.GetAsync($"/api/v1/files/{file.Id}/download", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, currentDownload.StatusCode);
        Assert.Equal("no-store", currentDownload.Headers.CacheControl?.ToString());
        Assert.Equal("application/pdf", currentDownload.Content.Headers.ContentType?.MediaType);
        Assert.Contains(
            "v2.pdf",
            currentDownload.Content.Headers.ContentDisposition?.FileNameStar
                ?? currentDownload.Content.Headers.ContentDisposition?.FileName
                ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
        var currentBytes = await currentDownload.Content.ReadAsByteArrayAsync(cancellationToken);
        Assert.StartsWith("%PDF", Encoding.ASCII.GetString(currentBytes.AsSpan(0, Math.Min(4, currentBytes.Length))));

        using var ceoClient = Client(ceo);
        file = await ArchiveAsync(ceoClient, file, cancellationToken);
        Assert.True(file.IsArchived);
        var archivedAudit = await CountSharedAuditsAsync(ceo.EmployeeId, FilesRepositoryAuditCodes.FileArchived);
        file = await ArchiveAsync(ceoClient, file, cancellationToken);
        Assert.Equal(archivedAudit, await CountSharedAuditsAsync(ceo.EmployeeId, FilesRepositoryAuditCodes.FileArchived));

        file = await RestoreAsync(ceoClient, file, cancellationToken);
        Assert.False(file.IsArchived);
        var restoredAudit = await CountSharedAuditsAsync(ceo.EmployeeId, FilesRepositoryAuditCodes.FileRestored);
        file = await RestoreAsync(ceoClient, file, cancellationToken);
        Assert.Equal(restoredAudit, await CountSharedAuditsAsync(ceo.EmployeeId, FilesRepositoryAuditCodes.FileRestored));
    }

    [Fact]
    public async Task Strict_json_multipart_allowlists_and_disallowed_content_are_rejected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Validation Owner");
        using var client = Client(owner);
        var file = await UploadAsync(client, "valid.pdf", cancellationToken);

        using var unknownJson = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/files/{file.Id}")
            {
                Content = new StringContent(
                    $$"""{"rowVersion":"{{file.RowVersion}}","displayName":"x","visibility":"Everyone"}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, unknownJson.StatusCode);

        using var unknownForm = new MultipartFormDataContent();
        unknownForm.Add(new ByteArrayContent("%PDF-1.4\n"u8.ToArray()), "file", "x.pdf");
        unknownForm.Add(new StringContent("nope"), "visibility");
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsync("/api/v1/files", unknownForm, cancellationToken)).StatusCode);

        using var duplicateFile = new MultipartFormDataContent();
        duplicateFile.Add(new ByteArrayContent("%PDF-1.4\n"u8.ToArray()), "file", "a.pdf");
        duplicateFile.Add(new ByteArrayContent("%PDF-1.4\n"u8.ToArray()), "file", "b.pdf");
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsync("/api/v1/files", duplicateFile, cancellationToken)).StatusCode);

        using var duplicateDisplayName = new MultipartFormDataContent();
        duplicateDisplayName.Add(new ByteArrayContent("%PDF-1.4\n"u8.ToArray()), "file", "c.pdf");
        duplicateDisplayName.Add(new StringContent("one"), "displayName");
        duplicateDisplayName.Add(new StringContent("two"), "displayName");
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsync("/api/v1/files", duplicateDisplayName, cancellationToken)).StatusCode);

        using var uploadWithRowVersion = new MultipartFormDataContent();
        uploadWithRowVersion.Add(new ByteArrayContent("%PDF-1.4\n"u8.ToArray()), "file", "d.pdf");
        uploadWithRowVersion.Add(new StringContent(Guid.NewGuid().ToString("D")), "rowVersion");
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await client.PostAsync("/api/v1/files", uploadWithRowVersion, cancellationToken)).StatusCode);

        using var exe = BuildUpload("malware.exe", "application/octet-stream", "MZ"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/files", exe, cancellationToken)).StatusCode);

        using var badMagic = BuildUpload("notes.pdf", "application/pdf", "not-pdf"u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/api/v1/files", badMagic, cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Concurrent_replace_with_same_row_version_yields_one_success_one_conflict_without_orphan_storage()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Concurrent Replace Owner");
        using var client = Client(owner);
        var file = await UploadAsync(client, "race.pdf", cancellationToken);
        var sharedToken = file.RowVersion;

        using var firstReplace = BuildReplace(sharedToken, "first.pdf", "%PDF-1.4\nfirst\n"u8.ToArray());
        using var secondReplace = BuildReplace(sharedToken, "second.pdf", "%PDF-1.4\nsecond\n"u8.ToArray());
        var firstTask = client.PostAsync($"/api/v1/files/{file.Id}/replace", firstReplace, cancellationToken);
        var secondTask = client.PostAsync($"/api/v1/files/{file.Id}/replace", secondReplace, cancellationToken);
        await Task.WhenAll(firstTask, secondTask);

        using var firstResponse = await firstTask;
        using var secondResponse = await secondTask;
        var statuses = new[] { firstResponse.StatusCode, secondResponse.StatusCode };
        Assert.Contains(HttpStatusCode.OK, statuses);
        Assert.Contains(HttpStatusCode.Conflict, statuses);

        Assert.Equal(1, await CountSharedAuditsAsync(owner.EmployeeId, FilesRepositoryAuditCodes.FileReplaced));

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var versions = await database.RepositoryFileVersions
            .Where(item => item.RepositoryFileId == file.Id)
            .OrderBy(item => item.VersionNumber)
            .ToListAsync(cancellationToken);
        Assert.Equal(2, versions.Count);
        Assert.Equal(new[] { 1, 2 }, versions.Select(item => item.VersionNumber).ToArray());

        var storedIds = versions.Select(item => item.StoredFileObjectId).ToArray();
        Assert.Equal(2, storedIds.Distinct().Count());
        Assert.Equal(
            2,
            await database.StoredFileObjects.CountAsync(item => storedIds.Contains(item.Id), cancellationToken));

        var logical = await database.RepositoryFiles.SingleAsync(item => item.Id == file.Id, cancellationToken);
        Assert.Equal(versions[^1].Id, logical.CurrentVersionId);

        var objectStore = scope.ServiceProvider.GetRequiredService<IFileObjectStore>();
        foreach (var version in versions)
        {
            var stored = await database.StoredFileObjects.SingleAsync(item => item.Id == version.StoredFileObjectId, cancellationToken);
            Assert.True(await objectStore.ExistsAsync(stored.BlobContainer, stored.BlobKey, cancellationToken));
        }
    }

    [Fact]
    public async Task Exact_token_succeeds_and_stale_token_returns_409()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Concurrency Owner");
        using var client = Client(owner);
        var file = await UploadAsync(client, "token.pdf", cancellationToken);
        var stale = file.RowVersion;

        using var first = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/files/{file.Id}")
            {
                Content = new StringContent(
                    $$"""{"rowVersion":"{{file.RowVersion}}","displayName":"First"}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        file = await ReadFileAsync(first, cancellationToken);

        using var conflict = await client.SendAsync(
            new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/files/{file.Id}")
            {
                Content = new StringContent(
                    $$"""{"rowVersion":"{{stale}}","displayName":"Stale"}""",
                    Encoding.UTF8,
                    "application/json"),
            },
            cancellationToken);
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        Assert.Equal(1, await CountSharedAuditsAsync(owner.EmployeeId, FilesRepositoryAuditCodes.FileMetadataUpdated));
    }

    [Fact]
    public async Task Default_list_hides_archived_includeArchived_and_pagination_boundaries()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("List Owner");
        var other = await SeedEmployeeAsync("List Other");
        using var ownerClient = Client(owner);
        var active = await UploadAsync(ownerClient, "active.pdf", cancellationToken);
        var archived = await UploadAsync(ownerClient, "archived.pdf", cancellationToken);
        archived = await ArchiveAsync(ownerClient, archived, cancellationToken);

        using var defaultList = await ownerClient.GetAsync("/api/v1/files?page=1&pageSize=100", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, defaultList.StatusCode);
        var defaultBody = await defaultList.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.DoesNotContain(
            defaultBody.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == archived.Id);
        Assert.Contains(
            defaultBody.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == active.Id);

        using var included = await ownerClient.GetAsync("/api/v1/files?includeArchived=true&pageSize=100", cancellationToken);
        var includedBody = await included.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Contains(
            includedBody.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == archived.Id);

        using var otherClient = Client(other);
        using var otherIncluded = await otherClient.GetAsync("/api/v1/files?includeArchived=true&pageSize=100", cancellationToken);
        var otherBody = await otherIncluded.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.DoesNotContain(
            otherBody.GetProperty("items").EnumerateArray(),
            item => item.GetProperty("id").GetGuid() == archived.Id);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ownerClient.GetAsync("/api/v1/files?page=0", cancellationToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await ownerClient.GetAsync("/api/v1/files?pageSize=101", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Scanner_unavailable_and_not_clean_reject_upload()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await SeedEmployeeAsync("Scanner Employee");

        using (var unavailableClient = ClientWithScanner(employee, new FixedVerdictScanner(FileScanVerdict.Failed)))
        using (var upload = BuildPdfUpload("blocked.pdf"))
        {
            Assert.Equal(
                HttpStatusCode.ServiceUnavailable,
                (await unavailableClient.PostAsync("/api/v1/files", upload, cancellationToken)).StatusCode);
        }

        using (var maliciousClient = ClientWithScanner(employee, new FixedVerdictScanner(FileScanVerdict.Malicious)))
        using (var upload = BuildPdfUpload("infected.pdf"))
        {
            Assert.Equal(
                HttpStatusCode.UnprocessableEntity,
                (await maliciousClient.PostAsync("/api/v1/files", upload, cancellationToken)).StatusCode);
        }
    }

    [Fact]
    public async Task Storage_missing_writes_not_found_access_audit_and_blind_probe_does_not()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Storage Owner");
        using var client = Client(owner);
        var file = await UploadAsync(client, "missing.pdf", cancellationToken);

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var stored = await (
                from version in database.RepositoryFileVersions
                join obj in database.StoredFileObjects on version.StoredFileObjectId equals obj.Id
                where version.Id == file.CurrentVersionId
                select obj).SingleAsync(cancellationToken);
            var path = Path.Combine(
                factory.FileStorageRootPath,
                stored.BlobContainer,
                stored.BlobKey.Replace('/', Path.DirectorySeparatorChar));
            File.Delete(path);
        }

        var accessBefore = await CountAccessAuditsAsync(owner.EmployeeId, FileAccessAuditOutcomes.NotFound);
        using var missing = await client.GetAsync($"/api/v1/files/{file.Id}/download", cancellationToken);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, missing.StatusCode);
        Assert.Equal(accessBefore + 1, await CountAccessAuditsAsync(owner.EmployeeId, FileAccessAuditOutcomes.NotFound));

        var probeBefore = await CountAccessAuditsAsync(owner.EmployeeId, FileAccessAuditOutcomes.Denied);
        var totalBefore = await CountAllAccessAuditsAsync(owner.EmployeeId);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/files/{Guid.NewGuid()}/download", cancellationToken)).StatusCode);
        Assert.Equal(probeBefore, await CountAccessAuditsAsync(owner.EmployeeId, FileAccessAuditOutcomes.Denied));
        Assert.Equal(totalBefore, await CountAllAccessAuditsAsync(owner.EmployeeId));
    }

    [Fact]
    public async Task Shared_audit_snapshots_exclude_sensitive_values_and_success_audits_are_not_duplicated_on_noop()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Audit Owner");
        using var client = Client(owner);
        using var upload = BuildPdfUpload("secret-name.pdf", displayName: "Secret Display Name", description: "Secret Description");
        using var createdResponse = await client.PostAsync("/api/v1/files", upload, cancellationToken);
        var file = await ReadFileAsync(createdResponse, cancellationToken);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var snapshots = await database.SharedAuditEvents
            .Where(item =>
                item.ActorEmployeeId == owner.EmployeeId &&
                item.ModuleCode == FilesRepositoryAuditCodes.ModuleCode &&
                item.ResourceId == file.Id)
            .Select(item => item.AfterSnapshot)
            .ToListAsync(cancellationToken);
        Assert.NotEmpty(snapshots);
        Assert.All(snapshots, snapshot =>
        {
            Assert.DoesNotContain("Secret Display Name", snapshot ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("Secret Description", snapshot ?? string.Empty, StringComparison.Ordinal);
            Assert.DoesNotContain("secret-name.pdf", snapshot ?? string.Empty, StringComparison.Ordinal);
        });

        var archivedCount = await CountSharedAuditsAsync(owner.EmployeeId, FilesRepositoryAuditCodes.FileArchived);
        file = await ArchiveAsync(client, file, cancellationToken);
        file = await ArchiveAsync(client, file, cancellationToken);
        Assert.Equal(archivedCount + 1, await CountSharedAuditsAsync(owner.EmployeeId, FilesRepositoryAuditCodes.FileArchived));
    }

    private const string EicarText = "X5O!P%@AP[4\\PZX54(P^)7CC)7}$EICAR-STANDARD-ANTIVIRUS-TEST-FILE!$H+H*";

    /// <summary>D-034 / F6: the file pipeline must work with Production configuration, not only Development adapters.</summary>
    [Fact]
    public async Task Production_host_accepts_a_multipart_upload_end_to_end_through_the_local_store_and_clamav()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var clamd = new FakeClamdServer();
        var owner = await SeedEmployeeAsync("Production Uploader");
        using var production = ProductionFactory(owner, clamd.Port);
        Assert.Equal(
            "Production",
            production.Services.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>().EnvironmentName);
        using var client = production.CreateClient();
        var pdfBytes = "%PDF-1.4\n1 0 obj\n<<>>\nendobj\n"u8.ToArray();

        using var upload = BuildUpload("production.pdf", "application/pdf", pdfBytes);
        using var response = await client.PostAsync("/api/v1/files", upload, cancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var file = await ReadFileAsync(response, cancellationToken);
        Assert.Equal(pdfBytes, Assert.Single(clamd.ReceivedStreams));

        await using var scope = production.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var stored = await (
            from version in database.RepositoryFileVersions
            join obj in database.StoredFileObjects on version.StoredFileObjectId equals obj.Id
            where version.RepositoryFileId == file.Id
            select obj).SingleAsync(cancellationToken);
        Assert.Equal("Clean", stored.ScanStatus);
        Assert.True(File.Exists(Path.Combine(
            factory.FileStorageRootPath,
            stored.BlobContainer,
            stored.BlobKey.Replace('/', Path.DirectorySeparatorChar))));

        using var download = await client.GetAsync($"/api/v1/files/{file.Id}/download", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(pdfBytes, await download.Content.ReadAsByteArrayAsync(cancellationToken));
    }

    [Fact]
    public async Task Production_host_rejects_the_eicar_test_file_as_malicious_and_stores_nothing()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var clamd = new FakeClamdServer();
        var owner = await SeedEmployeeAsync("Production Eicar Uploader");
        using var production = ProductionFactory(owner, clamd.Port);
        using var client = production.CreateClient();

        // The shared scanner reports the EICAR test string as Malicious (the single scan-status vocabulary).
        var scanner = production.Services.GetRequiredService<IFileScanner>();
        Assert.IsType<ClamAvFileScanner>(scanner);
        Assert.Equal(
            FileScanVerdict.Malicious,
            await scanner.ScanAsync(new MemoryStream(Encoding.ASCII.GetBytes(EicarText)), "eicar.txt", cancellationToken));

        int StoredObjectCount()
        {
            using var scope = production.Services.CreateScope();
            return scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>().StoredFileObjects.Count();
        }

        var objectsBefore = StoredObjectCount();
        var filesBefore = Directory.Exists(factory.FileStorageRootPath)
            ? Directory.GetFiles(factory.FileStorageRootPath, "*", SearchOption.AllDirectories).Length
            : 0;

        using var upload = BuildUpload(
            "eicar.pdf",
            "application/pdf",
            Encoding.ASCII.GetBytes("%PDF-1.4\n" + EicarText));
        using var response = await client.PostAsync("/api/v1/files", upload, cancellationToken);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(objectsBefore, StoredObjectCount());
        Assert.Equal(
            filesBefore,
            Directory.Exists(factory.FileStorageRootPath)
                ? Directory.GetFiles(factory.FileStorageRootPath, "*", SearchOption.AllDirectories).Length
                : 0);
    }

    /// <summary>Opt-in: the same Production pipeline against a real clamd (<c>CLAMD_HOST</c>, e.g. docker-compose.clamav.yml).</summary>
    [Fact]
    public async Task Production_host_uploads_and_rejects_eicar_through_a_real_clamd()
    {
        var host = Environment.GetEnvironmentVariable("CLAMD_HOST");
        if (string.IsNullOrWhiteSpace(host))
        {
            Assert.Skip("CLAMD_HOST is not set; real ClamAV was not exercised.");
        }

        var cancellationToken = TestContext.Current.CancellationToken;
        var port = int.TryParse(Environment.GetEnvironmentVariable("CLAMD_PORT"), out var parsed) ? parsed : 3310;
        var owner = await SeedEmployeeAsync("Production Real Clamd Uploader");
        using var production = ProductionFactory(owner, port, host);
        using var client = production.CreateClient();

        using var clean = BuildPdfUpload("real-clean.pdf");
        using var cleanResponse = await client.PostAsync("/api/v1/files", clean, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, cleanResponse.StatusCode);

        // A real clamd only flags the EICAR test file when it is the whole file, so upload it as plain text.
        using var eicar = BuildUpload("real-eicar.txt", "text/plain", Encoding.ASCII.GetBytes(EicarText));
        using var eicarResponse = await client.PostAsync("/api/v1/files", eicar, cancellationToken);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, eicarResponse.StatusCode);
    }

    [Fact]
    public async Task Production_host_reports_unavailable_when_clamd_cannot_be_reached()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var owner = await SeedEmployeeAsync("Production Outage Uploader");
        using var production = ProductionFactory(owner, FakeClamdServer.UnusedPort());
        using var client = production.CreateClient();

        using var upload = BuildPdfUpload("outage.pdf");
        using var response = await client.PostAsync("/api/v1/files", upload, cancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    private HttpClient Client(SeededEmployee employee) =>
        factory.WithVerifiedIdentity(Provider, Tenant, employee.SubjectId).CreateClient();

    private HttpClient ClientWithScanner(SeededEmployee employee, IFileScanner scanner) =>
        factory.WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IExternalRequestIdentityAccessor>();
                services.AddSingleton<IExternalRequestIdentityAccessor>(
                    new VerifiedExternalRequestIdentityAccessor(Provider, Tenant, employee.SubjectId));
                services.RemoveAll<IFileScanner>();
                services.AddSingleton(scanner);
            })).CreateClient();

    private WebApplicationFactory<Program> ProductionFactory(SeededEmployee employee, int clamdPort, string host = "127.0.0.1") =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("FileStorage:Scanner:Provider", "ClamAv");
            builder.UseSetting("FileStorage:Scanner:Host", host);
            builder.UseSetting("FileStorage:Scanner:Port", clamdPort.ToString());
            builder.UseSetting("FileStorage:Scanner:TimeoutSeconds", "30");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IExternalRequestIdentityAccessor>();
                services.AddSingleton<IExternalRequestIdentityAccessor>(
                    new VerifiedExternalRequestIdentityAccessor(Provider, Tenant, employee.SubjectId));
            });
        });

    private static MultipartFormDataContent BuildReplace(Guid rowVersion, string fileName, byte[] bytes)
    {
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        content.Add(fileContent, "file", fileName);
        content.Add(new StringContent(rowVersion.ToString("D")), "rowVersion");
        return content;
    }

    private static MultipartFormDataContent BuildPdfUpload(
        string fileName,
        string? displayName = null,
        string? description = null) =>
        BuildUpload(fileName, "application/pdf", "%PDF-1.4\n1 0 obj\n<<>>\nendobj\n"u8.ToArray(), displayName, description);

    private static MultipartFormDataContent BuildUpload(
        string fileName,
        string contentType,
        byte[] bytes,
        string? displayName = null,
        string? description = null)
    {
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        content.Add(fileContent, "file", fileName);
        if (displayName is not null)
        {
            content.Add(new StringContent(displayName), "displayName");
        }

        if (description is not null)
        {
            content.Add(new StringContent(description), "description");
        }

        return content;
    }

    private static async Task<FileResponse> UploadAsync(
        HttpClient client,
        string fileName,
        CancellationToken cancellationToken)
    {
        using var content = BuildPdfUpload(fileName);
        using var response = await client.PostAsync("/api/v1/files", content, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadFileAsync(response, cancellationToken);
    }

    private static async Task<FileResponse> ArchiveAsync(
        HttpClient client,
        FileResponse file,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/v1/files/{file.Id}/archive",
            new { rowVersion = file.RowVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadFileAsync(response, cancellationToken);
    }

    private static async Task<FileResponse> RestoreAsync(
        HttpClient client,
        FileResponse file,
        CancellationToken cancellationToken)
    {
        using var response = await client.PostAsJsonAsync(
            $"/api/v1/files/{file.Id}/restore",
            new { rowVersion = file.RowVersion },
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadFileAsync(response, cancellationToken);
    }

    private static async Task<FileResponse> ReadFileAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var root = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return new FileResponse(
            root.GetProperty("id").GetGuid(),
            root.GetProperty("displayName").GetString()!,
            root.GetProperty("currentVersionId").GetGuid(),
            root.GetProperty("rowVersion").GetGuid(),
            root.GetProperty("isArchived").GetBoolean());
    }

    private async Task<int> CountSharedAuditsAsync(Guid actorEmployeeId, string actionCode)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.SharedAuditEvents.CountAsync(
            item =>
                item.ActorEmployeeId == actorEmployeeId &&
                item.ModuleCode == FilesRepositoryAuditCodes.ModuleCode &&
                item.ActionCode == actionCode,
            TestContext.Current.CancellationToken);
    }

    private async Task<int> CountAccessAuditsAsync(Guid actorEmployeeId, string outcome)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.RepositoryFileAccessAuditEvents.CountAsync(
            item => item.ActorEmployeeId == actorEmployeeId && item.Outcome == outcome,
            TestContext.Current.CancellationToken);
    }

    private async Task<int> CountAllAccessAuditsAsync(Guid actorEmployeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.RepositoryFileAccessAuditEvents.CountAsync(
            item => item.ActorEmployeeId == actorEmployeeId,
            TestContext.Current.CancellationToken);
    }

    private async Task<SeededEmployee> SeedEmployeeAsync(
        string displayName,
        EmploymentStatus status = EmploymentStatus.Active,
        Guid? roleId = null)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var subjectId = Guid.NewGuid().ToString("N");
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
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

        if (roleId is Guid role)
        {
            if (role == FoundationReferenceData.Roles.CeoId)
            {
                var activeAssignments = await database.EmployeeRoleAssignments
                    .Where(item => item.RoleId == role && item.EndedAt == null)
                    .ToListAsync(TestContext.Current.CancellationToken);
                activeAssignments.ForEach(item => item.EndedAt = now);
            }

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = role,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        // The request identity's subject is employees.id (D-035); the link row above is no longer how a caller resolves.
        return new SeededEmployee(employee.Id, employee.Id.ToString("D"));
    }

    private sealed record SeededEmployee(Guid EmployeeId, string SubjectId);

    private sealed record FileResponse(
        Guid Id,
        string DisplayName,
        Guid CurrentVersionId,
        Guid RowVersion,
        bool IsArchived);

    private sealed class FixedVerdictScanner(FileScanVerdict verdict) : IFileScanner
    {
        public Task<FileScanVerdict> ScanAsync(Stream content, string originalFileName, CancellationToken cancellationToken) =>
            Task.FromResult(verdict);
    }
}
