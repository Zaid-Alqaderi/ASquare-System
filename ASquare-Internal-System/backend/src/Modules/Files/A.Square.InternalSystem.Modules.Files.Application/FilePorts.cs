using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Files.Domain;

namespace A.Square.InternalSystem.Modules.Files.Application;

public interface IEmployeeAuthorization
{
    Task<EmployeeAuthorizationSnapshot?> GetAsync(Guid employeeId, CancellationToken cancellationToken);
}

public sealed record EmployeeAuthorizationSnapshot(
    Guid EmployeeId,
    bool IsActive,
    bool IsCeo,
    Guid? DepartmentId = null,
    bool IsAdministrationCommitteeMember = false);

public sealed class FileVisibilityPolicy
{
    public string AdministrationCommitteeCode { get; init; } = "AdministrationCommittee";
}

public interface IEmployeeIdentityResolver
{
    Task<Guid?> ResolveAsync(
        ExternalIdentitySubject subject,
        CancellationToken cancellationToken);
}

public interface IArchivedFileAccessPolicy
{
    bool CanViewArchived(EmployeeAuthorizationSnapshot actor);
}

/// <summary>
/// The requirements define an authorized archive filter but do not define its actor rule.
/// Until that rule is approved, archived reads fail closed.
/// </summary>
public sealed class PendingArchivedFileAccessPolicy : IArchivedFileAccessPolicy
{
    public bool CanViewArchived(EmployeeAuthorizationSnapshot actor) => false;
}

public interface IFileObjectStore
{
    string ContainerName { get; }

    Task UploadAsync(
        string containerName,
        string blobKey,
        Stream content,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        CancellationToken cancellationToken);

    Task<bool> ExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken);

    Task<Stream> OpenReadAsync(string containerName, string blobKey, CancellationToken cancellationToken);

    Task DeleteIfExistsAsync(string containerName, string blobKey, CancellationToken cancellationToken);
}

public interface IFileScanner
{
    Task<FileScanVerdict> ScanAsync(FileScanRequest request, CancellationToken cancellationToken);
}

public interface IFilesRepository
{
    Task<IReadOnlyList<RepositoryFileSnapshot>> ListAsync(
        EmployeeAuthorizationSnapshot actor,
        Guid? departmentId,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<RepositoryFileSnapshot?> FindAsync(Guid repositoryFileId, bool includeArchived, CancellationToken cancellationToken);

    Task<RepositoryFileSnapshot?> FindVisibleAsync(
        Guid repositoryFileId,
        EmployeeAuthorizationSnapshot actor,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<RepositoryFileVersionSnapshot?> FindVersionAsync(
        Guid repositoryFileId,
        Guid versionId,
        CancellationToken cancellationToken);

    Task<bool> CanManageAsync(
        Guid repositoryFileId,
        Guid actorEmployeeId,
        bool isCeo,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RepositoryFileVersionSnapshot>> GetVersionsAsync(
        Guid repositoryFileId,
        CancellationToken cancellationToken);

    Task CreateAsync(
        RepositoryFile repositoryFile,
        RepositoryFileVersion version,
        StoredFileObject storedFileObject,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task RenameAsync(
        Guid repositoryFileId,
        long expectedRowVersion,
        string displayName,
        string? description,
        DateTimeOffset updatedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task ReplaceAsync(
        Guid repositoryFileId,
        long expectedRowVersion,
        RepositoryFileVersion version,
        StoredFileObject storedFileObject,
        DateTimeOffset updatedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task ArchiveAsync(
        Guid repositoryFileId,
        long expectedRowVersion,
        Guid actorEmployeeId,
        DateTimeOffset archivedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task RestoreAsync(
        Guid repositoryFileId,
        long expectedRowVersion,
        DateTimeOffset restoredAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken);

    Task AppendDownloadAuditAsync(
        RepositoryFileAccessAuditEvent auditEvent,
        CancellationToken cancellationToken);
}
