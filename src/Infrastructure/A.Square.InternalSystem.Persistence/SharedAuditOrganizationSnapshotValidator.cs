using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

/// <summary>D-042 committee-management audits: succeeded, committee-scoped, snapshots limited to known keys.</summary>
internal static class SharedAuditOrganizationSnapshotValidator
{
    private static readonly HashSet<string> AllowedSnapshotKeys = new(StringComparer.Ordinal)
    {
        "schema_version",
        "code",
        "display_name",
        "description",
        "is_active",
        "permission_codes",
        "membership_id",
        "employee_id",
        "deleted",
    };

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!OrganizationAuditCodes.Actions.Contains(request.ActionCode))
        {
            throw new ArgumentException($"Unsupported Organization audit action '{request.ActionCode}'.", nameof(request));
        }

        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Organization committee audits must use Succeeded outcome.", nameof(request));
        }

        if (!string.Equals(request.ResourceType, OrganizationAuditCodes.ResourceTypeOrganizationalGroup, StringComparison.Ordinal)
            || request.ResourceId is null
            || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("Organization committee audits require an OrganizationalGroup resource id.", nameof(request));
        }

        if (request.AfterSnapshot is null)
        {
            throw new ArgumentException("Organization committee audits require an after snapshot.", nameof(request));
        }

        EnsureAllowedKeys(request.BeforeSnapshot);
        EnsureAllowedKeys(request.AfterSnapshot);
    }

    private static void EnsureAllowedKeys(JsonDocument? snapshot)
    {
        if (snapshot is null)
        {
            return;
        }

        foreach (var property in snapshot.RootElement.EnumerateObject())
        {
            if (!AllowedSnapshotKeys.Contains(property.Name))
            {
                throw new ArgumentException($"Organization audit snapshot key '{property.Name}' is not allowed.");
            }
        }
    }
}
