namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class NormalizedServiceRequest
{
    public required string RequesterName { get; init; }

    public required string Email { get; init; }

    public required string DepartmentSlug { get; init; }

    public string? ServiceSlug { get; init; }

    public required string RequestTitle { get; init; }

    public required string DetailedDescription { get; init; }

    public string? Organization { get; init; }

    public string? PreferredTimeline { get; init; }

    public required bool PrivacyConsent { get; init; }

    public required string PrivacyPolicyVersion { get; init; }
}

public static class ServiceRequestValidator
{
    public static NormalizedServiceRequest Normalize(
        IReadOnlyDictionary<string, string> fields,
        string publishedPrivacyVersion)
    {
        var requesterName = ScalarFieldNormalization.RequireLength(
            ScalarFieldNormalization.TrimRequired(GetRequired(fields, SubmissionFieldNames.RequesterName)),
            2,
            100,
            "requester name");
        ScalarFieldNormalization.RejectMarkup(requesterName);
        ScalarFieldNormalization.RejectControlCharacters(requesterName, allowNewlines: false);

        var email = ScalarFieldNormalization.NormalizeEmail(GetRequired(fields, SubmissionFieldNames.Email));
        var departmentSlug = ScalarFieldNormalization.NormalizeRequiredSlug(
            GetRequired(fields, SubmissionFieldNames.DepartmentSlug),
            "department");

        fields.TryGetValue(SubmissionFieldNames.ServiceSlug, out var rawServiceSlug);
        var serviceSlug = ScalarFieldNormalization.NormalizeOptionalSlug(rawServiceSlug, "service");

        var title = ScalarFieldNormalization.RequireLength(
            ScalarFieldNormalization.TrimRequired(GetRequired(fields, SubmissionFieldNames.RequestTitle)),
            5,
            160,
            "request title");
        ScalarFieldNormalization.RejectMarkup(title);
        ScalarFieldNormalization.RejectControlCharacters(title, allowNewlines: false);

        var description = ScalarFieldNormalization.RequireLength(
            ScalarFieldNormalization.NormalizeMultiline(
                GetRequired(fields, SubmissionFieldNames.DetailedDescription)),
            20,
            4000,
            "detailed description");
        ScalarFieldNormalization.RejectMarkup(description);
        ScalarFieldNormalization.RejectControlCharacters(description, allowNewlines: true);

        fields.TryGetValue(SubmissionFieldNames.Organization, out var rawOrganization);
        var organization = ScalarFieldNormalization.OptionalMaxLength(
            ScalarFieldNormalization.TrimToNull(rawOrganization),
            150,
            "organization");
        ScalarFieldNormalization.RejectMarkup(organization);
        ScalarFieldNormalization.RejectControlCharacters(organization, allowNewlines: false);

        fields.TryGetValue(SubmissionFieldNames.PreferredTimeline, out var rawTimeline);
        var timeline = ScalarFieldNormalization.OptionalMaxLength(
            ScalarFieldNormalization.TrimToNull(rawTimeline),
            200,
            "preferred timeline");
        ScalarFieldNormalization.RejectMarkup(timeline);
        ScalarFieldNormalization.RejectControlCharacters(timeline, allowNewlines: false);

        var consent = ScalarFieldNormalization.ParseRequiredTrue(
            GetRequired(fields, SubmissionFieldNames.PrivacyConsent));
        var privacyVersion = ScalarFieldNormalization.TrimRequired(
            GetRequired(fields, SubmissionFieldNames.PrivacyPolicyVersion));
        if (!string.Equals(privacyVersion, publishedPrivacyVersion, StringComparison.Ordinal)
            || !PrivacyPolicyVersions.IsPublishedFormat(privacyVersion))
        {
            throw SubmissionException.Validation("The privacy policy version is invalid.");
        }

        return new NormalizedServiceRequest
        {
            RequesterName = requesterName,
            Email = email,
            DepartmentSlug = departmentSlug,
            ServiceSlug = serviceSlug,
            RequestTitle = title,
            DetailedDescription = description,
            Organization = organization,
            PreferredTimeline = timeline,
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
