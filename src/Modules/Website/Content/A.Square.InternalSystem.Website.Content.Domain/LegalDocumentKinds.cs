namespace A.Square.InternalSystem.Website.Content.Domain;

/// <summary>
/// Supported legal-document kinds and their public route slugs.
/// </summary>
public static class LegalDocumentKinds
{
    public const string Privacy = "Privacy";
    public const string TermsAndConditions = "TermsAndConditions";
    public const string PoliciesAndTerms = "PoliciesAndTerms";

    public const string PrivacySlug = "privacy";
    public const string TermsAndConditionsSlug = "terms-and-conditions";
    public const string PoliciesAndTermsSlug = "policies-and-terms";

    public static bool IsSupported(string value) =>
        value is Privacy or TermsAndConditions or PoliciesAndTerms;

    public static string? FromSlug(string slug) =>
        slug switch
        {
            PrivacySlug => Privacy,
            TermsAndConditionsSlug => TermsAndConditions,
            PoliciesAndTermsSlug => PoliciesAndTerms,
            _ => null,
        };
}
