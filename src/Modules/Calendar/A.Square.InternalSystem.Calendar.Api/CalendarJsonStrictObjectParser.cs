using System.Text.Json;
using A.Square.InternalSystem.Calendar.Application;

namespace A.Square.InternalSystem.Calendar.Api;

internal static class CalendarJsonStrictObjectParser
{
    public static bool TryValidateObject(
        JsonElement element,
        HashSet<string> allowed,
        string objectLabel,
        out HashSet<string> seen,
        out string error)
    {
        seen = new HashSet<string>(StringComparer.Ordinal);
        error = string.Empty;
        if (element.ValueKind != JsonValueKind.Object)
        {
            error = $"{objectLabel} items must be objects.";
            return false;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                error = $"Duplicate property '{property.Name}' is not allowed.";
                return false;
            }

            if (!allowed.Contains(property.Name))
            {
                error = $"Unknown or forbidden property '{property.Name}'.";
                return false;
            }
        }

        return true;
    }
}
