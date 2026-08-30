using System.Globalization;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal static class TurnstileExpectedHostnames
{
    internal sealed record NormalizationResult(
        IReadOnlyList<string> Hostnames,
        bool HasInvalidEntries);

    internal static NormalizationResult Normalize(IEnumerable<string>? configured)
    {
        if (configured is null)
        {
            return new NormalizationResult([], HasInvalidEntries: false);
        }

        var hostnames = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var hasInvalid = false;

        foreach (var raw in configured)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                hasInvalid = true;
                continue;
            }

            var candidate = raw.Trim();
            if (ContainsRejectedHostnameSyntax(candidate))
            {
                hasInvalid = true;
                continue;
            }

            var normalized = candidate.ToLowerInvariant();
            if (!IsDnsHostname(normalized))
            {
                hasInvalid = true;
                continue;
            }

            if (seen.Add(normalized))
            {
                hostnames.Add(normalized);
            }
        }

        return new NormalizationResult(hostnames, hasInvalid);
    }

    private static bool ContainsRejectedHostnameSyntax(string value) =>
        value.Contains("://", StringComparison.Ordinal)
        || value.Contains('/', StringComparison.Ordinal)
        || value.Contains('\\', StringComparison.Ordinal)
        || value.Contains('?', StringComparison.Ordinal)
        || value.Contains('#', StringComparison.Ordinal)
        || value.Contains('@', StringComparison.Ordinal)
        || value.Contains(':', StringComparison.Ordinal);

    private static bool IsDnsHostname(string value)
    {
        if (value.Length is 0 or > 253)
        {
            return false;
        }

        if (Uri.CheckHostName(value) == UriHostNameType.Dns)
        {
            return true;
        }

        foreach (var label in value.Split('.'))
        {
            if (label.Length is 0 or > 63)
            {
                return false;
            }

            if (label[0] == '-' || label[^1] == '-')
            {
                return false;
            }

            foreach (var character in label)
            {
                if (!char.IsAsciiLetterOrDigit(character) && character != '-')
                {
                    return false;
                }
            }
        }

        return true;
    }
}
