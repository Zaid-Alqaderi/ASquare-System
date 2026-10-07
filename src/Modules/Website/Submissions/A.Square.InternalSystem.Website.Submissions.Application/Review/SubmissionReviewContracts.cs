using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;

namespace A.Square.InternalSystem.Website.Submissions.Application.Review;

public static class SubmissionReviewErrorCodes
{
    public const string NotFound = "ASQ-NOT-FOUND";
    public const string Validation = "ASQ-VALIDATION";
    public const string StatusUnchanged = "ASQ-STATUS-UNCHANGED";
    public const string ConcurrencyConflict = "ASQ-CONCURRENCY-CONFLICT";
    public const string DependencyUnavailable = "ASQ-DEPENDENCY-UNAVAILABLE";
}

public static class SubmissionReviewLimits
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int ReasonMaxLength = 1000;
}

/// <summary>
/// Filters shared by the three list endpoints. <c>From</c> is inclusive, <c>To</c> is exclusive (on <c>createdAt</c>).
/// <c>DepartmentId</c> is an optional caller-chosen narrowing filter (service requests and career applications
/// only); it is combined with - never a replacement for - the department-head authorization scope.
/// </summary>
public sealed record SubmissionListQuery(
    int Page,
    int PageSize,
    string? Status,
    DateTimeOffset? From,
    DateTimeOffset? To,
    Guid? DepartmentId = null);

public sealed record SubmissionPage<T>(int Page, int PageSize, int TotalCount, IReadOnlyList<T> Items);

public sealed record SubmissionStatusHistoryDto(
    Guid Id,
    string? PreviousStatus,
    string NewStatus,
    DateTimeOffset ChangedAt,
    string ReviewerSubject,
    string? ReviewerDisplayName,
    string? Reason);

public sealed record SubmissionFileDto(
    Guid Id,
    string FileName,
    string ContentType,
    long SizeBytes,
    string ScanStatus,
    DateTimeOffset UploadedAt);

/// <param name="ExpectedWorkflowVersion">Optional optimistic-concurrency token (career applications and service requests only).</param>
public sealed record ChangeSubmissionStatusCommand(
    string Status,
    string? Reason,
    long? ExpectedWorkflowVersion);

public sealed record CareerApplicationListItemDto(
    Guid Id,
    string ReferenceCode,
    string ApplicantName,
    string Email,
    Guid OpportunityId,
    string? OpportunityTitle,
    string Status,
    DateTimeOffset CreatedAt);

public sealed record CareerApplicationDetailDto(
    Guid Id,
    string ReferenceCode,
    Guid OpportunityId,
    string? OpportunityTitle,
    string? OpportunitySlug,
    string ApplicantName,
    string Email,
    string? Phone,
    string? CoverNote,
    string Status,
    long WorkflowVersion,
    DateTimeOffset PrivacyConsentAt,
    string PrivacyPolicyVersion,
    DateTimeOffset CreatedAt,
    SubmissionFileDto? Cv,
    IReadOnlyList<SubmissionStatusHistoryDto> StatusHistory);

public sealed record ServiceRequestListItemDto(
    Guid Id,
    string ReferenceCode,
    string RequesterName,
    string Email,
    string? Organization,
    string RequestTitle,
    Guid DepartmentId,
    Guid? ServiceId,
    string Status,
    DateTimeOffset CreatedAt);

public sealed record ServiceRequestDetailDto(
    Guid Id,
    string ReferenceCode,
    Guid DepartmentId,
    Guid? ServiceId,
    string? ServiceTitle,
    string RequesterName,
    string Email,
    string? Phone,
    string? Organization,
    string RequestTitle,
    string DetailedDescription,
    string? PreferredTimeline,
    string? BudgetRange,
    string Status,
    long WorkflowVersion,
    DateTimeOffset PrivacyConsentAt,
    string PrivacyPolicyVersion,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SubmissionFileDto> Attachments,
    IReadOnlyList<SubmissionStatusHistoryDto> StatusHistory);

public sealed record MeetingBookingListItemDto(
    Guid Id,
    string ReferenceCode,
    string RequesterName,
    string Email,
    string Topic,
    string? MeetingTypeName,
    DateOnly ScheduledDate,
    TimeOnly StartTime,
    int DurationMinutes,
    string Status,
    DateTimeOffset CreatedAt);

public sealed record MeetingBookingDetailDto(
    Guid Id,
    string ReferenceCode,
    string RequesterName,
    string Email,
    string Topic,
    string? Notes,
    Guid MeetingTypeId,
    string? MeetingTypeCode,
    string? MeetingTypeName,
    Guid? ServiceRequestId,
    int DurationMinutes,
    DateOnly ScheduledDate,
    TimeOnly StartTime,
    string Status,
    DateTimeOffset PrivacyConsentAt,
    string PrivacyPolicyVersion,
    DateTimeOffset CreatedAt,
    IReadOnlyList<SubmissionStatusHistoryDto> StatusHistory);

/// <summary>An accepted (scanned clean) file opened from the shared object store. The caller owns and disposes <see cref="Content"/>.</summary>
public sealed record SubmissionFileDownload(Stream Content, string ContentType, string FileName, long SizeBytes);

public interface ISubmissionReviewQueries
{
    /// <param name="departmentScopeId">
    /// When set, restricts results to submissions scoped to this department (a department-head reviewer); null
    /// means unrestricted (CEO, global Administration, or Administration Committee).
    /// </param>
    Task<SubmissionPage<CareerApplicationListItemDto>> ListCareerApplicationsAsync(
        SubmissionListQuery query,
        Guid? departmentScopeId,
        CancellationToken cancellationToken);

    Task<CareerApplicationDetailDto?> GetCareerApplicationAsync(
        Guid id,
        Guid? departmentScopeId,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<SubmissionFileDownload>> OpenCareerApplicationCvAsync(
        Guid id,
        Guid? departmentScopeId,
        CancellationToken cancellationToken);

    /// <param name="departmentScopeId">
    /// When set, restricts results to submissions scoped to this department (a department-head reviewer); null
    /// means unrestricted (CEO, global Administration, or Administration Committee).
    /// </param>
    Task<SubmissionPage<ServiceRequestListItemDto>> ListServiceRequestsAsync(
        SubmissionListQuery query,
        Guid? departmentScopeId,
        CancellationToken cancellationToken);

    Task<ServiceRequestDetailDto?> GetServiceRequestAsync(
        Guid id,
        Guid? departmentScopeId,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<SubmissionFileDownload>> OpenServiceRequestAttachmentAsync(
        Guid id,
        Guid attachmentId,
        Guid? departmentScopeId,
        CancellationToken cancellationToken);

    Task<SubmissionPage<MeetingBookingListItemDto>> ListMeetingBookingsAsync(
        SubmissionListQuery query,
        CancellationToken cancellationToken);

    Task<MeetingBookingDetailDto?> GetMeetingBookingAsync(Guid id, CancellationToken cancellationToken);
}

public interface ISubmissionReviewCommands
{
    Task<ServiceOperationResult<CareerApplicationDetailDto>> ChangeCareerApplicationStatusAsync(
        Guid id,
        ChangeSubmissionStatusCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<ServiceRequestDetailDto>> ChangeServiceRequestStatusAsync(
        Guid id,
        ChangeSubmissionStatusCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);

    Task<ServiceOperationResult<MeetingBookingDetailDto>> ChangeMeetingBookingStatusAsync(
        Guid id,
        ChangeSubmissionStatusCommand command,
        ServiceActor actor,
        CancellationToken cancellationToken);
}
