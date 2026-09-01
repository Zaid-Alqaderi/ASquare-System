using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Files.Application;
using A.Square.InternalSystem.Modules.Files.Domain;

namespace A.Square.InternalSystem.Feature10.Tests;

internal sealed class TestEmployeeAuthorization : IEmployeeAuthorization
{
    private readonly Dictionary<Guid, EmployeeAuthorizationSnapshot> _employees = [];

    public void Add(
        Guid employeeId,
        bool isActive = true,
        bool isCeo = false,
        Guid? departmentId = null,
        bool isAdministrationCommitteeMember = false)
    {
        if (!_employees.ContainsKey(employeeId))
        {
            _employees[employeeId] = new EmployeeAuthorizationSnapshot(
                employeeId,
                isActive,
                isCeo,
                departmentId,
                isAdministrationCommitteeMember);
        }
    }

    public Task<EmployeeAuthorizationSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken) =>
        Task.FromResult<EmployeeAuthorizationSnapshot?>(_employees.GetValueOrDefault(employeeId));
}

internal sealed class TestEmployeeIdentityResolver : IEmployeeIdentityResolver
{
    private readonly Dictionary<string, Guid> _identities = [];

    public void Add(ExternalIdentitySubject subject, Guid employeeId) =>
        _identities[Key(subject)] = employeeId;

    public Task<Guid?> ResolveAsync(ExternalIdentitySubject subject, CancellationToken cancellationToken)
    {
        return Task.FromResult<Guid?>(_identities.TryGetValue(Key(subject), out var employeeId) ? employeeId : null);
    }

    private static string Key(ExternalIdentitySubject subject) =>
        $"{subject.IdentityProvider}\n{subject.TenantId}\n{subject.SubjectId}";
}

internal sealed class TestArchivedFileAccessPolicy(bool allow) : IArchivedFileAccessPolicy
{
    public bool CanViewArchived(EmployeeAuthorizationSnapshot actor) => allow;
}

internal sealed class TestFileScanner(FileScanVerdict verdict = FileScanVerdict.Clean) : IFileScanner
{
    public int Calls { get; private set; }

    public Task<FileScanVerdict> ScanAsync(FileScanRequest request, CancellationToken cancellationToken)
    {
        Calls++;
        return Task.FromResult(verdict);
    }
}

internal sealed class TestObjectStore : IFileObjectStore
{
    private readonly Dictionary<string, byte[]> _objects = [];

    public string ContainerName => "test-container";

    public List<string> UploadedKeys { get; } = [];

    public List<string> DeletedKeys { get; } = [];

    public List<(string Container, string Key)> UploadedAddresses { get; } = [];

    public List<(string Container, string Key)> DeletedAddresses { get; } = [];

    public List<(string Container, string Key)> DownloadedAddresses { get; } = [];

    public bool FailUpload { get; set; }

    public Task UploadAsync(
        string containerName,
        string blobKey,
        Stream content,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        CancellationToken cancellationToken)
    {
        if (FailUpload)
        {
            throw new FileDependencyUnavailableException("test upload failure");
        }

        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        _objects.Add(Address(containerName, blobKey), buffer.ToArray());
        UploadedKeys.Add(blobKey);
        UploadedAddresses.Add((containerName, blobKey));
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken) =>
        Task.FromResult(_objects.ContainsKey(Address(containerName, blobKey)));

    public Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken) =>
        Task.FromResult<Stream>(OpenRead(containerName, blobKey));

    public Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken)
    {
        _objects.Remove(Address(containerName, blobKey));
        DeletedKeys.Add(blobKey);
        DeletedAddresses.Add((containerName, blobKey));
        return Task.CompletedTask;
    }

    private static string Address(string containerName, string blobKey) => $"{containerName}/{blobKey}";

    private Stream OpenRead(string containerName, string blobKey)
    {
        DownloadedAddresses.Add((containerName, blobKey));
        return new MemoryStream(_objects[Address(containerName, blobKey)], writable: false);
    }
}

