using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Reports.Application;

public sealed record ReportCapabilitiesDto(bool CanCreate, bool CanSubmit, bool CanReview);
public sealed record ReportRecipientDto(Guid Id, int SubmissionNumber, Guid ReviewerEmployeeId, string ReviewerDisplayName, string? ReviewerInitials, string RecipientKind, string Decision, string? Comment, DateTimeOffset AssignedAt, DateTimeOffset? ReviewedAt);
public sealed record ReportAttachmentDto(Guid Id, string OriginalFileName, string ContentType, long SizeBytes, DateTimeOffset UploadedAt, Guid UploadedByEmployeeId);
/// <param name="ViewerDecision">The caller's own recipient decision for the report's current submission (null if the caller is not a recipient of it, e.g. viewing their own authored report).</param>
public sealed record ReportSummaryDto(Guid Id, Guid AuthorEmployeeId, string Title, string Status, int SubmissionNumber, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? SubmittedAt, DateTimeOffset? CompletedAt, Guid RowVersion, int AttachmentCount, int PendingReviewCount, string? LatestReturnComment, string? ViewerDecision);
public sealed record ReportDetailDto(Guid Id, Guid AuthorEmployeeId, string Title, string Body, string Status, int SubmissionNumber, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, DateTimeOffset? SubmittedAt, DateTimeOffset? CompletedAt, Guid RowVersion, IReadOnlyList<ReportRecipientDto> Recipients, IReadOnlyList<ReportAttachmentDto> Attachments, string? ViewerDecision);
public sealed record ReportListResult(IReadOnlyList<ReportSummaryDto> Items, int Page, int PageSize, int TotalCount);
public sealed record ReportListQuery(string View, string? Status, int Page, int PageSize);
public sealed record ReportCreateDocument(string Title, string Body);
public sealed record ReportUpdateDocument(Guid RowVersion, string Title, string Body);
public sealed record ReportReviewDocument(Guid RowVersion, string Decision, string? Comment);
public sealed record ReportAttachmentUploadDocument(Guid RowVersion, string OriginalFileName, string ContentType, long? DeclaredSizeBytes, Stream Content);
public sealed record ReportAttachmentDownload(Stream Content, string ContentType, long? ContentLength, string FileName);

public abstract record ReportMutationResult
{
    public sealed record Success(ReportDetailDto Report) : ReportMutationResult;
    public sealed record ValidationFailed(string Detail) : ReportMutationResult;
    public sealed record InvalidLifecycle(string Detail) : ReportMutationResult;
    public sealed record NotFound : ReportMutationResult;
    public sealed record Denied : ReportMutationResult;
    public sealed record Conflict : ReportMutationResult;
    public sealed record TooLarge : ReportMutationResult;
    public sealed record NotClean : ReportMutationResult;
    public sealed record Unavailable : ReportMutationResult;
}

public abstract record ReportGetResult
{
    public sealed record Success(ReportDetailDto Report) : ReportGetResult;
    public sealed record NotFound : ReportGetResult;
}

public abstract record ReportDownloadResult
{
    public sealed record Success(ReportAttachmentDownload Download) : ReportDownloadResult;
    public sealed record NotFound : ReportDownloadResult;
    public sealed record NotClean : ReportDownloadResult;
    public sealed record Unavailable : ReportDownloadResult;
}

public interface IReportsQueryService
{
    Task<ReportCapabilitiesDto> GetCapabilitiesAsync(CurrentEmployeeAuthorizationContext caller, CancellationToken cancellationToken = default);
    Task<ReportListResult> ListAsync(CurrentEmployeeAuthorizationContext caller, ReportListQuery query, CancellationToken cancellationToken = default);
    Task<ReportGetResult> GetAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, CancellationToken cancellationToken = default);
    Task<ReportDownloadResult> DownloadAttachmentAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, Guid attachmentId, CancellationToken cancellationToken = default);
}

public interface IReportsCommandService
{
    Task<ReportMutationResult> CreateAsync(CurrentEmployeeAuthorizationContext caller, ReportCreateDocument document, CancellationToken cancellationToken = default);
    Task<ReportMutationResult> UpdateAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, ReportUpdateDocument document, CancellationToken cancellationToken = default);
    Task<ReportMutationResult> SubmitAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, Guid rowVersion, CancellationToken cancellationToken = default);
    Task<ReportMutationResult> ReviewAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, ReportReviewDocument document, CancellationToken cancellationToken = default);
    Task<ReportMutationResult> AddAttachmentAsync(CurrentEmployeeAuthorizationContext caller, Guid reportId, ReportAttachmentUploadDocument document, CancellationToken cancellationToken = default);
}
