using System.Globalization;
using System.Text.Json;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Shared token-kind and scalar validators for Shared Audit version-1 snapshot values.
/// </summary>
internal static class SharedAuditJsonPrimitives
{
    private const string InstantFormat = "yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'";
    private const string DateFormat = "yyyy-MM-dd";

    public static void EnsureExactObjectKeys(JsonElement objectElement, HashSet<string> expectedKeys, string label)
    {
        if (objectElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException($"{label} must be a JSON object.");
        }

        var actual = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in objectElement.EnumerateObject())
        {
            if (!actual.Add(property.Name))
            {
                throw new ArgumentException($"{label} contains duplicate key '{property.Name}'.");
            }
        }

        if (!actual.SetEquals(expectedKeys))
        {
            var missing = expectedKeys.Except(actual, StringComparer.Ordinal).Order(StringComparer.Ordinal);
            var unexpected = actual.Except(expectedKeys, StringComparer.Ordinal).Order(StringComparer.Ordinal);
            throw new ArgumentException(
                $"{label} snapshot key set mismatch. Missing: [{string.Join(", ", missing)}]; Unexpected: [{string.Join(", ", unexpected)}].");
        }
    }

    public static JsonElement RequireProperty(JsonElement objectElement, string name, string label)
    {
        if (!objectElement.TryGetProperty(name, out var property))
        {
            throw new ArgumentException($"{label} is missing required property '{name}'.");
        }

        return property;
    }

    public static void EnsureBoolean(JsonElement element, string fieldLabel)
    {
        if (element.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new ArgumentException($"{fieldLabel} must be a JSON boolean.");
        }
    }

    public static void EnsureNullableString(
        JsonElement element,
        string fieldLabel,
        int? maxUnicodeScalars = null,
        bool allowEmpty = false)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return;
        }

        EnsureNonNullString(element, fieldLabel, maxUnicodeScalars, allowEmpty);
    }

    public static void EnsureNonNullString(
        JsonElement element,
        string fieldLabel,
        int? maxUnicodeScalars = null,
        bool allowEmpty = false)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException($"{fieldLabel} must be a JSON string.");
        }

        var value = element.GetString();
        if (value is null)
        {
            throw new ArgumentException($"{fieldLabel} must be a JSON string.");
        }

        if (!allowEmpty && value.Length == 0)
        {
            throw new ArgumentException($"{fieldLabel} must not be an empty string.");
        }

        if (maxUnicodeScalars is int max)
        {
            var scalarCount = 0;
            foreach (var _ in value.EnumerateRunes())
            {
                scalarCount++;
                if (scalarCount > max)
                {
                    throw new ArgumentException($"{fieldLabel} exceeds the maximum length of {max}.");
                }
            }

            if (!allowEmpty && scalarCount == 0)
            {
                throw new ArgumentException($"{fieldLabel} must not be an empty string.");
            }
        }
    }

    public static void EnsureStringAllowlist(JsonElement element, string fieldLabel, HashSet<string> allowed)
    {
        EnsureNonNullString(element, fieldLabel);
        var value = element.GetString()!;
        if (!allowed.Contains(value))
        {
            throw new ArgumentException($"{fieldLabel} value '{value}' is not allowlisted.");
        }
    }

    public static void EnsureNullableStringAllowlist(JsonElement element, string fieldLabel, HashSet<string> allowed)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return;
        }

        EnsureStringAllowlist(element, fieldLabel, allowed);
    }

    public static void EnsureUuid(JsonElement element, string fieldLabel)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException($"{fieldLabel} must be a JSON string UUID.");
        }

        var value = element.GetString();
        if (string.IsNullOrEmpty(value))
        {
            throw new ArgumentException($"{fieldLabel} must be a non-empty UUID string.");
        }

        if (!Guid.TryParseExact(value, "D", out var parsed) || parsed == Guid.Empty)
        {
            throw new ArgumentException($"{fieldLabel} must be a well-formed non-empty UUID.");
        }

        // Ratified representation: canonical lowercase 8-4-4-4-12 form produced by server serializers.
        if (!string.Equals(value, parsed.ToString("D"), StringComparison.Ordinal))
        {
            throw new ArgumentException($"{fieldLabel} must use the canonical lowercase UUID representation.");
        }
    }

    public static void EnsureNullableUuid(JsonElement element, string fieldLabel)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return;
        }

        EnsureUuid(element, fieldLabel);
    }

    public static void EnsureNonNegativeIntInRange(JsonElement element, string fieldLabel, int maxInclusive)
    {
        // Reject floating-point and non-Int32 representations (e.g. 1.0, 1e2).
        if (!IsStrictInt32Token(element, out var value))
        {
            throw new ArgumentException($"{fieldLabel} must be an integer.");
        }

        if (value < 0 || value > maxInclusive)
        {
            throw new ArgumentException($"{fieldLabel} must be between 0 and {maxInclusive} inclusive.");
        }
    }

    public static void EnsureNullableDate(JsonElement element, string fieldLabel)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return;
        }

        EnsureNonNullString(element, fieldLabel);
        var value = element.GetString()!;
        if (!DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
        {
            throw new ArgumentException($"{fieldLabel} must use yyyy-MM-dd.");
        }
    }

    public static void EnsureNullableUtcInstant(JsonElement element, string fieldLabel)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return;
        }

        EnsureNonNullString(element, fieldLabel);
        var value = element.GetString()!;
        if (!DateTimeOffset.TryParseExact(
                value,
                InstantFormat,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed) ||
            parsed.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException($"{fieldLabel} must use UTC instant format {InstantFormat}.");
        }
    }

    public static void EnsureChangedFields(
        JsonElement element,
        string fieldLabel,
        HashSet<string> allowedCodes)
    {
        if (element.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException($"{fieldLabel} must be a JSON array.");
        }

        var values = new List<string>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String || item.GetString() is not { } value)
            {
                throw new ArgumentException($"{fieldLabel} entries must be strings.");
            }

            values.Add(value);
        }

        if (values.Count == 0)
        {
            throw new ArgumentException($"{fieldLabel} must be non-empty.");
        }

        if (values.Distinct(StringComparer.Ordinal).Count() != values.Count)
        {
            throw new ArgumentException($"{fieldLabel} must be unique.");
        }

        var sorted = values.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        if (!values.SequenceEqual(sorted, StringComparer.Ordinal))
        {
            throw new ArgumentException($"{fieldLabel} must be ordinally sorted.");
        }

        foreach (var value in values)
        {
            if (!allowedCodes.Contains(value))
            {
                throw new ArgumentException($"{fieldLabel} value '{value}' is not allowed.");
            }
        }
    }

    public static IReadOnlyList<string> ReadChangedFields(
        JsonElement element,
        string fieldLabel,
        HashSet<string> allowedCodes)
    {
        EnsureChangedFields(element, fieldLabel, allowedCodes);
        return element.EnumerateArray()
            .Select(item => item.GetString()!)
            .ToArray();
    }

    private static bool IsStrictInt32Token(JsonElement element, out int value)
    {
        value = default;
        if (element.ValueKind != JsonValueKind.Number)
        {
            return false;
        }

        var raw = element.GetRawText();
        return int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