internal sealed class TestTimeProvider(DateTimeOffset now) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => now;
}

internal sealed class TestFilesRepository : IFilesRepository
{
    private readonly Dictionary<Guid, RepositoryFileSnapshot> _files = [];
    private readonly Dictionary<Guid, List<RepositoryFileVersionSnapshot>> _versions = [];

    public List<RepositoryFileAccessAuditEvent> DownloadAudits { get; } = [];

    public List<AuditEvent> CreatedAudits { get; } = [];

    public bool FailCreate { get; set; }

    public bool FindCalled { get; private set; }

    public Task<IReadOnlyList<RepositoryFileSnapshot>> ListAsync(
        EmployeeAuthorizationSnapshot actor,
        Guid? departmentId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var files = _files.Values
            .Where(file => includeArchived || file.ArchivedAt is null)
            .Where(file => FileVisibilityAuthorization.CanView(file, actor))
            .Where(file => departmentId is null || file.VisibilityDepartmentId == departmentId)
            .ToArray();
        return Task.FromResult<IReadOnlyList<RepositoryFileSnapshot>>(files);
    }

    public Task<IReadOnlyList<RepositoryFileSnapshot>> ListAsync(
        bool includeArchived,
        CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RepositoryFileSnapshot>>(
            _files.Values.Where(file => includeArchived || file.ArchivedAt is null).ToArray());

    public Task<RepositoryFileSnapshot?> FindVisibleAsync(
        Guid repositoryFileId,
        EmployeeAuthorizationSnapshot actor,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        _files.TryGetValue(repositoryFileId, out var file);
        if (file is null
            || (!includeArchived && file.ArchivedAt is not null)
            || !FileVisibilityAuthorization.CanView(file, actor))
        {
            file = null;
        }

        return Task.FromResult(file);
    }

    public Task<RepositoryFileSnapshot?> FindAsync(Guid repositoryFileId, bool includeArchived, CancellationToken cancellationToken)
    {
        FindCalled = true;
        _files.TryGetValue(repositoryFileId, out var file);
        if (!includeArchived && file?.ArchivedAt is not null)
        {
            file = null;
        }

        return Task.FromResult(file);
    }

    public Task<RepositoryFileVersionSnapshot?> FindVersionAsync(Guid repositoryFileId, Guid versionId, CancellationToken cancellationToken)
    {
        var version = _versions.GetValueOrDefault(repositoryFileId)?.SingleOrDefault(item => item.Id == versionId);
        return Task.FromResult(version);
    }

    public bool CanManageCalled { get; private set; }

    public Task<bool> CanManageAsync(Guid repositoryFileId, Guid actorEmployeeId, bool isCeo, CancellationToken cancellationToken)
    {
        CanManageCalled = true;
        return Task.FromResult(
            _files.TryGetValue(repositoryFileId, out var file)
            && (isCeo || file.OwnerEmployeeId == actorEmployeeId));
    }

    public Task<IReadOnlyList<RepositoryFileVersionSnapshot>> GetVersionsAsync(Guid repositoryFileId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RepositoryFileVersionSnapshot>>(
            _versions.GetValueOrDefault(repositoryFileId)?.OrderByDescending(item => item.VersionNumber).ToArray()
            ?? Array.Empty<RepositoryFileVersionSnapshot>());

    public Task CreateAsync(RepositoryFile repositoryFile, RepositoryFileVersion version, StoredFileObject storedFileObject, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        if (FailCreate)
        {
            throw new FileDependencyUnavailableException("test persistence failure");
        }

        var stored = Snapshot(storedFileObject);
        var versionSnapshot = Snapshot(version, stored);
        var fileSnapshot = Snapshot(repositoryFile, versionSnapshot);
        _files.Add(repositoryFile.Id, fileSnapshot);
        _versions[repositoryFile.Id] = [versionSnapshot];
        CreatedAudits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task RenameAsync(Guid repositoryFileId, long expectedRowVersion, string displayName, string? description, DateTimeOffset updatedAt, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        var file = Require(repositoryFileId);
        if (file.RowVersion != expectedRowVersion)
        {
            throw new FileConcurrencyException();
        }

        _files[repositoryFileId] = file with
        {
            DisplayName = displayName,
            Description = description,
            UpdatedAt = updatedAt,
            RowVersion = file.RowVersion + 1,
        };
        CreatedAudits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task ReplaceAsync(Guid repositoryFileId, long expectedRowVersion, RepositoryFileVersion version, StoredFileObject storedFileObject, DateTimeOffset updatedAt, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        var file = Require(repositoryFileId);
        if (file.RowVersion != expectedRowVersion)
        {
            throw new FileConcurrencyException();
        }

        var stored = Snapshot(storedFileObject);
        var versionSnapshot = Snapshot(version, stored);
        _versions[repositoryFileId].Add(versionSnapshot);
        _files[repositoryFileId] = file with
        {
            CurrentVersionId = version.Id,
            CurrentVersion = versionSnapshot,
            UpdatedAt = updatedAt,
            RowVersion = file.RowVersion + 1,
        };
        CreatedAudits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task ArchiveAsync(Guid repositoryFileId, long expectedRowVersion, Guid actorEmployeeId, DateTimeOffset archivedAt, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        var file = Require(repositoryFileId);
        if (file.RowVersion != expectedRowVersion)
        {
            throw new FileConcurrencyException();
        }

        _files[repositoryFileId] = file with
        {
            ArchivedAt = archivedAt,
            ArchivedByEmployeeId = actorEmployeeId,
            UpdatedAt = archivedAt,
            RowVersion = file.RowVersion + 1,
        };
        CreatedAudits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task RestoreAsync(Guid repositoryFileId, long expectedRowVersion, DateTimeOffset restoredAt, AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        var file = Require(repositoryFileId);
        if (file.RowVersion != expectedRowVersion)
        {
            throw new FileConcurrencyException();
        }

        _files[repositoryFileId] = file with
        {
            ArchivedAt = null,
            ArchivedByEmployeeId = null,
            UpdatedAt = restoredAt,
            RowVersion = file.RowVersion + 1,
        };
        CreatedAudits.Add(auditEvent);
        return Task.CompletedTask;
    }

    public Task AppendDownloadAuditAsync(RepositoryFileAccessAuditEvent auditEvent, CancellationToken cancellationToken)
    {
        DownloadAudits.Add(auditEvent);
        return Task.CompletedTask;
    }

    private RepositoryFileSnapshot Require(Guid id) =>
        _files.TryGetValue(id, out var file) ? file : throw new RepositoryFileNotFoundException();

    private static StoredFileObjectSnapshot Snapshot(StoredFileObject stored) =>
        new(stored.Id, stored.BlobContainer, stored.BlobKey, stored.ContentType, stored.SizeBytes, stored.Sha256Hash, stored.ScanStatus, stored.ScannedAt, stored.CreatedAt);

    private static RepositoryFileVersionSnapshot Snapshot(RepositoryFileVersion version, StoredFileObjectSnapshot stored) =>
        new(version.Id, version.VersionNumber, version.StoredFileObjectId, version.OriginalFileName, version.UploadedByEmployeeId, version.UploadedAt, stored);

    private static RepositoryFileSnapshot Snapshot(RepositoryFile file, RepositoryFileVersionSnapshot version) =>
        new(file.Id, file.DisplayName, file.Description, file.OwnerEmployeeId, file.CurrentVersionId, file.VisibilityScope, file.VisibilityDepartmentId, file.CreatedAt, file.UpdatedAt, file.ArchivedAt, file.ArchivedByEmployeeId, file.RowVersion, version);
}
