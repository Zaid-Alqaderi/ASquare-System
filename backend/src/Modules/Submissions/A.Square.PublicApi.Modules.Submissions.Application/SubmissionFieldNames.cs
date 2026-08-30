namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class SubmissionFieldNames
{
    public const string FullName = "fullName";
    public const string Email = "email";
    public const string PrivacyConsent = "privacyConsent";
    public const string PrivacyPolicyVersion = "privacyPolicyVersion";
    public const string CoverNote = "coverNote";
    public const string Cv = "cv";

    public const string RequesterName = "requesterName";
    public const string DepartmentSlug = "departmentSlug";
    public const string ServiceSlug = "serviceSlug";
    public const string RequestTitle = "requestTitle";
    public const string DetailedDescription = "detailedDescription";
    public const string Organization = "organization";
    public const string PreferredTimeline = "preferredTimeline";
    public const string Attachments = "attachments";

    public const string Phone = "phone";
    public const string BudgetRange = "budgetRange";
    public const string Budget = "budget";
    public const string TurnstileToken = "cf-turnstile-response";
    public const string TurnstileHeaderField = "X-ASQ-Turnstile-Token";

    public static readonly IReadOnlySet<string> CareerScalarFields =
        new HashSet<string>(StringComparer.Ordinal)
        {
            FullName,
            Email,
            PrivacyConsent,
            PrivacyPolicyVersion,
            CoverNote,
        };

    public static readonly IReadOnlySet<string> CareerFileFields =
        new HashSet<string>(StringComparer.Ordinal)
        {
            Cv,
        };

    public static readonly IReadOnlySet<string> ServiceScalarFields =
        new HashSet<string>(StringComparer.Ordinal)
        {
            RequesterName,
            Email,
            DepartmentSlug,
            ServiceSlug,
            RequestTitle,
            DetailedDescription,
            PrivacyConsent,
            PrivacyPolicyVersion,
            Organization,
            PreferredTimeline,
        };

    public static readonly IReadOnlySet<string> ServiceFileFields =
        new HashSet<string>(StringComparer.Ordinal)
        {
            Attachments,
        };

    public static readonly IReadOnlySet<string> ForbiddenFields =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            Phone,
            BudgetRange,
            Budget,
            TurnstileToken,
            TurnstileHeaderField,
            "turnstile",
            "turnstileToken",
        };
}
