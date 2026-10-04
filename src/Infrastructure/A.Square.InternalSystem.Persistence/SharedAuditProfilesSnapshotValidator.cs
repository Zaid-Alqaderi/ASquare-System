using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Profiles.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Profiles Shared Audit action-contract validator (exact keys, canonical values, before/after pair semantics).
/// Validates stored canonical form only; does not normalize.
/// </summary>
internal static class SharedAuditProfilesSnapshotValidator
{
    private static readonly char[] CanonicalEdgeTrimChars = [' ', '\t', '\n', '\r'];

    private static readonly HashSet<string> ExactKeys =
        new(StringComparer.Ordinal)
        {
            "professional_biography",
            "work_phone",
        };

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.ResourceType, ProfilesAuditCodes.ResourceType, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Profiles audit events must use the EmployeeProfile resource type.",
                nameof(request));
        }

        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("Profiles audit events require a non-empty resource_id.", nameof(request));
        }

        switch (request.ActionCode)
        {
            case ProfilesAuditCodes.ProfileSelfUpdated:
                if (request.ActorEmployeeId != request.ResourceId)
                {
                    throw new ArgumentException(
                        "ProfileSelfUpdated requires actor_employee_id to equal resource_id.",
                        nameof(request));
                }

                ValidateSuccess(request);
                break;
            case ProfilesAuditCodes.ProfileCeoUpdated:
                ValidateSuccess(request);
                break;

            case ProfilesAuditCodes.ProfileUpdateDenied:
                ValidateDenied(request);
                break;

            default:
                throw new ArgumentException(
                    $"Unsupported Profiles action code '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void ValidateSuccess(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Profiles success actions require Succeeded outcome.", nameof(request));
        }

        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException(
                "Profiles success actions require both before and after snapshots.",
                nameof(request));
        }

        if (request.SnapshotSchemaVersion != ProfilesAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException(
                "Profiles success actions require snapshot schema version 1.",
                nameof(request));
        }

        var before = ParseSnapshot(request.BeforeSnapshot, "Profiles before");
        var after = ParseSnapshot(request.AfterSnapshot, "Profiles after");

        if (string.Equals(before.Biography, after.Biography, StringComparison.Ordinal) &&
            string.Equals(before.WorkPhone, after.WorkPhone, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Profiles success actions require at least one canonical field change between before and after.");
        }
    }

    private static void ValidateDenied(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
        {
            throw new ArgumentException("ProfileUpdateDenied requires Denied outcome.", nameof(request));
        }

        if (request.BeforeSnapshot is not null ||
            request.AfterSnapshot is not null ||
            request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException(
                "ProfileUpdateDenied requires null snapshots and null schema version.",
                nameof(request));
        }
    }

    private static ProfileFields ParseSnapshot(JsonDocument snapshot, string label)
    {
        var root = snapshot.RootElement;
        SharedAuditJsonPrimitives.EnsureExactObjectKeys(root, ExactKeys, label);

        var biographyElement = SharedAuditJsonPrimitives.RequireProperty(root, "professional_biography", label);
        var workPhoneElement = SharedAuditJsonPrimitives.RequireProperty(root, "work_phone", label);

        return new ProfileFields(
            ReadCanonicalBiography(biographyElement, $"{label}.professional_biography"),
            ReadCanonicalWorkPhone(workPhoneElement, $"{label}.work_phone"));
    }

    private static string? ReadCanonicalBiography(JsonElement element, string fieldLabel)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.String || element.GetString() is not { } value)
        {
            throw new ArgumentException($"{fieldLabel} must be a JSON string or null.");
        }

        if (value.Length == 0)
        {
            throw new ArgumentException($"{fieldLabel} must not be an empty string.");
        }

        // Stored form must already match the approved four-code-point edge trim.
        if (!string.Equals(value, value.Trim(CanonicalEdgeTrimChars), StringComparison.Ordinal))
        {
            throw new ArgumentException($"{fieldLabel} must already be in stored canonical form.");
        }

        if (ProfileFieldNormalization.UnicodeScalarCount(value) > 2000)
        {
            throw new ArgumentException($"{fieldLabel} exceeds the maximum length of 2000.");
        }

        return value;
    }

    private static string? ReadCanonicalWorkPhone(JsonElement element, string fieldLabel)
    {
        if (element.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (element.ValueKind != JsonValueKind.String || element.GetString() is not { } value)
        {
            throw new ArgumentException($"{fieldLabel} must be a JSON string or null.");
        }

        if (value.Length == 0)
        {
            throw new ArgumentException($"{fieldLabel} must not be an empty string.");
        }

        if (!string.Equals(value, value.Trim(CanonicalEdgeTrimChars), StringComparison.Ordinal))
        {
            throw new ArgumentException($"{fieldLabel} must already be in stored canonical form.");
        }

        if (ProfileFieldNormalization.UnicodeScalarCount(value) > 32)
        {
            throw new ArgumentException($"{fieldLabel} exceeds the maximum length of 32.");
        }

        var digitCount = 0;
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (character == '+')
            {
                if (index != 0)
                {
                    throw new ArgumentException($"{fieldLabel} may contain '+' only as the first character.");
                }

                continue;
            }

            if (character is ' ' or '-' or '(' or ')')
            {
                continue;
            }

            // ASCII digits only — never Char.IsDigit / Regex \d.
            if (char.IsAsciiDigit(character))
            {
                digitCount++;
                continue;
            }

            throw new ArgumentException($"{fieldLabel} contains an invalid character.");
        }

        if (digitCount is < 7 or > 15)
        {
            throw new ArgumentException($"{fieldLabel} must contain between 7 and 15 ASCII digits.");
        }

        return value;
    }

    private readonly record struct ProfileFields(string? Biography, string? WorkPhone);
}
