namespace A.Square.InternalSystem.Website.Submissions.Domain;

/// <summary>
/// Stable public submission-settings limits and fallbacks.
/// Channel enablement is owned by host <c>Submissions</c> configuration.
/// </summary>
public static class SubmissionPublicSettings
{
    public const string FallbackPrivacyPolicyVersion = "privacy-2026-01-01-v1";

    public static readonly IReadOnlyList<string> AllowedCvExtensions = [".pdf", ".docx"];

    public static readonly IReadOnlyList<string> AllowedAttachmentExtensions =
    [
        ".pdf",
        ".docx",
        ".pptx",
        ".xlsx",
        ".png",
        ".jpg",
        ".jpeg",
    ];

    public const int MeetingNameMax = 160;
    public const int MeetingEmailMax = 254;
    public const int MeetingTopicMax = 500;
    public const int MeetingNotesMax = 4000;
}
