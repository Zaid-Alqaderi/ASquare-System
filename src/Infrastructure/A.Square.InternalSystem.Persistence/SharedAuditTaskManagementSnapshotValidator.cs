using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using A.Square.InternalSystem.TaskManagement.Application;

namespace A.Square.InternalSystem.Persistence;

internal static class SharedAuditTaskManagementSnapshotValidator
{
    private static readonly HashSet<string> SafeTaskKeys = new(StringComparer.Ordinal)
    {
        "id",
        "priority",
        "deadline_at",
        "time_zone_id",
        "created_by_employee_id",
        "created_at",
        "updated_at",
        "cancelled_at",
        "cancelled_by_employee_id",
        "archived_at",
        "archived_by_employee_id",
        "is_archived",
        "is_cancelled",
        "has_description",
        "assignment_count",
        "unresolved_assignment_count",
        "workflow_status",
        "timeline_status",
    };

    private static readonly HashSet<string> SafeTaskUpdatedKeys =
        new(SafeTaskKeys, StringComparer.Ordinal) { "changed_fields" };

    private static readonly HashSet<string> SafeAssignmentKeys = new(StringComparer.Ordinal)
    {
        "id",
        "task_id",
        "assignee_employee_id",
        "assignee_department_id_snapshot",
        "status",
        "assigned_by_employee_id",
        "assigned_at",
        "accepted_at",
        "started_at",
        "completed_at",
        "rejected_at",
        "withdrawn_at",
        "withdrawn_by_employee_id",
        "replacement_assignment_id",
        "has_rejection_reason",
    };

    private static readonly HashSet<string> ChangedFieldCodes =
        new(TaskManagementAuditSnapshots.TaskChangedFieldCodes, StringComparer.Ordinal);

    private static readonly HashSet<string> ForbiddenKeys = new(StringComparer.Ordinal)
    {
        "title",
        "description",
        "rejection_reason",
        "reason",
        "display_name",
        "email",
        "phone",
        "phone_number",
        "work_email",
        "full_name",
    };

    public static void Validate(SharedAuditEventAppendRequest request)
    {
        switch (request.ActionCode)
        {
            case TaskManagementAuditCodes.TaskCreated:
                ValidateTaskCreated(request);
                break;
            case TaskManagementAuditCodes.TaskUpdated:
                ValidateTaskUpdated(request);
                break;
            case TaskManagementAuditCodes.TaskCancelled:
            case TaskManagementAuditCodes.TaskArchived:
            case TaskManagementAuditCodes.TaskRestored:
                ValidateTaskLifecycle(request);
                break;
            case TaskManagementAuditCodes.TaskAssignmentAccepted:
            case TaskManagementAuditCodes.TaskAssignmentRejected:
            case TaskManagementAuditCodes.TaskAssignmentStarted:
            case TaskManagementAuditCodes.TaskAssignmentCompleted:
            case TaskManagementAuditCodes.TaskAssignmentWithdrawn:
            case TaskManagementAuditCodes.TaskAssignmentReplaced:
                ValidateAssignmentTransition(request);
                break;
            case TaskManagementAuditCodes.TaskCreateDenied:
            case TaskManagementAuditCodes.TaskManageDenied:
            case TaskManagementAuditCodes.TaskCancelDenied:
            case TaskManagementAuditCodes.TaskAssignmentTransitionDenied:
                ValidateDenied(request);
                break;
            default:
                throw new ArgumentException(
                    $"Unsupported Task Management audit action '{request.ActionCode}'.",
                    nameof(request));
        }
    }

    private static void ValidateTaskCreated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureResource(request, TaskManagementAuditCodes.ResourceTypeTask);
        if (request.BeforeSnapshot is not null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("TaskCreated requires only an after snapshot.", nameof(request));
        }

