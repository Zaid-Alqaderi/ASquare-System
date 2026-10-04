using System.Text.Json;
using System.Globalization;
using A.Square.InternalSystem.Projects.Application;

namespace A.Square.InternalSystem.Projects.Api;

internal static class ProjectsBodyJsonParser
{
    private static readonly HashSet<string> RenameProperties = new(StringComparer.Ordinal) { "name", "rowVersion" };
    private static readonly HashSet<string> LifecycleProperties = new(StringComparer.Ordinal) { "rowVersion" };
    private static readonly HashSet<string> CreateProperties = new(StringComparer.Ordinal)
        { "name", "description", "ownerEmployeeId", "departmentId", "startDate", "endDate" };
    private static readonly HashSet<string> MoveCardProperties = new(StringComparer.Ordinal) { "columnId", "position" };
    private static readonly HashSet<string> AddMemberProperties = new(StringComparer.Ordinal) { "employeeId", "role" };
    private static readonly HashSet<string> AddColumnProperties = new(StringComparer.Ordinal) { "name" };
    private static readonly HashSet<string> RenameColumnProperties = new(StringComparer.Ordinal) { "name", "rowVersion" };
    private static readonly HashSet<string> ReorderColumnsProperties = new(StringComparer.Ordinal) { "columnIds" };

    public static bool TryParseCreate(JsonElement root, out ProjectCreateDocument? document, out string? error)
    {
        document = null;
        if (!TryCollectAllowedProperties(root, CreateProperties, out error)) return false;

        if (!root.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String)
        {
            error = "name must be a string.";
            return false;
        }

        if (!TryReadRequiredGuid(root, "ownerEmployeeId", out var ownerId, out error) ||
            !TryReadOptionalGuid(root, "departmentId", out var departmentId, out error) ||
            !TryReadOptionalDate(root, "startDate", out var startDate, out error) ||
            !TryReadOptionalDate(root, "endDate", out var endDate, out error)) return false;

        string? description = null;
        if (root.TryGetProperty("description", out var descriptionElement))
        {
            if (descriptionElement.ValueKind == JsonValueKind.String) description = descriptionElement.GetString();
            else if (descriptionElement.ValueKind != JsonValueKind.Null)
            {
                error = "description must be a string or null.";
                return false;
            }
        }

        document = new ProjectCreateDocument(name.GetString()!, description, ownerId, departmentId, startDate, endDate);
        return true;
    }

    private static bool TryReadRequiredGuid(JsonElement root, string property, out Guid value, out string? error)
    {
        value = Guid.Empty;
        error = null;
        if (!root.TryGetProperty(property, out var element) || element.ValueKind != JsonValueKind.String ||
            !Guid.TryParse(element.GetString(), out value) || value == Guid.Empty)
        {
            error = $"{property} must be a non-empty UUID string.";
            return false;
        }
        return true;
    }

    private static bool TryReadOptionalGuid(JsonElement root, string property, out Guid? value, out string? error)
    {
        value = null;
        error = null;
        if (!root.TryGetProperty(property, out var element) || element.ValueKind == JsonValueKind.Null) return true;
        if (element.ValueKind != JsonValueKind.String || !Guid.TryParse(element.GetString(), out var parsed) || parsed == Guid.Empty)
        {
            error = $"{property} must be a non-empty UUID string or null.";
            return false;
        }
        value = parsed;
        return true;
    }

