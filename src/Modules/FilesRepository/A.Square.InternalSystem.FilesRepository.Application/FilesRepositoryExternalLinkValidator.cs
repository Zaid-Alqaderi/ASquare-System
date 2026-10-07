namespace A.Square.InternalSystem.FilesRepository.Application;

public static class FilesRepositoryExternalLinkValidator
{
    public const int MaxDisplayNameLength = 255;
    public const int MaxUrlLength = 2048;
    public const int MaxDescriptionLength = 4000;

    /// <summary>
    /// Normalizes a supplied display name. Pass the raw value or null when the field was not supplied at all;
    /// the result is null only when the field was not supplied.
    /// </summary>
    public static bool TryNormalizeDisplayName(string? displayName, out string? normalized, out string? error)
    {
        normalized = displayName is null ? null : FilesRepositoryFieldNormalization.CanonicalTrimToNull(displayName);
        error = null;

        if (displayName is not null && normalized is null)
        {
            error = "displayName cannot be empty.";
            return false;
        }

        if (normalized is not null &&
            FilesRepositoryFieldNormalization.UnicodeScalarCount(normalized) > MaxDisplayNameLength)
        {
            error = $"displayName must not exceed {MaxDisplayNameLength} Unicode scalar values.";
            return false;
        }

        return true;
    }

    /// <summary>Normalizes a supplied URL to an absolute http(s) address. Same not-supplied convention as above.</summary>
    public static bool TryNormalizeUrl(string? url, out string? normalized, out string? error)
    {
        var trimmed = url is null ? null : FilesRepositoryFieldNormalization.CanonicalTrimToNull(url);
        normalized = null;
        error = null;

        if (url is not null && trimmed is null)
        {
            error = "url cannot be empty.";
            return false;
        }

        if (trimmed is null)
        {
            return true;
        }

        if (FilesRepositoryFieldNormalization.UnicodeScalarCount(trimmed) > MaxUrlLength)
        {
            error = $"url must not exceed {MaxUrlLength} characters.";
            return false;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps))
        {
            error = "url must be an absolute http:// or https:// address.";
            return false;
        }

        normalized = parsed.ToString();
        return true;
    }

    public static bool TryNormalizeDescription(string? description, out string? normalized, out string? error)
    {
        normalized = FilesRepositoryFieldNormalization.CanonicalTrimToNull(description);
        error = null;

        if (normalized is not null &&
            FilesRepositoryFieldNormalization.UnicodeScalarCount(normalized) > MaxDescriptionLength)
        {
            error = $"description must not exceed {MaxDescriptionLength} Unicode scalar values.";
            return false;
        }

        return true;
    }
}
