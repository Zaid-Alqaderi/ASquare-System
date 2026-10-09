using System.Text.Json;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;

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

    public static bool TryParseExternalLinkCreate(
        JsonElement root,
        out RepositoryExternalLinkCreateDocument? document,
        out string? error)
    {
        document = null;
        error = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Request body must be a JSON object.";
            return false;
        }

        if (!TryCollectAllowedProperties(root, FilesRepositoryJsonPropertyAllowlists.ExternalLinkCreate, out error))
        {
            return false;
        }

        if (!TryReadRequiredString(root, "displayName", out var displayName, out error))
        {
            return false;
        }

        if (!TryReadRequiredString(root, "url", out var url, out error))
        {
            return false;
        }

        if (!TryReadOptionalNullableString(root, "description", out var description, out error))
        {
            return false;
        }

        var kind = RepositoryExternalLinkKind.Drive;
        if (root.TryGetProperty("kind", out var kindElement))
        {
            if (kindElement.ValueKind != JsonValueKind.String ||
                !TryParseLinkKind(kindElement.GetString(), out kind))
            {
                error = "kind must be one of Drive, Video, Reel or Other when supplied.";
                return false;
            }
        }

        if (!TryReadVisibility(root, out var visibilityChannel, out var departmentId, out error))
        {
            return false;
        }

        document = new RepositoryExternalLinkCreateDocument(displayName, url, description, kind, visibilityChannel, departmentId);
        return true;
    }

    private static bool TryReadVisibility(
        JsonElement root,
        out RepositoryFileVisibilityChannel visibilityChannel,
        out Guid? departmentId,
        out string? error)
    {
        visibilityChannel = RepositoryFileVisibilityChannel.General;
        departmentId = null;
        error = null;

        if (root.TryGetProperty("visibilityChannel", out var channelElement))
        {
            if (channelElement.ValueKind != JsonValueKind.String ||
                !TryParseVisibilityChannel(channelElement.GetString(), out visibilityChannel))
            {
                error = "visibilityChannel must be one of General, Department or AdministrationOnly when supplied.";
                return false;
            }
        }

        if (root.TryGetProperty("departmentId", out var departmentElement) &&
            departmentElement.ValueKind != JsonValueKind.Null)
        {
            if (departmentElement.ValueKind != JsonValueKind.String ||
                !Guid.TryParse(departmentElement.GetString(), out var parsed) ||
                parsed == Guid.Empty)
            {
                error = "departmentId must be a non-empty UUID string when supplied.";
                return false;
            }

            departmentId = parsed;
        }

        if (visibilityChannel == RepositoryFileVisibilityChannel.Department && departmentId is null)
        {
            error = "departmentId is required when visibilityChannel is Department.";
            return false;
        }

        if (visibilityChannel != RepositoryFileVisibilityChannel.Department && departmentId is not null)
        {
            error = "departmentId must not be supplied unless visibilityChannel is Department.";
            return false;
        }

        return true;
    }

    internal static bool TryParseVisibilityChannel(string? value, out RepositoryFileVisibilityChannel channel) =>
        Enum.TryParse(value, ignoreCase: false, out channel) && Enum.IsDefined(channel);

    private static bool TryParseLinkKind(string? value, out RepositoryExternalLinkKind kind) =>
        Enum.TryParse(value, ignoreCase: false, out kind) && Enum.IsDefined(kind);

    public static bool TryParseExternalLinkUpdate(
        JsonElement root,
        out RepositoryExternalLinkUpdateDocument? document,
        out string? error)
    {
        document = null;
        error = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Request body must be a JSON object.";
            return false;
        }

        if (!TryCollectAllowedProperties(root, FilesRepositoryJsonPropertyAllowlists.ExternalLinkUpdate, out error))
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

        var hasUrl = root.TryGetProperty("url", out var urlElement);
        string? url = null;
        if (hasUrl)
        {
            if (urlElement.ValueKind != JsonValueKind.String)
            {
                error = "url must be a string when supplied.";
                return false;
            }

            url = urlElement.GetString();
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

        document = new RepositoryExternalLinkUpdateDocument(
            rowVersion,
            hasDisplayName,
            displayName,
            hasUrl,
            url,
            hasDescription,
            description);
        return true;
    }

    private static bool TryReadRequiredString(JsonElement root, string propertyName, out string value, out string? error)
    {
        value = string.Empty;
        error = null;
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.String)
        {
            error = $"{propertyName} is required and must be a string.";
            return false;
        }

        value = element.GetString() ?? string.Empty;
        return true;
    }

    private static bool TryReadOptionalNullableString(
        JsonElement root,
        string propertyName,
        out string? value,
        out string? error)
    {
        value = null;
        error = null;
        if (!root.TryGetProperty(propertyName, out var element))
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.Null && element.ValueKind != JsonValueKind.String)
        {
            error = $"{propertyName} must be a string or null when supplied.";
            return false;
        }

        value = element.ValueKind == JsonValueKind.Null ? null : element.GetString();
        return true;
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
