namespace A.Square.InternalSystem.Website.Submissions.Application.Contracts;

public sealed record SubmissionAcceptedDto(
    string ReferenceCode,
    DateTimeOffset SubmittedAt,
    string ReceiptMessage);

public sealed record AcceptMeetingBookingRequest(
    string RequesterName,
    string Email,
    string Topic,
    string? Notes,
    string MeetingType,
    int DurationMinutes,
    string ScheduledDate,
    string StartTime,
    bool PrivacyConsent);

public sealed record AcceptServiceRequestRequest(
    string RequesterName,
    string Email,
    string DepartmentSlug,
    string? ServiceSlug,
    string RequestTitle,
    string DetailedDescription,
    string? Organization,
    string? PreferredTimeline,
    bool PrivacyConsent,
    string? RequestMeeting,
    string? ScheduledDate,
    string? StartTime,
    string? DurationMinutes);

public sealed class ServiceRequestAttachmentUpload
{
    public required string FileName { get; init; }

    public string? ContentType { get; init; }

    public required long Length { get; init; }

    public required Func<Stream> OpenReadStream { get; init; }
}

public sealed record AcceptCareerApplicationRequest(
    string FullName,
    string Email,
    string? CoverNote,
    bool PrivacyConsent);

public sealed class CvFileUpload
{
    public required string FileName { get; init; }

    public string? ContentType { get; init; }

    public required long Length { get; init; }

    public required Func<Stream> OpenReadStream { get; init; }
}
