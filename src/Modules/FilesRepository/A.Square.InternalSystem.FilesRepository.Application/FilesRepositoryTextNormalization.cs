namespace A.Square.InternalSystem.FilesRepository.Application;

public static class FilesRepositoryTextNormalization
{
    private static readonly char[] CanonicalEdgeTrimChars = [' ', '\t', '\n', '\r'];

    public static string? CanonicalTrimToNull(string? value)
    {
        if (value is null)
        {
            return null;
        }

        var trimmed = value.Trim(CanonicalEdgeTrimChars);
        return trimmed.Length == 0 ? null : trimmed;
    }

    public static string CanonicalTrimRequired(string value, string label)
    {
        var trimmed = value.Trim(CanonicalEdgeTrimChars);
        if (trimmed.Length == 0)
        {
            throw new FilesRepositoryValidationException($"The {label} is invalid.");
        }

        return trimmed;
    }

    public static bool ContainsControlCharacters(string value) =>
        value.Any(char.IsControl);
}

public sealed class FilesRepositoryValidationException(string message) : Exception(message);
