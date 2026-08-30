namespace A.Square.PublicApi.Modules.Submissions.Application;

public static class PrivacyPolicyVersions
{
    public const string UnpublishedPlaceholder = "owner-approved-version";

    public const string Pattern = "^privacy-[0-9]{4}-[0-9]{2}-[0-9]{2}-v[0-9]+$";

    public static bool IsPublishedFormat(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        return System.Text.RegularExpressions.Regex.IsMatch(
            value,
            Pattern,
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    }
}
