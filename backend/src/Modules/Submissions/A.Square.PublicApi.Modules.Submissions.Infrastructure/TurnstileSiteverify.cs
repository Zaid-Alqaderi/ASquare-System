namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal static class TurnstileSiteverify
{
    public const string CanonicalProductionUri =
        "https://challenges.cloudflare.com/turnstile/v0/siteverify";

    public static bool IsCanonicalProductionUri(string? configured)
    {
        if (string.IsNullOrWhiteSpace(configured))
        {
            return false;
        }

        if (!Uri.TryCreate(configured.Trim(), UriKind.Absolute, out var uri))
        {
            return false;
        }

        return IsCanonicalProductionUri(uri);
    }

    public static bool IsCanonicalProductionUri(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);

        if (!uri.IsAbsoluteUri
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !uri.IsDefaultPort
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !string.IsNullOrEmpty(uri.Query)
            || !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        if (!string.Equals(uri.Host, "challenges.cloudflare.com", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var path = uri.AbsolutePath;
        return string.Equals(path, "/turnstile/v0/siteverify", StringComparison.Ordinal);
    }
}