        ValidateSafeSnapshot(request.AfterSnapshot, SafeTaskKeys, requireChangedFields: false);
    }

    private static void ValidateTaskUpdated(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureResource(request, TaskManagementAuditCodes.ResourceTypeTask);
        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException("TaskUpdated requires before and after snapshots.", nameof(request));
        }

        ValidateSafeSnapshot(request.BeforeSnapshot, SafeTaskKeys, requireChangedFields: false);
        ValidateSafeSnapshot(request.AfterSnapshot, SafeTaskUpdatedKeys, requireChangedFields: true);
    }

    private static void ValidateTaskLifecycle(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureResource(request, TaskManagementAuditCodes.ResourceTypeTask);
        if (request.BeforeSnapshot is null || request.AfterSnapshot is null)
        {
            throw new ArgumentException($"{request.ActionCode} requires before and after snapshots.", nameof(request));
        }

        ValidateSafeSnapshot(request.BeforeSnapshot, SafeTaskKeys, requireChangedFields: false);
        ValidateSafeSnapshot(request.AfterSnapshot, SafeTaskKeys, requireChangedFields: false);
    }

    private static void ValidateAssignmentTransition(SharedAuditEventAppendRequest request)
    {
        EnsureSucceeded(request);
        EnsureResource(request, TaskManagementAuditCodes.ResourceTypeAssignment);
        if (request.AfterSnapshot is null)
        {
            throw new ArgumentException($"{request.ActionCode} requires an after snapshot.", nameof(request));
        }

        if (request.BeforeSnapshot is not null)
        {
            ValidateSafeSnapshot(request.BeforeSnapshot, SafeAssignmentKeys, requireChangedFields: false);
        }

        ValidateSafeSnapshot(request.AfterSnapshot, SafeAssignmentKeys, requireChangedFields: false);
    }

    private static void ValidateDenied(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Denied, StringComparison.Ordinal))
        {
            throw new ArgumentException("Denial audits must use the Denied outcome.", nameof(request));
        }

        if (request.BeforeSnapshot is not null ||
            request.AfterSnapshot is not null ||
            request.SnapshotSchemaVersion is not null)
        {
            throw new ArgumentException("Denial audits must not include snapshots.", nameof(request));
        }
    }

    private static void EnsureSucceeded(SharedAuditEventAppendRequest request)
    {
        if (!string.Equals(request.Outcome, SharedAuditOutcomes.Succeeded, StringComparison.Ordinal))
        {
            throw new ArgumentException("Success audits must use the Succeeded outcome.", nameof(request));
        }

        if (request.SnapshotSchemaVersion != TaskManagementAuditCodes.SnapshotSchemaVersion)
        {
            throw new ArgumentException("Task Management snapshots must use schema version 1.", nameof(request));
        }
    }

    private static void EnsureResource(SharedAuditEventAppendRequest request, string expectedType)
    {
        if (!string.Equals(request.ResourceType, expectedType, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Task Management action '{request.ActionCode}' requires resource type '{expectedType}'.",
                nameof(request));
        }

        if (request.ResourceId is null || request.ResourceId == Guid.Empty)
        {
            throw new ArgumentException("A resource id is required.", nameof(request));
        }
    }

    private static void ValidateSafeSnapshot(
        JsonDocument snapshot,
        HashSet<string> allowedKeys,
        bool requireChangedFields)
    {
        if (snapshot.RootElement.ValueKind != JsonValueKind.Object)
        {
            throw new ArgumentException("Audit snapshots must be JSON objects.");
        }

        var seenChangedFields = false;
        foreach (var property in snapshot.RootElement.EnumerateObject())
        {
            if (ForbiddenKeys.Contains(property.Name) ||
                property.Name.Contains("title", StringComparison.OrdinalIgnoreCase) ||
                property.Name.Contains("description", StringComparison.OrdinalIgnoreCase) ||
                property.Name.Contains("reason", StringComparison.OrdinalIgnoreCase) ||
                property.Name.Contains("email", StringComparison.OrdinalIgnoreCase) ||
                property.Name.Contains("phone", StringComparison.OrdinalIgnoreCase) ||
                property.Name.Contains("name", StringComparison.OrdinalIgnoreCase))
            {
                // has_description and *_employee_id / *_name-free keys are allowed via allowlist only.
                if (!allowedKeys.Contains(property.Name))
                {
                    throw new ArgumentException($"Forbidden audit snapshot field '{property.Name}'.");
                }
            }

            if (!allowedKeys.Contains(property.Name))
            {
                throw new ArgumentException($"Unexpected audit snapshot field '{property.Name}'.");
            }

            if (string.Equals(property.Name, "changed_fields", StringComparison.Ordinal))
            {
                seenChangedFields = true;
                if (property.Value.ValueKind != JsonValueKind.Array)
                {
                    throw new ArgumentException("changed_fields must be an array.");
                }

                foreach (var item in property.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String ||
                        item.GetString() is not string code ||
                        !ChangedFieldCodes.Contains(code))
                    {
                        throw new ArgumentException("changed_fields contains an invalid code.");
                    }
                }
            }
        }

        if (requireChangedFields && !seenChangedFields)
        {
            throw new ArgumentException("TaskUpdated after snapshot requires changed_fields.");
        }
    }
}
