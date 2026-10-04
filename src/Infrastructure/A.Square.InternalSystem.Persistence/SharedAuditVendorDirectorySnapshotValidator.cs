using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;

namespace A.Square.InternalSystem.Persistence;

internal static class SharedAuditVendorDirectorySnapshotValidator
{
    private static readonly HashSet<string> SafeVendorKeys = new(StringComparer.Ordinal)
    {
        "id",
        "category",
        "status",
        "is_archived",
        "created_by_employee_id",
        "created_at",
        "updated_at",
        "archived_by_employee_id",
        "archived_at",
        "contact_count",
        "service_offering_count",
        "link_count",
        "has_description",
        "has_address",
        "has_internal_notes",
    };

    private static readonly HashSet<string> SafeVendorUpdatedKeys =
        new(SafeVendorKeys, StringComparer.Ordinal) { "changed_fields" };

    private static readonly HashSet<string> ChangedFieldCodes =
        new(VendorDirectoryAuditSnapshots.ChangedFieldCodes, StringComparer.Ordinal);

    private static readonly HashSet<string> ForbiddenKeys = new(StringComparer.Ordinal)
    {
        "display_name",
        "description",
        "address",
        "internal_notes",
        "full_name",
        "job_title",
        "email",
        "phone_number",
        "phone",
        "url",
        "service_name",
        "contacts",
        "service_offerings",
        "links",
    };

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.ResourceType, VendorDirectoryAuditCodes.ResourceType, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Vendor Directory audit events must use the Vendor resource type.",
                nameof(request));
        }

        switch (request.ActionCode)
        {
            case VendorDirectoryAuditCodes.VendorCreated:
                ValidateCreated(request);
                break;
            case VendorDirectoryAuditCodes.VendorUpdated:
                ValidateUpdated(request);
                break;
            case VendorDirectoryAuditCodes.VendorArchived:
            case VendorDirectoryAuditCodes.VendorRestored:
                ValidateLifecycle(request);
                break;
            case VendorDirectoryAuditCodes.VendorCreateDenied:
            case VendorDirectoryAuditCodes.VendorManageDenied:
                ValidateDenied(request);
                break;
            default:
                throw new ArgumentException(
                    $"Unsupported Vendor Directory audit action '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void ValidateCreated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("VendorCreated requires a vendor resource id.", nameof(request));
        }

        if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("VendorCreated requires only an after snapshot.", nameof(request));
        }

        ValidateSafeSnapshot(request.AfterSnapshot, SafeVendorKeys, requireChangedFields: false);
    }

    private static void ValidateUpdated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("VendorUpdated requires a vendor resource id.", nameof(request));
        }

        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("VendorUpdated requires before and after snapshots.", nameof(request));
        }

        ValidateSafeSnapshot(request.BeforeSnapshot, SafeVendorKeys, requireChangedFields: false);
        ValidateSafeSnapshot(request.AfterSnapshot, SafeVendorUpdatedKeys, requireChangedFields: true);
    }

    private static void ValidateLifecycle(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("Vendor lifecycle audits require a vendor resource id.", nameof(request));
        }

        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("Vendor lifecycle audits require before and after snapshots.", nameof(request));
        }

        ValidateSafeSnapshot(request.BeforeSnapshot, SafeVendorKeys, requireChangedFields: false);
        ValidateSafeSnapshot(request.AfterSnapshot, SafeVendorKeys, requireChangedFields: false);
    }

    private static void ValidateDenied(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
        {
            throw new ArgumentException("Denied vendor audits must use Denied outcome.", nameof(request));
        }

        if (request.BeforeSnapshot is not null || request.AfterSnapshot is not null || request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException("Denied vendor audits must not include snapshots.", nameof(request));
        }
    }

    private static void EnsureSucceeded(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Successful vendor audits must use Succeeded outcome.", nameof(request));
        }

        if (request.SnapshotSchemaVersion != VendorDirectoryAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException("Vendor Directory snapshot schema version must be 1.", nameof(request));
        }
    }

    private static void ValidateSafeSnapshot(
        JsonDocument snapshot,
        HashSet<string> allowedKeys,
        bool requireChangedFields)
    {
        var root = snapshot.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Vendor audit snapshots must be JSON objects.");
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(root, allowedKeys, "vendor snapshot");
        foreach (var property in root.EnumerateObject())
        {
            if (ForbiddenKeys.Contains(property.Name))
            {
                throw new ArgumentException($"Vendor audit snapshot must not contain '{property.Name}'.");
            }
        }

        SharedAuditJsonPrimitives.EnsureUuid(SharedAuditJsonPrimitives.RequireProperty(root, "id", "vendor snapshot"), "vendor snapshot.id");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(root, "status", "vendor snapshot"),
            "vendor snapshot.status",
            VendorStatuses.All);
        SharedAuditJsonPrimitives.EnsureBoolean(
            SharedAuditJsonPrimitives.RequireProperty(root, "is_archived", "vendor snapshot"),
            "vendor snapshot.is_archived");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(root, "created_by_employee_id", "vendor snapshot"),
            "vendor snapshot.created_by_employee_id");
        SharedAuditJsonPrimitives.EnsureNonNegativeIntInRange(
            SharedAuditJsonPrimitives.RequireProperty(root, "contact_count", "vendor snapshot"),
            "vendor snapshot.contact_count",
            VendorDirectoryFieldNormalization.MaxActiveContacts);
        SharedAuditJsonPrimitives.EnsureNonNegativeIntInRange(
            SharedAuditJsonPrimitives.RequireProperty(root, "service_offering_count", "vendor snapshot"),
            "vendor snapshot.service_offering_count",
            VendorDirectoryFieldNormalization.MaxActiveServiceOfferings);
        SharedAuditJsonPrimitives.EnsureNonNegativeIntInRange(
            SharedAuditJsonPrimitives.RequireProperty(root, "link_count", "vendor snapshot"),
            "vendor snapshot.link_count",
            VendorDirectoryFieldNormalization.MaxActiveLinks);
        SharedAuditJsonPrimitives.EnsureBoolean(
            SharedAuditJsonPrimitives.RequireProperty(root, "has_description", "vendor snapshot"),
            "vendor snapshot.has_description");
        SharedAuditJsonPrimitives.EnsureBoolean(
            SharedAuditJsonPrimitives.RequireProperty(root, "has_address", "vendor snapshot"),
            "vendor snapshot.has_address");
        SharedAuditJsonPrimitives.EnsureBoolean(
            SharedAuditJsonPrimitives.RequireProperty(root, "has_internal_notes", "vendor snapshot"),
            "vendor snapshot.has_internal_notes");

        var category = SharedAuditJsonPrimitives.RequireProperty(root, "category", "vendor snapshot");
        if (category.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(category.GetString()))
        {
            throw new ArgumentException("vendor snapshot.category must be a nonempty string.");
        }

        if (requireChangedFields)
        {
            var changed = SharedAuditJsonPrimitives.ReadChangedFields(
                SharedAuditJsonPrimitives.RequireProperty(root, "changed_fields", "vendor snapshot"),
                "vendor snapshot.changed_fields",
                ChangedFieldCodes);
            if (changed.Count == 0)
            {
                throw new ArgumentException("VendorUpdated after snapshot requires nonempty changed_fields.");
            }
        }
    }
}
