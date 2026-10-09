using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Domain;

namespace A.Square.InternalSystem.FilesRepository.Application;

public sealed record RepositoryFileVersionDto(
    Guid Id,
    int VersionNumber,
    string OriginalFileName,
    DateTimeOffset UploadedAt,
    Guid UploadedByEmployeeId,
    string ContentType,
    long SizeBytes,
    string ScanStatus);

public sealed record RepositoryFileDetailDto(
    Guid Id,
    string DisplayName,
    string? Description,
    Guid OwnerEmployeeId,
    Guid CurrentVersionId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt,
    Guid? ArchivedByEmployeeId,
    bool IsArchived,
    Guid RowVersion,
    RepositoryFileVersionDto CurrentVersion,
    // Project this file is attached to (migration AddProjectLinkToRepositoryFiles, D-041); null outside any project.
    Guid? ProjectId,
    // Audience channel and department (D-049); independent of ProjectId and upload-type classification.
    // A plain string on the wire (matches ScanStatus above) so System.Text.Json never emits the enum's numeric value.
    string VisibilityChannel,
    Guid? VisibilityDepartmentId);

public sealed record RepositoryFileListResult(
    IReadOnlyList<RepositoryFileDetailDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record RepositoryFileListQuery(
    int Page,
    int PageSize,
    bool IncludeArchived,
    // Scopes to one project (D-041); the Projects module's Files tab uses this.
    Guid? ProjectId = null);

public sealed record RepositoryFileMetadataUpdateDocument(
    Guid RowVersion,
    bool HasDisplayName,
    string? DisplayName,
    bool HasDescription,
    string? Description);

public sealed record RepositoryFileUploadDocument(
    string? DisplayName,
    string? Description,
    string OriginalFileName,
    string ContentType,
    long? DeclaredSizeBytes,
    Stream Content,
    // When set, the file is attached to that project (D-041 `repository_files.project_id`) and only visible
    // to people who can view the project — not the whole company.
    Guid? ProjectId = null,
    // Audience channel (D-049); defaults to General for backward compatibility.
    RepositoryFileVisibilityChannel VisibilityChannel = RepositoryFileVisibilityChannel.General,
    Guid? VisibilityDepartmentId = null);

public sealed record RepositoryFileReplaceDocument(
    Guid RowVersion,
    string OriginalFileName,
    string ContentType,
    long? DeclaredSizeBytes,
    Stream Content);

public sealed record RepositoryFileDownloadResult(
    Stream Content,
    string ContentType,
    long? ContentLength,
    string FileName);

public enum FilesRepositoryMutationKind
{
    MetadataUpdate,
    Replace,
    Archive,
    Restore,
}

public abstract record FilesRepositoryGetResult
{
    public sealed record Success(RepositoryFileDetailDto File) : FilesRepositoryGetResult;
    public sealed record NotFound : FilesRepositoryGetResult;
}

public abstract record FilesRepositoryVersionsResult
{
    public sealed record Success(IReadOnlyList<RepositoryFileVersionDto> Versions) : FilesRepositoryVersionsResult;
    public sealed record NotFound : FilesRepositoryVersionsResult;
}

public abstract record FilesRepositoryMutationResult
{
    public sealed record Success(RepositoryFileDetailDto File) : FilesRepositoryMutationResult;
    public sealed record NoOp(RepositoryFileDetailDto File) : FilesRepositoryMutationResult;
    public sealed record ValidationFailed(string Detail) : FilesRepositoryMutationResult;
    public sealed record TooLarge : FilesRepositoryMutationResult;
    public sealed record InvalidLifecycle(string Detail) : FilesRepositoryMutationResult;
    public sealed record NotFound : FilesRepositoryMutationResult;
    public sealed record Denied : FilesRepositoryMutationResult;
    public sealed record ConcurrencyConflict : FilesRepositoryMutationResult;
    public sealed record NotClean : FilesRepositoryMutationResult;
    public sealed record Unavailable : FilesRepositoryMutationResult;
}

public abstract record FilesRepositoryUploadResult
{
    public sealed record Success(RepositoryFileDetailDto File) : FilesRepositoryUploadResult;
    public sealed record ValidationFailed(string Detail) : FilesRepositoryUploadResult;
    public sealed record TooLarge : FilesRepositoryUploadResult;
    public sealed record RejectedContent(string Detail) : FilesRepositoryUploadResult;
    public sealed record Unavailable : FilesRepositoryUploadResult;
    public sealed record Denied : FilesRepositoryUploadResult;
    public sealed record NotFound : FilesRepositoryUploadResult;
}

public abstract record FilesRepositoryDownloadResult
{
    public sealed record Success(RepositoryFileDownloadResult Download) : FilesRepositoryDownloadResult;
    public sealed record NotFound : FilesRepositoryDownloadResult;
    public sealed record Denied : FilesRepositoryDownloadResult;
    public sealed record NotClean : FilesRepositoryDownloadResult;
    public sealed record Unavailable : FilesRepositoryDownloadResult;
}

public abstract record FilesRepositoryPreAuthResult
{
    public sealed record Authorized : FilesRepositoryPreAuthResult;
    public sealed record NotFound : FilesRepositoryPreAuthResult;
    public sealed record Denied : FilesRepositoryPreAuthResult;
}

public interface IFilesRepositoryQueryService
{
    Task<RepositoryFileListResult> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryFileListQuery query,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryVersionsResult> GetVersionsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryDownloadResult> DownloadAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        Guid? versionId,
        Guid correlationId,
        CancellationToken cancellationToken = default);
}

public interface IFilesRepositoryCommandService
{
    Task<FilesRepositoryPreAuthResult> EvaluateMutationAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        FilesRepositoryMutationKind kind,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryUploadResult> UploadAsync(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryFileUploadDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryMutationResult> UpdateMetadataAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        RepositoryFileMetadataUpdateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryMutationResult> ReplaceAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        RepositoryFileReplaceDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryMutationResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryMutationResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default);
}
