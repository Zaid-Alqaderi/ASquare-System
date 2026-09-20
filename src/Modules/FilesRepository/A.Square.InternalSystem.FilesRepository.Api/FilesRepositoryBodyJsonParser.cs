using System.Text.Json;
using A.Square.InternalSystem.FilesRepository.Application;

namespace A.Square.InternalSystem.FilesRepository.Api;

internal static class FilesRepositoryBodyJsonParser
{
    public static bool TryParseMetadataUpdate(JsonElement root, out RepositoryFileMetadataUpdateDocument? document, out string? error)
    {
        document = null;
        error = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Request body must be a JSON object.";
            return false;
        }

        if (!TryCollectAllowedProperties(root, FilesRepositoryJsonPropertyAllowlists.MetadataUpdate, out error))
        {
            return false;
        }

        if (!TryReadRowVersion(root, out var rowVersion, out error))
        {
            return false;
        }

        var hasDisplayName = root.TryGetProperty("displayName", out var displayElement);
        string? displayName = null;
        if (hasDisplayName)
        {
            if (displayElement.ValueKind != JsonValueKind.String)
            {
                error = "displayName must be a string when supplied.";
                return false;
            }

            displayName = displayElement.GetString();
        }

        var hasDescription = root.TryGetProperty("description", out var descriptionElement);
        string? description = null;
        if (hasDescription)
        {
            if (descriptionElement.ValueKind != JsonValueKind.Null && descriptionElement.ValueKind != JsonValueKind.String)
            {
                error = "description must be a string or null when supplied.";
                return false;
            }

            description = descriptionElement.ValueKind == JsonValueKind.Null ? null : descriptionElement.GetString();
        }

        document = new RepositoryFileMetadataUpdateDocument(
            rowVersion,
            hasDisplayName,
            displayName,
            hasDescription,
            description);
        return true;
    }

    public static bool TryParseLifecycle(JsonElement root, out Guid rowVersion, out string? error)
    {
        rowVersion = Guid.Empty;
        error = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Request body must be a JSON object.";
            return false;
        }

        if (!TryCollectAllowedProperties(root, FilesRepositoryJsonPropertyAllowlists.Lifecycle, out error))
        {
            return false;
        }

        return TryReadRowVersion(root, out rowVersion, out error);
    }

    private static bool TryReadRowVersion(JsonElement root, out Guid rowVersion, out string? error)
    {
        rowVersion = Guid.Empty;
        error = null;
        if (!root.TryGetProperty("rowVersion", out var rowVersionElement) ||
            rowVersionElement.ValueKind != JsonValueKind.String ||
            !Guid.TryParse(rowVersionElement.GetString(), out rowVersion) ||
            rowVersion == Guid.Empty)
        {
            error = "rowVersion must be a non-empty UUID string.";
            return false;
        }

        return true;
    }

    private static bool TryCollectAllowedProperties(
        JsonElement root,
        IReadOnlySet<string> allowed,
        out string? error)
    {
        error = null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
        {
            if (!allowed.Contains(property.Name) || !seen.Add(property.Name))
            {
                error = $"Unknown or duplicate property '{property.Name}'.";
                return false;
            }
        }

        return true;
    }
}
