using A.Square.InternalSystem.Modules.Files.Domain;

namespace A.Square.InternalSystem.Modules.Files.Application;

public sealed record UploadFileCommand(
    Guid ActorEmployeeId,
    string OriginalFileName,
    string ContentType,
    long? DeclaredSizeBytes,
    Stream Content,
    string? DisplayName,
    string? Description,
    Guid CorrelationId,
    FileVisibilityScope VisibilityScope);

public sealed record ReplaceFileCommand(
    Guid ActorEmployeeId,
    Guid RepositoryFileId,
    long ExpectedRowVersion,
    string OriginalFileName,
    string ContentType,
    long? DeclaredSizeBytes,
    Stream Content,
    Guid CorrelationId);

public sealed record RenameFileCommand(
    Guid ActorEmployeeId,
    Guid RepositoryFileId,
    long ExpectedRowVersion,
    string DisplayName,
    string? Description,
    Guid CorrelationId);

public sealed record ArchiveFileCommand(
    Guid ActorEmployeeId,
    Guid RepositoryFileId,
    long ExpectedRowVersion,
    Guid CorrelationId);

public sealed record RestoreFileCommand(
    Guid ActorEmployeeId,
    Guid RepositoryFileId,
    long ExpectedRowVersion,
    Guid CorrelationId);

public sealed record StoredFileObjectSnapshot(
    Guid Id,
    string BlobContainer,
    string BlobKey,
    string ContentType,
    long SizeBytes,
    string Sha256Hash,
    FileScanStatus ScanStatus,
    DateTimeOffset? ScannedAt,
    DateTimeOffset CreatedAt);

public sealed record RepositoryFileVersionSnapshot(
    Guid Id,
    int VersionNumber,
    Guid StoredFileObjectId,
    string OriginalFileName,
    Guid UploadedByEmployeeId,
    DateTimeOffset UploadedAt,
    StoredFileObjectSnapshot StoredFileObject);

public sealed record RepositoryFileSnapshot(
    Guid Id,
    string DisplayName,
    string? Description,
    Guid OwnerEmployeeId,
    Guid CurrentVersionId,
    FileVisibilityScope? VisibilityScope,
    Guid? VisibilityDepartmentId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt,
    Guid? ArchivedByEmployeeId,
    long RowVersion,
    RepositoryFileVersionSnapshot CurrentVersion);

public sealed record FileDownload(
    Stream Content,
    string ContentType,
    string OriginalFileName,
    long SizeBytes);

public sealed record FileScanRequest(
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string Sha256Hash,
    ReadOnlyMemory<byte> Content);

public enum FileScanVerdict
{
    Pending = 0,
    Clean = 1,
    Infected = 2,
    Failed = 3,
}

public sealed record FileUploadData(
    byte[] Content,
    long SizeBytes,
    string Sha256Hash,
    string OriginalFileName,
    string ContentType,
    string DisplayName,
    string? Description)
{
    public ReadOnlyMemory<byte> ContentMemory => Content.AsMemory(0, checked((int)SizeBytes));
}
