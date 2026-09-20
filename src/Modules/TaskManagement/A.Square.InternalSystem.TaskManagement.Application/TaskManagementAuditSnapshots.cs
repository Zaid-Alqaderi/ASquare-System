using System.Text.Json;
using A.Square.InternalSystem.TaskManagement.Domain;

namespace A.Square.InternalSystem.TaskManagement.Application;

public static class TaskManagementAuditSnapshots
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static readonly string[] TaskChangedFieldCodes =
    [
        "title",
        "description",
        "priority",
        "deadline_at",
        "time_zone_id",
    ];

    public static JsonDocument BuildSafeTaskSnapshot(
        TaskItem task,
        DateTimeOffset now,
        IReadOnlyList<string>? changedFields = null)
    {
        ArgumentNullException.ThrowIfNull(task);
        var payload = new Dictionary<string, object?>
        {
            ["id"] = task.Id,
            ["priority"] = task.Priority,
            ["deadline_at"] = FormatInstant(task.DeadlineAt),
            ["time_zone_id"] = task.TimeZoneId,
            ["created_by_employee_id"] = task.CreatedByEmployeeId,
            ["created_at"] = FormatInstant(task.CreatedAt),
            ["updated_at"] = FormatInstant(task.UpdatedAt),
            ["cancelled_at"] = FormatInstant(task.CancelledAt),
            ["cancelled_by_employee_id"] = task.CancelledByEmployeeId,
            ["archived_at"] = FormatInstant(task.ArchivedAt),
            ["archived_by_employee_id"] = task.ArchivedByEmployeeId,
            ["is_archived"] = task.IsArchived,
            ["is_cancelled"] = task.IsCancelled,
            ["has_description"] = task.Description is not null,
            ["assignment_count"] = task.Assignments.Count,
            ["unresolved_assignment_count"] = TaskDerivedStatus.CountUnresolvedAssignments(task),
            ["workflow_status"] = TaskDerivedStatus.CalculateWorkflow(task, now),
            ["timeline_status"] = TaskDerivedStatus.CalculateOverallTimeline(task, now),
        };

        if (changedFields is not null)
        {
            payload["changed_fields"] = SortChangedFields(changedFields);
        }

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static JsonDocument BuildSafeAssignmentSnapshot(TaskAssignment assignment, Guid taskId)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        var payload = new Dictionary<string, object?>
        {
            ["id"] = assignment.Id,
            ["task_id"] = taskId,
            ["assignee_employee_id"] = assignment.AssigneeEmployeeId,
            ["assignee_department_id_snapshot"] = assignment.AssigneeDepartmentIdSnapshot,
            ["status"] = assignment.Status,
            ["assigned_by_employee_id"] = assignment.AssignedByEmployeeId,
            ["assigned_at"] = FormatInstant(assignment.AssignedAt),
            ["accepted_at"] = FormatInstant(assignment.AcceptedAt),
            ["started_at"] = FormatInstant(assignment.StartedAt),
            ["completed_at"] = FormatInstant(assignment.CompletedAt),
            ["rejected_at"] = FormatInstant(assignment.RejectedAt),
            ["withdrawn_at"] = FormatInstant(assignment.WithdrawnAt),
            ["withdrawn_by_employee_id"] = assignment.WithdrawnByEmployeeId,
            ["replacement_assignment_id"] = assignment.ReplacementAssignmentId,
            ["has_rejection_reason"] = assignment.RejectionReason is not null,
        };

        return JsonSerializer.SerializeToDocument(payload, SerializerOptions);
    }

    public static IReadOnlyList<string> SortChangedFields(IEnumerable<string> changedFields) =>
        changedFields
            .Distinct(StringComparer.Ordinal)
            .OrderBy(field => field, StringComparer.Ordinal)
            .ToArray();

    private static string? FormatInstant(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK");
}
