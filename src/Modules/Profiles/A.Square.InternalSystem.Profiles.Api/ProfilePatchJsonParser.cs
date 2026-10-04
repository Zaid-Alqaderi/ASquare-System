using System.Text.Json;
using A.Square.InternalSystem.Profiles.Application;

namespace A.Square.InternalSystem.Profiles.Api;

internal static class ProfilePatchJsonParser
{
    private static readonly HashSet<string> AllowedProperties = new(StringComparer.Ordinal)
    {
        "professionalBiography",
        "workPhone",
        "rowVersion",
    };

    public static bool TryParse(JsonElement root, out ProfilePatchDocument? patch, out string error)
    {
        patch = null;
        error = string.Empty;

        if (root.ValueKind != JsonValueKind.Object)
        {
            error = "PATCH body must be a JSON object.";
            return false;
        }

        var biography = OptionalPatchString.Omitted;
        var workPhone = OptionalPatchString.Omitted;
        Guid? rowVersion = null;
        var rowVersionSeen = false;
        var seenNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var property in root.EnumerateObject())
        {
            if (!seenNames.Add(property.Name))
            {
                error = $"Duplicate property '{property.Name}' is not allowed.";
                return false;
            }

            if (!AllowedProperties.Contains(property.Name))
            {
                error = $"Unknown or forbidden property '{property.Name}'.";
                return false;
            }

            switch (property.Name)
            {
                case "professionalBiography":
                    if (!TryReadOptionalString(property.Value, "professionalBiography", out biography, out error))
                    {
                        return false;
                    }

                    break;

                case "workPhone":
                    if (!TryReadOptionalString(property.Value, "workPhone", out workPhone, out error))
                    {
                        return false;
                    }

                    break;

                case "rowVersion":
                    rowVersionSeen = true;
                    if (property.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                    {
                        error = "rowVersion must be a non-null UUID string.";
                        return false;
                    }

                    if (property.Value.ValueKind != JsonValueKind.String ||
                        !Guid.TryParse(property.Value.GetString(), out var parsedRowVersion))
                    {
                        error = "rowVersion must be a well-formed UUID.";
                        return false;
                    }

                    if (parsedRowVersion == Guid.Empty)
                    {
                        error = "rowVersion must not be the empty UUID.";
                        return false;
                    }

                    rowVersion = parsedRowVersion;
                    break;
            }
        }

        if (!rowVersionSeen || rowVersion is null)
        {
            error = "rowVersion is required.";
            return false;
        }

        if (!biography.IsPresent && !workPhone.IsPresent)
        {
            error = "At least one editable property (professionalBiography or workPhone) is required.";
            return false;
        }

        patch = new ProfilePatchDocument
        {
            ProfessionalBiography = biography,
            WorkPhone = workPhone,
            RowVersion = rowVersion.Value,
        };
        return true;
    }

    private static bool TryReadOptionalString(
        JsonElement value,
        string propertyName,
        out OptionalPatchString result,
        out string error)
    {
        error = string.Empty;
        if (value.ValueKind == JsonValueKind.Null)
        {
            result = OptionalPatchString.FromNull();
            return true;
        }

        if (value.ValueKind == JsonValueKind.String)
        {
            result = OptionalPatchString.FromString(value.GetString()!);
            return true;
        }

        result = OptionalPatchString.Omitted;
        error = $"{propertyName} must be a string or null.";
        return false;
    }
}
