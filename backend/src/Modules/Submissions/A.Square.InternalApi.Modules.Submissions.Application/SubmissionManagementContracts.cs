namespace A.Square.InternalApi.Modules.Submissions.Application;

public enum SubmissionOperationError
{
    None = 0,
    NotFound = 1,
    Validation = 2,
    Conflict = 3,
    DependencyUnavailable = 4,
}

public sealed record SubmissionOperationResult<T>(
    T? Value,
    SubmissionOperationError Error,
    string? ErrorCode)
{
    public static SubmissionOperationResult<T> Success(T value) =>
        new(value, SubmissionOperationError.None, null);

    public static SubmissionOperationResult<T> Failure(
        SubmissionOperationError error,
        string errorCode) => new(default, error, errorCode);
}

public sealed record SubmissionActorContext(
    Guid TenantId,
    Guid ObjectId,
    string Name,
    string? CorrelationId,
    string? BusinessRole,
    IReadOnlyCollection<Guid> DepartmentIds,
    bool IsAdministrationCommitteeMember,
    IReadOnlyCollection<SubmissionActorScope>? WorkflowScopes = null)
{
    public string Subject => ObjectId.ToString("D");
}

public sealed record SubmissionActorScope(string ApplicationRole, Guid DepartmentId, Guid ScopeGroupId);

public sealed record SubmissionListQuery(
    int Page = 1,
    int PageSize = 25,
    Guid? DepartmentId = null,
    string? Status = null,
    string? ReferenceCode = null);

public sealed record CareerApplicationListItemDto(
    Guid Id,
    Guid DepartmentId,
    string ReferenceCode,
    string CandidateName,
    string Status,
    DateTimeOffset SubmittedAt,
    long Version);

public sealed record CareerApplicationPageDto(
    IReadOnlyList<CareerApplicationListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record CareerApplicationDetailDto(
    Guid Id,
    Guid DepartmentId,
    string ReferenceCode,
    string CandidateName,
    string CandidateEmail,
    string Status,
    DateTimeOffset SubmittedAt,
    long Version,
    IReadOnlyList<SubmissionHistoryItemDto> History,
    CleanFileMetadataDto? Cv);

public sealed record ServiceRequestListItemDto(
    Guid Id,
    Guid DepartmentId,
    string ReferenceCode,
    string RequesterName,
    string Status,
    DateTimeOffset SubmittedAt,
    long Version);

public sealed record ServiceRequestPageDto(
    IReadOnlyList<ServiceRequestListItemDto> Items,
    int Page,
    int PageSize,
    int TotalCount);

public sealed record ServiceRequestDetailDto(
    Guid Id,
    Guid DepartmentId,
    string ReferenceCode,
    string RequesterName,
    string RequesterEmail,
    string Status,
    DateTimeOffset SubmittedAt,
    long Version,
    IReadOnlyList<SubmissionHistoryItemDto> History,
    IReadOnlyList<CleanFileMetadataDto> Attachments);

public sealed record SubmissionHistoryItemDto(
    Guid Id,
    string FromStatus,
    string ToStatus,
    DateTimeOffset ChangedAt,
    string? Note);

public sealed record CleanFileMetadataDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes);

public sealed record SubmissionFileDownload(Stream Content, string FileName, string ContentType, long SizeBytes);

public sealed record SubmissionTransitionCommand(
    string ToStatus,
    string? ReasonCode,
    string? ReasonNote,
    long ExpectedVersion,
    Guid OperationId);

public interface ISubmissionManagementService
{
    Task<SubmissionOperationResult<CareerApplicationPageDto>> ListCareerApplicationsAsync(
        SubmissionListQuery query,
        SubmissionActorContext actor,
        CancellationToken cancellationToken);

    Task<SubmissionOperationResult<CareerApplicationDetailDto>> GetCareerApplicationAsync(
        Guid id,
        SubmissionActorContext actor,
        CancellationToken cancellationToken);

    Task<SubmissionOperationResult<CareerApplicationDetailDto>> TransitionCareerApplicationAsync(
        Guid id,
        SubmissionTransitionCommand command,
        SubmissionActorContext actor,
        CancellationToken cancellationToken);

    Task<SubmissionOperationResult<ServiceRequestPageDto>> ListServiceRequestsAsync(
        SubmissionListQuery query,
        SubmissionActorContext actor,
        CancellationToken cancellationToken);

    Task<SubmissionOperationResult<ServiceRequestDetailDto>> GetServiceRequestAsync(
        Guid id,
        SubmissionActorContext actor,
        CancellationToken cancellationToken);

    Task<SubmissionOperationResult<ServiceRequestDetailDto>> TransitionServiceRequestAsync(
        Guid id,
        SubmissionTransitionCommand command,
        SubmissionActorContext actor,
        CancellationToken cancellationToken);

    Task<SubmissionOperationResult<SubmissionFileDownload>> OpenCareerCvAsync(
        Guid id,
        SubmissionActorContext actor,
        CancellationToken cancellationToken);

    Task<SubmissionOperationResult<SubmissionFileDownload>> OpenServiceAttachmentAsync(
        Guid id,
        Guid attachmentId,
        SubmissionActorContext actor,
        CancellationToken cancellationToken);
}

public sealed class UnavailableSubmissionManagementService : ISubmissionManagementService
{
    public Task<SubmissionOperationResult<CareerApplicationPageDto>> ListCareerApplicationsAsync(SubmissionListQuery query, SubmissionActorContext actor, CancellationToken cancellationToken) => Failure<CareerApplicationPageDto>();
    public Task<SubmissionOperationResult<CareerApplicationDetailDto>> GetCareerApplicationAsync(Guid id, SubmissionActorContext actor, CancellationToken cancellationToken) => Failure<CareerApplicationDetailDto>();
    public Task<SubmissionOperationResult<CareerApplicationDetailDto>> TransitionCareerApplicationAsync(Guid id, SubmissionTransitionCommand command, SubmissionActorContext actor, CancellationToken cancellationToken) => Failure<CareerApplicationDetailDto>();
    public Task<SubmissionOperationResult<ServiceRequestPageDto>> ListServiceRequestsAsync(SubmissionListQuery query, SubmissionActorContext actor, CancellationToken cancellationToken) => Failure<ServiceRequestPageDto>();
    public Task<SubmissionOperationResult<ServiceRequestDetailDto>> GetServiceRequestAsync(Guid id, SubmissionActorContext actor, CancellationToken cancellationToken) => Failure<ServiceRequestDetailDto>();
    public Task<SubmissionOperationResult<ServiceRequestDetailDto>> TransitionServiceRequestAsync(Guid id, SubmissionTransitionCommand command, SubmissionActorContext actor, CancellationToken cancellationToken) => Failure<ServiceRequestDetailDto>();
    public Task<SubmissionOperationResult<SubmissionFileDownload>> OpenCareerCvAsync(Guid id, SubmissionActorContext actor, CancellationToken cancellationToken) => Failure<SubmissionFileDownload>();
    public Task<SubmissionOperationResult<SubmissionFileDownload>> OpenServiceAttachmentAsync(Guid id, Guid attachmentId, SubmissionActorContext actor, CancellationToken cancellationToken) => Failure<SubmissionFileDownload>();

    private static Task<SubmissionOperationResult<T>> Failure<T>() =>
        Task.FromResult(SubmissionOperationResult<T>.Failure(
            SubmissionOperationError.DependencyUnavailable,
            "ASQ-WEBSITE-SUBMISSIONS-UNAVAILABLE"));
}
