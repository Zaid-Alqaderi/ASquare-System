using System.Text.Json;
using System.Text.RegularExpressions;

namespace A.Square.InternalSystem.Website.Content.Domain;

/// <summary>Input rules for the Main Website settings. Pure: each method returns a normalized value or a message.</summary>
public static partial class WebsiteSettingsRules
{
    public const int MaxDescriptionLength = 500;
    public const int MaxUrlLength = 2048;
    public const int MaxSocialLinks = 12;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [GeneratedRegex("^[A-Za-z0-9._-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex AnalyticsIdPattern();

    [GeneratedRegex("^[a-z0-9][a-z0-9_-]{0,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex PlatformKeyPattern();

    public static bool TryNormalizeDescription(string? value, out string? normalized, out string? error)
    {
        error = null;
        normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized is not null && (normalized.Length > MaxDescriptionLength || normalized.Any(char.IsControl)))
        {
            error = $"The metadata description must be at most {MaxDescriptionLength} characters of plain text.";
            return false;
        }

        return true;
    }

    /// <summary>Blank clears the value. Absolute http(s) URLs only, or a root-relative path when <paramref name="allowRootRelative"/>.</summary>
    public static bool TryNormalizeUrl(string? value, bool allowRootRelative, out string? normalized, out string? error)
    {
        error = null;
        normalized = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var text = value.Trim();
        if (text.Length > MaxUrlLength || text.Any(char.IsControl) || text.Contains(' '))
        {
            error = "That URL is not valid.";
            return false;
        }

        if (allowRootRelative && text.StartsWith('/') && !text.StartsWith("//", StringComparison.Ordinal))
        {
            normalized = text;
            return true;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            error = allowRootRelative
                ? "Use an http(s) URL or a path starting with /."
                : "Use an absolute http(s) URL.";
            return false;
        }

        normalized = text;
        return true;
    }

    public static bool TryNormalizeAnalyticsId(string? value, out string? normalized, out string? error)
    {
        error = null;
        normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        if (normalized is not null && !AnalyticsIdPattern().IsMatch(normalized))
        {
            error = "The analytics ID may only contain letters, digits, dots, dashes and underscores (up to 64).";
            return false;
        }

        return true;
    }

    public static bool TryNormalizeSocialLinks(
        IReadOnlyDictionary<string, string>? links,
        out IReadOnlyDictionary<string, string> normalized,
        out string? error)
    {
        error = null;
        var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
        normalized = result;
        if (links is null)
        {
            return true;
        }

        foreach (var (platform, url) in links)
        {
            var key = platform.Trim().ToLowerInvariant();
            if (!PlatformKeyPattern().IsMatch(key))
            {
                error = "Social platform names may only contain lowercase letters, digits, dashes and underscores.";
                return false;
            }

            if (!TryNormalizeUrl(url, allowRootRelative: false, out var clean, out var urlError) || clean is null)
            {
                error = $"The {key} link is not valid. {urlError}".Trim();
                return false;
            }

            result[key] = clean;
        }

        if (result.Count > MaxSocialLinks)
        {
            error = $"At most {MaxSocialLinks} social links are allowed.";
            return false;
        }

        return true;
    }

    public static string SerializeSocialLinks(IReadOnlyDictionary<string, string> links) =>
        JsonSerializer.Serialize(links, Json);

    /// <summary>Reads the stored object; anything unreadable is an empty set rather than an error.</summary>
    public static IReadOnlyDictionary<string, string> ParseSocialLinks(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, string>();
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>();
        }
    }
}
