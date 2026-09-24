namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class SubmissionFileLimits
{
    public const long MaxCareerCvBytes = 10_000_000;
    public const long MaxServiceAttachmentBytes = 20_000_000;
    public const long MaxServiceAttachmentTotalBytes = 50_000_000;
    public const int MaxServiceAttachmentCount = 5;
}
