namespace A.Square.InternalSystem.Website.Submissions.Application.Contracts;

public sealed record CareerApplicationSettingsDto(
    bool Enabled,
    IReadOnlyList<string> AllowedCvExtensions,
    long MaxCvBytes,
    bool ExactlyOneCvRequired,
    string? ClosedReason = null);

public sealed record ServiceRequestSettingsDto(
    bool Enabled,
    IReadOnlyList<string> AllowedAttachmentExtensions,
    int MaxAttachmentCount,
    long MaxAttachmentBytes,
    long MaxTotalAttachmentBytes,
    string? ClosedReason = null);

/// <summary>One recurring weekly window of the global schedule: day of week (0 = Sunday) and HH:mm start/end.</summary>
public sealed record AvailabilityWindowDto(int DayOfWeek, string Start, string End);

/// <summary>The global availability schedule, so the public calendar can enable the right weekdays.</summary>
public sealed record MeetingAvailabilitySettingsDto(string TimeZoneId, IReadOnlyList<AvailabilityWindowDto> Windows);

public sealed record MeetingBookingSettingsDto(
    bool Enabled,
    int NameMax,
    int EmailMax,
    int TopicMax,
    int NotesMax,
    string? ClosedReason = null,
    MeetingAvailabilitySettingsDto? Availability = null);

public sealed record SubmissionSettingsDto(
    string PrivacyPolicyVersion,
    CareerApplicationSettingsDto CareerApplications,
    ServiceRequestSettingsDto ServiceRequests,
    MeetingBookingSettingsDto MeetingBookings);
