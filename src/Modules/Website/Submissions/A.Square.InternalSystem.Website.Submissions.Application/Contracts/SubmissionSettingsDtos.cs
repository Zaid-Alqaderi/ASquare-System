namespace A.Square.InternalSystem.Website.Submissions.Application.Contracts;

public sealed record CareerApplicationSettingsDto(
    bool Enabled,
    IReadOnlyList<string> AllowedCvExtensions,
    long MaxCvBytes,
    bool ExactlyOneCvRequired);

public sealed record ServiceRequestSettingsDto(
    bool Enabled,
    IReadOnlyList<string> AllowedAttachmentExtensions,
    int MaxAttachmentCount,
    long MaxAttachmentBytes,
    long MaxTotalAttachmentBytes);

public sealed record MeetingBookingSettingsDto(
    bool Enabled,
    int NameMax,
    int EmailMax,
    int TopicMax,
    int NotesMax);

public sealed record SubmissionSettingsDto(
    string PrivacyPolicyVersion,
    CareerApplicationSettingsDto CareerApplications,
    ServiceRequestSettingsDto ServiceRequests,
    MeetingBookingSettingsDto MeetingBookings);
