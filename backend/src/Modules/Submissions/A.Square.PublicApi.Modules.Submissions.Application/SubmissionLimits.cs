namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class SubmissionLimits
{
    public const long MaxCareerCvBytes = 10_000_000;
    public const long MaxServiceAttachmentBytes = 20_000_000;
    public const long MaxServiceAttachmentTotalBytes = 50_000_000;
    public const int MaxServiceAttachmentCount = 5;

    public static readonly IReadOnlyList<string> AllowedCvExtensions =
    [
        ".pdf",
        ".docx",
    ];

    public static readonly IReadOnlyList<string> AllowedServiceAttachmentExtensions =
    [
        ".pdf",
        ".docx",
        ".pptx",
        ".xlsx",
        ".png",
        ".jpg",
        ".jpeg",
    ];

    public static readonly IReadOnlyList<string> AllowedCvContentTypes =
    [
        "application/pdf",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
    ];

    public static readonly IReadOnlyList<string> AllowedServiceAttachmentContentTypes =
    [
        "application/pdf",
        "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        "image/png",
        "image/jpeg",
    ];
}
