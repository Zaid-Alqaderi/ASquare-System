namespace A.Square.InternalSystem.TaskManagement.Domain;

public static class TaskDerivedStatus
{
    public static string CalculateWorkflow(TaskItem task, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(task);
        _ = now;

        if (task.CancelledAt is not null)
        {
            return TaskWorkflowStatuses.Cancelled;
        }

        var active = task.Assignments
            .Where(assignment => TaskAssignmentStatuses.IsActive(assignment.Status))
            .ToArray();

        if (active.Length > 0 &&
            active.All(assignment =>
                string.Equals(assignment.Status, TaskAssignmentStatuses.Completed, StringComparison.Ordinal)))
        {
            return TaskWorkflowStatuses.Completed;
        }

        if (active.Any(assignment =>
                string.Equals(assignment.Status, TaskAssignmentStatuses.Rejected, StringComparison.Ordinal)))
        {
            return TaskWorkflowStatuses.Rejected;
        }

        if (active.Any(assignment =>
                string.Equals(assignment.Status, TaskAssignmentStatuses.InProgress, StringComparison.Ordinal)))
        {
            return TaskWorkflowStatuses.InProgress;
        }

        if (active.Any(assignment =>
                string.Equals(assignment.Status, TaskAssignmentStatuses.Accepted, StringComparison.Ordinal)))
        {
            return TaskWorkflowStatuses.Accepted;
        }

        return TaskWorkflowStatuses.PendingAcceptance;
    }

    public static string CalculateAssignmentTimeline(
        TaskAssignment assignment,
        DateTimeOffset deadlineAt,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(assignment);

        if (string.Equals(assignment.Status, TaskAssignmentStatuses.Completed, StringComparison.Ordinal) &&
            assignment.CompletedAt is not null)
        {
            return assignment.CompletedAt.Value <= deadlineAt
                ? TaskTimelineStatuses.CompletedOnTime
                : TaskTimelineStatuses.CompletedLate;
        }

        return now <= deadlineAt ? TaskTimelineStatuses.OnTrack : TaskTimelineStatuses.Overdue;
    }

    public static string CalculateOverallTimeline(
        TaskItem task,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(task);

        var active = task.Assignments
            .Where(assignment => TaskAssignmentStatuses.IsActive(assignment.Status))
            .ToArray();

        if (active.Length > 0 &&
            active.All(assignment =>
                string.Equals(assignment.Status, TaskAssignmentStatuses.Completed, StringComparison.Ordinal) &&
                assignment.CompletedAt is not null))
        {
            return active.All(assignment => assignment.CompletedAt!.Value <= task.DeadlineAt)
                ? TaskTimelineStatuses.CompletedOnTime
                : TaskTimelineStatuses.CompletedLate;
        }

        return now <= task.DeadlineAt ? TaskTimelineStatuses.OnTrack : TaskTimelineStatuses.Overdue;
    }

    public static bool HasUnresolvedAssignments(TaskItem task) =>
        task.Assignments.Any(assignment => TaskAssignmentStatuses.IsUnresolved(assignment.Status));

    public static int CountUnresolvedAssignments(TaskItem task) =>
        task.Assignments.Count(assignment => TaskAssignmentStatuses.IsUnresolved(assignment.Status));
}
