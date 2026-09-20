using System.Text;

namespace A.Square.InternalSystem.FilesRepository.Application;

public static class FilesRepositoryFieldNormalization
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

    public static int UnicodeScalarCount(string value)
    {
        var count = 0;
        foreach (var _ in value.EnumerateRunes())
        {
            count++;
        }

        return count;
    }
}