    private static bool TryReadOptionalDate(JsonElement root, string property, out DateOnly? value, out string? error)
    {
        value = null;
        error = null;
        if (!root.TryGetProperty(property, out var element) || element.ValueKind == JsonValueKind.Null) return true;
        if (element.ValueKind != JsonValueKind.String ||
            !DateOnly.TryParseExact(element.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            error = $"{property} must be an ISO date (yyyy-MM-dd) or null.";
            return false;
        }
        value = parsed;
        return true;
    }

    public static bool TryParseRename(JsonElement root, out ProjectRenameDocument? document, out string? error)
    {
        document = null;
        if (!TryCollectAllowedProperties(root, RenameProperties, out error))
        {
            return false;
        }

        if (!root.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String)
        {
            error = "name must be a string.";
            return false;
        }

        if (!TryReadRowVersion(root, out var rowVersion, out error))
        {
            return false;
        }

        document = new ProjectRenameDocument(nameElement.GetString()!, rowVersion);
        return true;
    }

    public static bool TryParseLifecycle(JsonElement root, out ProjectLifecycleDocument? document, out string? error)
    {
        document = null;
        if (!TryCollectAllowedProperties(root, LifecycleProperties, out error) ||
            !TryReadRowVersion(root, out var rowVersion, out error))
        {
            return false;
        }

        document = new ProjectLifecycleDocument(rowVersion);
        return true;
    }

    public static bool TryParseMoveCard(JsonElement root, out ProjectMoveCardDocument? document, out string? error)
    {
        document = null;
        if (!TryCollectAllowedProperties(root, MoveCardProperties, out error))
        {
            return false;
        }

        if (!root.TryGetProperty("columnId", out var columnIdElement) ||
            columnIdElement.ValueKind != JsonValueKind.String ||
            !Guid.TryParse(columnIdElement.GetString(), out var columnId) ||
            columnId == Guid.Empty)
        {
            error = "columnId must be a non-empty UUID string.";
            return false;
        }

        if (!root.TryGetProperty("position", out var positionElement) ||
            positionElement.ValueKind != JsonValueKind.Number ||
            !positionElement.TryGetDouble(out var position))
        {
            error = "position must be a number.";
            return false;
        }

        document = new ProjectMoveCardDocument(columnId, position);
        return true;
    }

    public static bool TryParseAddMember(JsonElement root, out ProjectAddMemberDocument? document, out string? error)
    {
        document = null;
        if (!TryCollectAllowedProperties(root, AddMemberProperties, out error))
        {
            return false;
        }

        if (!root.TryGetProperty("employeeId", out var employeeIdElement) ||
            employeeIdElement.ValueKind != JsonValueKind.String ||
            !Guid.TryParse(employeeIdElement.GetString(), out var employeeId) ||
            employeeId == Guid.Empty)
        {
            error = "employeeId must be a non-empty UUID string.";
            return false;
        }

        if (!root.TryGetProperty("role", out var roleElement) || roleElement.ValueKind != JsonValueKind.String)
        {
            error = "role must be a string.";
            return false;
        }

        document = new ProjectAddMemberDocument(employeeId, roleElement.GetString()!);
        return true;
    }

    public static bool TryParseAddColumn(JsonElement root, out ProjectAddColumnDocument? document, out string? error)
    {
        document = null;
        if (!TryCollectAllowedProperties(root, AddColumnProperties, out error))
        {
            return false;
        }

        if (!root.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String)
        {
            error = "name must be a string.";
            return false;
        }

        document = new ProjectAddColumnDocument(nameElement.GetString()!);
        return true;
    }

    public static bool TryParseRenameColumn(JsonElement root, out ProjectRenameColumnDocument? document, out string? error)
    {
        document = null;
        if (!TryCollectAllowedProperties(root, RenameColumnProperties, out error))
        {
            return false;
        }

        if (!root.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String)
        {
            error = "name must be a string.";
            return false;
        }

        if (!TryReadRowVersion(root, out var rowVersion, out error))
        {
            return false;
        }

        document = new ProjectRenameColumnDocument(nameElement.GetString()!, rowVersion);
        return true;
    }

    public static bool TryParseReorderColumns(JsonElement root, out ProjectReorderColumnsDocument? document, out string? error)
    {
        document = null;
        if (!TryCollectAllowedProperties(root, ReorderColumnsProperties, out error))
        {
            return false;
        }

        if (!root.TryGetProperty("columnIds", out var columnIdsElement) ||
            columnIdsElement.ValueKind != JsonValueKind.Array)
        {
            error = "columnIds must be a non-empty array of UUID strings.";
            return false;
        }

        var columnIds = new List<Guid>();
        var seen = new HashSet<Guid>();
        foreach (var item in columnIdsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String ||
                !Guid.TryParse(item.GetString(), out var columnId) ||
                columnId == Guid.Empty)
            {
                error = "columnIds entries must be non-empty UUID strings.";
                return false;
            }

            if (!seen.Add(columnId))
            {
                error = "columnIds must not contain duplicates.";
                return false;
            }

            columnIds.Add(columnId);
        }

        if (columnIds.Count == 0)
        {
            error = "columnIds must be non-empty.";
            return false;
        }

        document = new ProjectReorderColumnsDocument(columnIds);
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

    private static bool TryCollectAllowedProperties(JsonElement root, IReadOnlySet<string> allowed, out string? error)
    {
        error = null;
        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "Request body must be a JSON object.";
            return false;
        }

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
