namespace A.Square.InternalSystem.Modules.Tasks.Domain;

public enum TaskWorkflowStatus
{
    PendingAcceptance = 0,
    Accepted = 1,
    InProgress = 2,
    Completed = 3,
    Rejected = 4,
    Cancelled = 5,
}
