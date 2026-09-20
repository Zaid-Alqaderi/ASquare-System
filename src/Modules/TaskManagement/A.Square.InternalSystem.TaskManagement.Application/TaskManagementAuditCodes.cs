namespace A.Square.InternalSystem.TaskManagement.Application;

public static class TaskManagementAuditCodes
{
    public const string ModuleCode = "TaskManagement";
    public const string ResourceTypeTask = "Task";
    public const string ResourceTypeAssignment = "TaskAssignment";
    public const int SnapshotSchemaVersion = 1;

    public const string TaskCreated = "TaskCreated";
    public const string TaskUpdated = "TaskUpdated";
    public const string TaskCancelled = "TaskCancelled";
    public const string TaskArchived = "TaskArchived";
    public const string TaskRestored = "TaskRestored";
    public const string TaskAssignmentAccepted = "TaskAssignmentAccepted";
    public const string TaskAssignmentRejected = "TaskAssignmentRejected";
    public const string TaskAssignmentStarted = "TaskAssignmentStarted";
    public const string TaskAssignmentCompleted = "TaskAssignmentCompleted";
    public const string TaskAssignmentWithdrawn = "TaskAssignmentWithdrawn";
    public const string TaskAssignmentReplaced = "TaskAssignmentReplaced";

    public const string TaskCreateDenied = "TaskCreateDenied";
    public const string TaskManageDenied = "TaskManageDenied";
    public const string TaskCancelDenied = "TaskCancelDenied";
    public const string TaskAssignmentTransitionDenied = "TaskAssignmentTransitionDenied";
}
