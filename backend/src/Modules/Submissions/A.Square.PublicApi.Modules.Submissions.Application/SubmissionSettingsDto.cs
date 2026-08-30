namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed record SubmissionSettingsDto(
    string PrivacyPolicyVersion,
    CareerApplicationSettingsDto CareerApplications,
    ServiceRequestSettingsDto ServiceRequests);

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
