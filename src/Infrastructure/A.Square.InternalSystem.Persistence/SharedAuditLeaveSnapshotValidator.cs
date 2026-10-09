using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Leave.Application;
using A.Square.InternalSystem.Leave.Domain;
using A.Square.InternalSystem.SharedAudit.Domain;

namespace A.Square.InternalSystem.Persistence;

internal static class SharedAuditLeaveSnapshotValidator
{
    private static readonly HashSet<string> SafeLeaveKeys = new(StringComparer.Ordinal)
    {
        "id",
        "employee_id",
        "department_id",
        "leave_type",
        "start_date",
        "end_date",
        "status",
        "current_stage",
    };

    private static readonly HashSet<string> ForbiddenKeys = new(StringComparer.Ordinal)
    {
        "reason",
    };

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.ResourceType, LeaveAuditCodes.ResourceType, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Leave audit events must use the LeaveRequest resource type.",
                nameof(request));
        }

        switch (request.ActionCode)
        {
            case LeaveAuditCodes.LeaveCreated:
                ValidateCreated(request);
                break;
            case LeaveAuditCodes.LeaveDecided:
            case LeaveAuditCodes.LeaveResubmitted:
            case LeaveAuditCodes.LeaveCancelled:
                ValidateTransition(request);
                break;
            case LeaveAuditCodes.LeaveCreateDenied:
            case LeaveAuditCodes.LeaveDecideDenied:
                ValidateDenied(request);
                break;
            default:
                throw new ArgumentException(
                    $"Unsupported Leave audit action '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void ValidateCreated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("LeaveCreated requires a leave request resource id.", nameof(request));
        }

        if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("LeaveCreated requires only an after snapshot.", nameof(request));
        }

        ValidateSafeSnapshot(request.AfterSnapshot);
    }

    private static void ValidateTransition(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("Leave transition audits require a leave request resource id.", nameof(request));
        }

        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("Leave transition audits require before and after snapshots.", nameof(request));
        }

        ValidateSafeSnapshot(request.BeforeSnapshot);
        ValidateSafeSnapshot(request.AfterSnapshot);
    }

    private static void ValidateDenied(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
        {
            throw new ArgumentException("Denied leave audits must use Denied outcome.", nameof(request));
        }

        if (request.BeforeSnapshot is not null || request.AfterSnapshot is not null || request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException("Denied leave audits must not include snapshots.", nameof(request));
        }
    }

    private static void EnsureSucceeded(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Successful leave audits must use Succeeded outcome.", nameof(request));
        }

        if (request.SnapshotSchemaVersion != LeaveAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException("Leave snapshot schema version must be 1.", nameof(request));
        }
    }

    private static void ValidateSafeSnapshot(JsonDocument snapshot)
    {
        var root = snapshot.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Leave audit snapshots must be JSON objects.");
        }

        SharedAuditJsonPrimitives.EnsureExactObjectKeys(root, SafeLeaveKeys, "leave snapshot");
        foreach (var property in root.EnumerateObject())
        {
            if (ForbiddenKeys.Contains(property.Name))
            {
                throw new ArgumentException($"Leave audit snapshot must not contain '{property.Name}'.");
            }
        }

        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(root, "id", "leave snapshot"),
            "leave snapshot.id");
        SharedAuditJsonPrimitives.EnsureUuid(
            SharedAuditJsonPrimitives.RequireProperty(root, "employee_id", "leave snapshot"),
            "leave snapshot.employee_id");
        SharedAuditJsonPrimitives.EnsureNullableUuid(
            SharedAuditJsonPrimitives.RequireProperty(root, "department_id", "leave snapshot"),
            "leave snapshot.department_id");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(root, "leave_type", "leave snapshot"),
            "leave snapshot.leave_type",
            LeaveTypes.All);
        SharedAuditJsonPrimitives.EnsureNullableDate(
            SharedAuditJsonPrimitives.RequireProperty(root, "start_date", "leave snapshot"),
            "leave snapshot.start_date");
        SharedAuditJsonPrimitives.EnsureNullableDate(
            SharedAuditJsonPrimitives.RequireProperty(root, "end_date", "leave snapshot"),
            "leave snapshot.end_date");
        SharedAuditJsonPrimitives.EnsureStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(root, "status", "leave snapshot"),
            "leave snapshot.status",
            LeaveRequestStatuses.All);
        SharedAuditJsonPrimitives.EnsureNullableStringAllowlist(
            SharedAuditJsonPrimitives.RequireProperty(root, "current_stage", "leave snapshot"),
            "leave snapshot.current_stage",
            LeaveApprovalStages.All);
    }
}
