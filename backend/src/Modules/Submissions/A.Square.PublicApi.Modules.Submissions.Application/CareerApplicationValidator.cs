namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class NormalizedCareerApplication
{
    public required string FullName { get; init; }

    public required string Email { get; init; }

    public string? CoverNote { get; init; }

    public required bool PrivacyConsent { get; init; }

    public required string PrivacyPolicyVersion { get; init; }
}

public static class CareerApplicationValidator
{
    public static NormalizedCareerApplication Normalize(
        string opportunitySlug,
        IReadOnlyDictionary<string, string> fields,
        string publishedPrivacyVersion)
    {
        _ = ScalarFieldNormalization.NormalizeRequiredSlug(opportunitySlug, "opportunity");

        var fullName = ScalarFieldNormalization.RequireLength(
            ScalarFieldNormalization.TrimRequired(GetRequired(fields, SubmissionFieldNames.FullName)),
            2,
            100,
            "full name");
        ScalarFieldNormalization.RejectMarkup(fullName);
        ScalarFieldNormalization.RejectControlCharacters(fullName, allowNewlines: false);

        var email = ScalarFieldNormalization.NormalizeEmail(GetRequired(fields, SubmissionFieldNames.Email));

        fields.TryGetValue(SubmissionFieldNames.CoverNote, out var rawCover);
        var coverNote = ScalarFieldNormalization.NormalizeOptionalMultiline(rawCover);
        coverNote = ScalarFieldNormalization.OptionalMaxLength(coverNote, 2000, "cover note");
        ScalarFieldNormalization.RejectMarkup(coverNote);
        ScalarFieldNormalization.RejectControlCharacters(coverNote, allowNewlines: true);

        var consent = ScalarFieldNormalization.ParseRequiredTrue(
            GetRequired(fields, SubmissionFieldNames.PrivacyConsent));
        var privacyVersion = ScalarFieldNormalization.TrimRequired(
            GetRequired(fields, SubmissionFieldNames.PrivacyPolicyVersion));
        if (!string.Equals(privacyVersion, publishedPrivacyVersion, StringComparison.Ordinal)
            || !PrivacyPolicyVersions.IsPublishedFormat(privacyVersion))
        {
            throw SubmissionException.Validation("The privacy policy version is invalid.");
        }

        return new NormalizedCareerApplication
        {
            FullName = fullName,
            Email = email,
            CoverNote = coverNote,
            PrivacyConsent = consent,
            PrivacyPolicyVersion = privacyVersion,
        };
    }

    private static string GetRequired(IReadOnlyDictionary<string, string> fields, string name)
    {
        if (!fields.TryGetValue(name, out var value))
        {
            throw SubmissionException.Validation("A required field is missing.");
        }

        return value;
    }
}
