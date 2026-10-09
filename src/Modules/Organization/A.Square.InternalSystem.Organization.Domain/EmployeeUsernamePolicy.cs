using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace A.Square.InternalSystem.Organization.Domain;

/// <summary>
/// Generates the immutable, URL-safe <see cref="Employee.Username"/> slug used for the public profile route
/// (<c>app.a-square.org/{username}</c>). Pure and DB-free; callers resolve uniqueness with <see cref="ResolveUniqueAsync"/>.
/// </summary>
public static partial class EmployeeUsernamePolicy
{
    private const int MaxBaseLength = 60;
    private const string FallbackSlug = "employee";

    /// <summary>
    /// Top-level static route segments the frontend already serves under
    /// <c>frontend/src/app/(workspace)/(standard)/</c>, plus defensive extras — a generated username must never
    /// collide with one of these or it would be unreachable (static routes always win over the <c>[username]</c>
    /// dynamic route). Keep this in sync by hand whenever a new top-level route segment is added there.
    /// </summary>
    public static readonly IReadOnlyCollection<string> ReservedUsernames = new HashSet<string>(
        [
            "communication", "employment-portal", "files", "management", "overview",
            "profile", "projects", "services", "work", "api",
            "me", "admin", "login", "logout", "auth", "settings", "assets", "static",
            "www", "null", "undefined", "favicon.ico", "robots.txt", "sitemap.xml",
            "_next", "well-known", FallbackSlug,
        ],
        StringComparer.Ordinal);

    /// <summary>Lowercases, strips diacritics, and collapses <paramref name="displayName"/> into a hyphenated slug.</summary>
    public static string Slugify(string displayName)
    {
        ArgumentNullException.ThrowIfNull(displayName);

        var normalized = displayName.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var rune in normalized.EnumerateRunes())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(rune.Value) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(rune.ToString());
        }

        var ascii = builder.ToString().ToLowerInvariant();
        var slug = NonSlugCharacters().Replace(ascii, "-").Trim('-');
        slug = RepeatedHyphens().Replace(slug, "-");
        if (slug.Length > MaxBaseLength)
        {
            slug = slug[..MaxBaseLength].Trim('-');
        }

        return string.IsNullOrEmpty(slug) ? FallbackSlug : slug;
    }

    /// <summary>
    /// Resolves a unique, non-reserved username for <paramref name="displayName"/> by appending <c>-2</c>, <c>-3</c>, ...
    /// on collision, mirroring <c>OrganizationEmploymentCommandService.GenerateEmployeeNumberAsync</c>'s retry loop.
    /// </summary>
    public static async Task<string> ResolveUniqueAsync(
        string displayName,
        Func<string, Task<bool>> isTakenAsync,
        int maxAttempts = 50)
    {
        ArgumentNullException.ThrowIfNull(isTakenAsync);
        var baseSlug = Slugify(displayName);

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            var candidate = attempt == 1 ? baseSlug : $"{baseSlug}-{attempt}";
            if (ReservedUsernames.Contains(candidate))
            {
                continue;
            }

            if (!await isTakenAsync(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Could not generate a unique employee username.");
    }

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonSlugCharacters();

    [GeneratedRegex("-{2,}")]
    private static partial Regex RepeatedHyphens();
}
