using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Domain;

namespace A.Square.InternalSystem.FilesRepository.Application;

public sealed record RepositoryExternalLinkDto(
    Guid Id,
    string DisplayName,
    string Url,
    string? Description,
    Guid OwnerEmployeeId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt,
    Guid? ArchivedByEmployeeId,
    bool IsArchived,
    Guid RowVersion,
    // Plain strings on the wire (matches RepositoryFileDetailDto.VisibilityChannel) so System.Text.Json never
    // emits the enum's numeric value.
    string Kind,
    string VisibilityChannel,
    Guid? VisibilityDepartmentId);

public sealed record RepositoryExternalLinkListResult(
    IReadOnlyList<RepositoryExternalLinkDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record RepositoryExternalLinkListQuery(
    int Page,
    int PageSize,
    bool IncludeArchived);

public sealed record RepositoryExternalLinkCreateDocument(
    string DisplayName,
    string Url,
    string? Description,
    RepositoryExternalLinkKind Kind = RepositoryExternalLinkKind.Drive,
    RepositoryFileVisibilityChannel VisibilityChannel = RepositoryFileVisibilityChannel.General,
    Guid? VisibilityDepartmentId = null);

public sealed record RepositoryExternalLinkUpdateDocument(
    Guid RowVersion,
    bool HasDisplayName,
    string? DisplayName,
    bool HasUrl,
    string? Url,
    bool HasDescription,
    string? Description);

public enum FilesRepositoryExternalLinkMutationKind
{
    Update,
    Archive,
    Restore,
}

public abstract record FilesRepositoryExternalLinkCreateResult
{
    public sealed record Success(RepositoryExternalLinkDto Link) : FilesRepositoryExternalLinkCreateResult;
    public sealed record ValidationFailed(string Detail) : FilesRepositoryExternalLinkCreateResult;
    public sealed record Denied : FilesRepositoryExternalLinkCreateResult;
}

public abstract record FilesRepositoryExternalLinkMutationResult
{
    public sealed record Success(RepositoryExternalLinkDto Link) : FilesRepositoryExternalLinkMutationResult;
    public sealed record NoOp(RepositoryExternalLinkDto Link) : FilesRepositoryExternalLinkMutationResult;
    public sealed record ValidationFailed(string Detail) : FilesRepositoryExternalLinkMutationResult;
    public sealed record InvalidLifecycle(string Detail) : FilesRepositoryExternalLinkMutationResult;
    public sealed record NotFound : FilesRepositoryExternalLinkMutationResult;
    public sealed record Denied : FilesRepositoryExternalLinkMutationResult;
    public sealed record ConcurrencyConflict : FilesRepositoryExternalLinkMutationResult;
}

public abstract record FilesRepositoryExternalLinkPreAuthResult
{
    public sealed record Authorized : FilesRepositoryExternalLinkPreAuthResult;
    public sealed record NotFound : FilesRepositoryExternalLinkPreAuthResult;
    public sealed record Denied : FilesRepositoryExternalLinkPreAuthResult;
}

public interface IFilesRepositoryExternalLinkQueryService
{
    Task<RepositoryExternalLinkListResult> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryExternalLinkListQuery query,
        CancellationToken cancellationToken = default);
}

public interface IFilesRepositoryExternalLinkCommandService
{
    Task<FilesRepositoryExternalLinkPreAuthResult> EvaluateMutationAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        FilesRepositoryExternalLinkMutationKind kind,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryExternalLinkCreateResult> CreateAsync(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryExternalLinkCreateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryExternalLinkMutationResult> UpdateAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        RepositoryExternalLinkUpdateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryExternalLinkMutationResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default);

    Task<FilesRepositoryExternalLinkMutationResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid linkId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default);
}
