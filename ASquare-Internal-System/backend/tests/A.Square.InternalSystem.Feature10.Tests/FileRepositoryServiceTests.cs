using System.Text;
using A.Square.InternalSystem.Modules.Files.Application;
using A.Square.InternalSystem.Modules.Files.Domain;

namespace A.Square.InternalSystem.Feature10.Tests;

public sealed class FileRepositoryServiceTests
{
    private static readonly Guid OwnerId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid OtherEmployeeId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid CeoId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid CommitteeMemberId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid GlobalAdministratorId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid ItDepartmentId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MarketingDepartmentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly DateTimeOffset Now = new(2026, 8, 31, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Upload_creates_clean_version_with_server_owned_storage_key()
    {
        var (service, repository, store, scanner) = CreateService();

        var file = await service.UploadAsync(
            new UploadFileCommand(
                OwnerId,
                "contract.pdf",
                "application/pdf",
                5,
                new MemoryStream("%PDF-"u8.ToArray()),
                "Contract",
                "Internal contract",
                Guid.NewGuid(),
                FileVisibilityScope.Everyone),
            CancellationToken.None);

        Assert.Equal(OwnerId, file.OwnerEmployeeId);
        Assert.Equal(1, file.CurrentVersion.VersionNumber);
        Assert.Equal(FileScanStatus.Clean, file.CurrentVersion.StoredFileObject.ScanStatus);
        Assert.Single(repository.CreatedAudits);
        Assert.Equal(1, scanner.Calls);
        Assert.Single(store.UploadedKeys);
        Assert.False(store.UploadedKeys[0].Contains("contract.pdf", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Department_visibility_uses_the_uploader_current_department_and_filter_is_only_a_narrowing_filter()
    {
        var authorization = CreateAuthorizationWithDepartments();
        var (service, _, _, _) = CreateService(authorization);
        var file = await UploadPdfAsync(service, OwnerId, FileVisibilityScope.Department);

        Assert.Equal(FileVisibilityScope.Department, file.VisibilityScope);
        Assert.Equal(ItDepartmentId, file.VisibilityDepartmentId);
        Assert.Single(await service.ListAsync(
            OwnerId,
            includeArchived: false,
            cancellationToken: CancellationToken.None,
            departmentId: ItDepartmentId));
        Assert.Empty(await service.ListAsync(
            OtherEmployeeId,
            includeArchived: false,
            cancellationToken: CancellationToken.None));
        Assert.Empty(await service.ListAsync(
            OtherEmployeeId,
            includeArchived: false,
            cancellationToken: CancellationToken.None,
            departmentId: ItDepartmentId));
        await Assert.ThrowsAsync<RepositoryFileNotFoundException>(() => service.GetAsync(
            OtherEmployeeId,
            file.Id,
            includeArchived: false,
            CancellationToken.None));
    }

    [Fact]
    public async Task Everyone_visibility_is_available_to_each_active_employee_but_has_no_department_association()
    {
        var authorization = CreateAuthorizationWithDepartments();
        var (service, _, _, _) = CreateService(authorization);
        var file = await UploadPdfAsync(service, OwnerId, FileVisibilityScope.Everyone);

        Assert.Null(file.VisibilityDepartmentId);
        Assert.Single(await service.ListAsync(OtherEmployeeId, false, CancellationToken.None));
        Assert.Empty(await service.ListAsync(
            OtherEmployeeId,
            false,
            CancellationToken.None,
            ItDepartmentId));
    }

    [Fact]
    public async Task Inactive_employee_cannot_list_or_download_even_an_Everyone_file()
    {
        var authorization = CreateAuthorizationWithDepartments();
        authorization.Add(GlobalAdministratorId, isActive: false);
        var (service, _, _, _) = CreateService(authorization);
        var file = await UploadPdfAsync(service);

        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.ListAsync(
            GlobalAdministratorId,
            false,
            CancellationToken.None));
        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.DownloadAsync(
            GlobalAdministratorId,
            file.Id,
            null,
            Guid.NewGuid(),
            CancellationToken.None));
    }

    [Fact]
    public async Task Administration_committee_visibility_uses_group_membership_and_does_not_grant_management()
    {
        var authorization = CreateAuthorizationWithDepartments();
        authorization.Add(CommitteeMemberId, isAdministrationCommitteeMember: true);
        authorization.Add(GlobalAdministratorId);
        var (service, _, _, _) = CreateService(authorization);
        var file = await UploadPdfAsync(service, OwnerId, FileVisibilityScope.AdministrationCommittee);

        Assert.Null(file.VisibilityDepartmentId);
        Assert.Single(await service.ListAsync(CommitteeMemberId, false, CancellationToken.None));
        Assert.Single(await service.ListAsync(CeoId, false, CancellationToken.None));
        Assert.Empty(await service.ListAsync(GlobalAdministratorId, false, CancellationToken.None));
        Assert.Empty(await service.ListAsync(OtherEmployeeId, false, CancellationToken.None));
        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.RenameAsync(
            new RenameFileCommand(CommitteeMemberId, file.Id, file.RowVersion, "Changed", null, Guid.NewGuid()),
            CancellationToken.None));
    }

    [Fact]
    public async Task CEO_only_visibility_denies_uploader_department_head_and_committee_member_but_allows_CEO()
    {
        var authorization = CreateAuthorizationWithDepartments();
        authorization.Add(CommitteeMemberId, isAdministrationCommitteeMember: true);
        var (service, _, _, _) = CreateService(authorization);
        var file = await UploadPdfAsync(service, OwnerId, FileVisibilityScope.CEOOnly);

        Assert.Null(file.VisibilityDepartmentId);
        Assert.Empty(await service.ListAsync(OwnerId, false, CancellationToken.None));
        Assert.Empty(await service.ListAsync(OtherEmployeeId, false, CancellationToken.None));
        Assert.Empty(await service.ListAsync(CommitteeMemberId, false, CancellationToken.None));
        Assert.Single(await service.ListAsync(CeoId, false, CancellationToken.None));
        var renamed = await service.RenameAsync(
            new RenameFileCommand(OwnerId, file.Id, file.RowVersion, "CEO policy file", null, Guid.NewGuid()),
            CancellationToken.None);
        Assert.Equal("CEO policy file", renamed.DisplayName);
        await Assert.ThrowsAsync<RepositoryFileNotFoundException>(() => service.GetAsync(
            OwnerId,
            file.Id,
            false,
            CancellationToken.None));
        await Assert.ThrowsAsync<RepositoryFileNotFoundException>(() => service.GetVersionsAsync(
            CommitteeMemberId,
            file.Id,
            false,
            CancellationToken.None));
        await Assert.ThrowsAsync<RepositoryFileNotFoundException>(() => service.DownloadAsync(
            OwnerId,
            file.Id,
            null,
            Guid.NewGuid(),
            CancellationToken.None));
    }

    [Fact]
    public async Task Archive_filter_does_not_bypass_visibility_and_replacement_preserves_file_visibility()
    {
        var authorization = CreateAuthorizationWithDepartments();
        var (service, _, _, _) = CreateService(
            authorization,
            archivedFileAccessPolicy: new TestArchivedFileAccessPolicy(true));
        var file = await UploadPdfAsync(service, OwnerId, FileVisibilityScope.Department);
        var archived = await service.ArchiveAsync(
            new ArchiveFileCommand(OwnerId, file.Id, file.RowVersion, Guid.NewGuid()),
            CancellationToken.None);

        Assert.Empty(await service.ListAsync(
            OtherEmployeeId,
            includeArchived: true,
            cancellationToken: CancellationToken.None,
            departmentId: ItDepartmentId));
        var restored = await service.RestoreAsync(
            new RestoreFileCommand(OwnerId, archived.Id, archived.RowVersion, Guid.NewGuid()),
            CancellationToken.None);
        var replaced = await service.ReplaceAsync(
            new ReplaceFileCommand(
                OwnerId,
                restored.Id,
                restored.RowVersion,
                "replacement.pdf",
                "application/pdf",
                5,
                new MemoryStream("%PDF-"u8.ToArray()),
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal(FileVisibilityScope.Department, replaced.VisibilityScope);
        Assert.Equal(ItDepartmentId, replaced.VisibilityDepartmentId);
        Assert.Equal(2, (await service.GetVersionsAsync(OwnerId, replaced.Id, false, CancellationToken.None)).Count);
        await Assert.ThrowsAsync<RepositoryFileNotFoundException>(() => service.GetVersionsAsync(
            OtherEmployeeId,
            replaced.Id,
            false,
            CancellationToken.None));
    }

    [Fact]
    public async Task Department_visibility_requires_an_authoritative_department_and_rejects_unknown_scope()
    {
        var authorization = new TestEmployeeAuthorization();
        authorization.Add(OwnerId);
        authorization.Add(OtherEmployeeId);
        authorization.Add(CeoId, isCeo: true);
        var (service, _, _, _) = CreateService(authorization);

        await Assert.ThrowsAsync<FileValidationException>(() => UploadPdfAsync(service, OwnerId, FileVisibilityScope.Department));
        await Assert.ThrowsAsync<FileValidationException>(() => UploadPdfAsync(
            service,
            OwnerId,
            (FileVisibilityScope)99));
    }

    [Fact]
    public async Task Deactivated_employee_cannot_upload()
    {
        var authorization = new TestEmployeeAuthorization();
        authorization.Add(OwnerId, isActive: false);
        var (service, _, store, _) = CreateService(authorization);

        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.UploadAsync(
            new UploadFileCommand(OwnerId, "document.txt", "text/plain", 2, new MemoryStream("ok"u8.ToArray()), null, null, Guid.NewGuid(), FileVisibilityScope.Everyone),
            CancellationToken.None));
        Assert.Empty(store.UploadedKeys);
    }

    [Fact]
    public async Task Non_owner_cannot_rename_file()
    {
        var (service, repository, _, _) = CreateService();
        var file = await UploadPdfAsync(service);

        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.RenameAsync(
            new RenameFileCommand(OtherEmployeeId, file.Id, file.RowVersion, "Changed", null, Guid.NewGuid()),
            CancellationToken.None));
        Assert.True(repository.CanManageCalled);
    }

    [Fact]
    public async Task Non_owner_cannot_replace_or_archive_file()
    {
        var (service, _, _, _) = CreateService();
        var file = await UploadPdfAsync(service);

        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.ReplaceAsync(
            new ReplaceFileCommand(
                OtherEmployeeId,
                file.Id,
                file.RowVersion,
                "replacement.pdf",
                "application/pdf",
                5,
                new MemoryStream("%PDF-"u8.ToArray()),
                Guid.NewGuid()),
            CancellationToken.None));
        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.ArchiveAsync(
            new ArchiveFileCommand(OtherEmployeeId, file.Id, file.RowVersion, Guid.NewGuid()),
            CancellationToken.None));
    }

    [Fact]
    public async Task Ceo_can_archive_and_restore_file_with_concurrency_token()
    {
        var (service, repository, _, _) = CreateService();
        var file = await UploadPdfAsync(service);

        var archived = await service.ArchiveAsync(
            new ArchiveFileCommand(CeoId, file.Id, file.RowVersion, Guid.NewGuid()),
            CancellationToken.None);
        Assert.NotNull(archived.ArchivedAt);
        Assert.Empty(await service.ListAsync(OwnerId, includeArchived: false, cancellationToken: CancellationToken.None));

        var restored = await service.RestoreAsync(
            new RestoreFileCommand(CeoId, file.Id, archived.RowVersion, Guid.NewGuid()),
            CancellationToken.None);
        Assert.Null(restored.ArchivedAt);
        Assert.Single(await service.ListAsync(OwnerId, includeArchived: false, cancellationToken: CancellationToken.None));
        Assert.Equal(3, repository.CreatedAudits.Count);
    }

    [Fact]
    public async Task Replacement_adds_version_and_preserves_original_owner()
    {
        var (service, _, _, _) = CreateService();
        var file = await UploadPdfAsync(service);

        var replaced = await service.ReplaceAsync(
            new ReplaceFileCommand(
                OwnerId,
                file.Id,
                file.RowVersion,
                "replacement.pdf",
                "application/pdf",
                5,
                new MemoryStream("%PDF-"u8.ToArray()),
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.Equal(OwnerId, replaced.OwnerEmployeeId);
        Assert.Equal(2, replaced.CurrentVersion.VersionNumber);
        Assert.Equal("replacement.pdf", replaced.CurrentVersion.OriginalFileName);
    }

    [Fact]
    public async Task Stale_row_version_is_rejected()
    {
        var (service, _, _, _) = CreateService();
        var file = await UploadPdfAsync(service);

        await Assert.ThrowsAsync<FileConcurrencyException>(() => service.RenameAsync(
            new RenameFileCommand(OwnerId, file.Id, file.RowVersion + 1, "Changed", null, Guid.NewGuid()),
            CancellationToken.None));
    }

    [Fact]
    public async Task Download_requires_clean_non_archived_file_and_records_success()
    {
        var (service, repository, _, _) = CreateService();
        var file = await UploadPdfAsync(service);

        var download = await service.DownloadAsync(OwnerId, file.Id, null, Guid.NewGuid(), CancellationToken.None);
        await using (download.Content)
        {
            using var reader = new StreamReader(download.Content, Encoding.UTF8);
            Assert.Equal("%PDF-", await reader.ReadToEndAsync());
        }

        var audit = Assert.Single(repository.DownloadAudits);
        Assert.Equal(FileAuditOutcome.Succeeded, audit.Outcome);
    }

    [Fact]
    public async Task Download_rejects_inactive_employee_before_loading_target_resource()
    {
        var authorization = new TestEmployeeAuthorization();
        authorization.Add(OtherEmployeeId, isActive: false);
        var (service, repository, _, _) = CreateService(authorization);

        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.DownloadAsync(
            OtherEmployeeId,
            Guid.NewGuid(),
            null,
            Guid.NewGuid(),
            CancellationToken.None));

        Assert.False(repository.FindCalled);
    }

    [Fact]
    public async Task Archived_reads_fail_closed_until_archive_policy_is_approved()
    {
        var (service, _, _, _) = CreateService();
        var file = await UploadPdfAsync(service);
        var archived = await service.ArchiveAsync(
            new ArchiveFileCommand(OwnerId, file.Id, file.RowVersion, Guid.NewGuid()),
            CancellationToken.None);

        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.GetAsync(
            OwnerId,
            archived.Id,
            includeArchived: true,
            CancellationToken.None));
    }

    [Fact]
    public async Task Archived_reads_are_only_available_when_the_injected_policy_allows_them()
    {
        var (service, _, _, _) = CreateService(archivedFileAccessPolicy: new TestArchivedFileAccessPolicy(true));
        var file = await UploadPdfAsync(service);
        var archived = await service.ArchiveAsync(
            new ArchiveFileCommand(OwnerId, file.Id, file.RowVersion, Guid.NewGuid()),
            CancellationToken.None);

        var result = await service.GetAsync(
            OwnerId,
            archived.Id,
            includeArchived: true,
            cancellationToken: CancellationToken.None);

        Assert.Equal(archived.Id, result.Id);
        Assert.NotNull(result.ArchivedAt);
    }

    [Fact]
    public async Task Download_uses_the_persisted_blob_container_and_key()
    {
        var (service, _, store, _) = CreateService();
        var file = await UploadPdfAsync(service);

        var download = await service.DownloadAsync(OwnerId, file.Id, null, Guid.NewGuid(), CancellationToken.None);
        await download.Content.DisposeAsync();

        var address = Assert.Single(store.DownloadedAddresses);
        Assert.Equal(file.CurrentVersion.StoredFileObject.BlobContainer, address.Container);
        Assert.Equal(file.CurrentVersion.StoredFileObject.BlobKey, address.Key);
    }

    [Fact]
    public async Task Archived_file_download_is_denied_and_audited()
    {
        var (service, repository, _, _) = CreateService();
        var file = await UploadPdfAsync(service);
        var archived = await service.ArchiveAsync(
            new ArchiveFileCommand(OwnerId, file.Id, file.RowVersion, Guid.NewGuid()),
            CancellationToken.None);

        await Assert.ThrowsAsync<FileAccessDeniedException>(() => service.DownloadAsync(
            OwnerId,
            archived.Id,
            null,
            Guid.NewGuid(),
            CancellationToken.None));
        Assert.Equal(FileAuditOutcome.Denied, Assert.Single(repository.DownloadAudits).Outcome);
    }

    [Fact]
    public async Task Non_clean_scan_never_uploads_or_creates_repository_file()
    {
        var (service, repository, store, _) = CreateService(scanner: new TestFileScanner(FileScanVerdict.Infected));

        await Assert.ThrowsAsync<FileNotCleanException>(() => service.UploadAsync(
            new UploadFileCommand(OwnerId, "contract.pdf", "application/pdf", 5, new MemoryStream("%PDF-"u8.ToArray()), null, null, Guid.NewGuid(), FileVisibilityScope.Everyone),
            CancellationToken.None));
        Assert.Empty(store.UploadedKeys);
        Assert.Empty(await repository.ListAsync(includeArchived: true, cancellationToken: CancellationToken.None));
    }

    [Fact]
    public async Task Metadata_failure_compensates_successful_blob_upload()
    {
        var (service, _, store, _) = CreateService();
        var repository = new TestFilesRepository { FailCreate = true };
        service = new FileRepositoryService(
            repository,
            CreateAuthorization(),
            new TestArchivedFileAccessPolicy(false),
            store,
            new TestFileScanner(),
            new FileValidator(new FileUploadPolicy { MaxFileSizeBytes = 1024 }),
            new TestTimeProvider(Now));

        await Assert.ThrowsAsync<FileDependencyUnavailableException>(() => service.UploadAsync(
            new UploadFileCommand(OwnerId, "contract.pdf", "application/pdf", 5, new MemoryStream("%PDF-"u8.ToArray()), null, null, Guid.NewGuid(), FileVisibilityScope.Everyone),
            CancellationToken.None));
        Assert.Single(store.DeletedKeys);
    }

    private static async Task<RepositoryFileSnapshot> UploadPdfAsync(
        IFilesService service,
        Guid actorEmployeeId = default,
        FileVisibilityScope visibilityScope = FileVisibilityScope.Everyone) =>
        await service.UploadAsync(
            new UploadFileCommand(
                actorEmployeeId == default ? OwnerId : actorEmployeeId,
                "contract.pdf",
                "application/pdf",
                5,
                new MemoryStream("%PDF-"u8.ToArray()),
                null,
                null,
                Guid.NewGuid(),
                visibilityScope),
            CancellationToken.None);

    private static (IFilesService Service, TestFilesRepository Repository, TestObjectStore Store, TestFileScanner Scanner) CreateService(
        TestEmployeeAuthorization? authorization = null,
        TestFileScanner? scanner = null,
        IArchivedFileAccessPolicy? archivedFileAccessPolicy = null)
    {
        authorization ??= new TestEmployeeAuthorization();
        authorization.Add(OwnerId);
        authorization.Add(OtherEmployeeId);
        authorization.Add(CeoId, isCeo: true);
        var repository = new TestFilesRepository();
        var store = new TestObjectStore();
        scanner ??= new TestFileScanner();
        var service = new FileRepositoryService(
            repository,
            authorization,
            archivedFileAccessPolicy ?? new TestArchivedFileAccessPolicy(false),
            store,
            scanner,
            new FileValidator(new FileUploadPolicy { MaxFileSizeBytes = 1024 }),
            new TestTimeProvider(Now));
        return (service, repository, store, scanner);
    }

    private static TestEmployeeAuthorization CreateAuthorization()
    {
        var authorization = new TestEmployeeAuthorization();
        authorization.Add(OwnerId);
        authorization.Add(OtherEmployeeId);
        authorization.Add(CeoId, isCeo: true);
        return authorization;
    }

    private static TestEmployeeAuthorization CreateAuthorizationWithDepartments()
    {
        var authorization = new TestEmployeeAuthorization();
        authorization.Add(OwnerId, departmentId: ItDepartmentId);
        authorization.Add(OtherEmployeeId, departmentId: MarketingDepartmentId);
        authorization.Add(CeoId, isCeo: true);
        return authorization;
    }
}
