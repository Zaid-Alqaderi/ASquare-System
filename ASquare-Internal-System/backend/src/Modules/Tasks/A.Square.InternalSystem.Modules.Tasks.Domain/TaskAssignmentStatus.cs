namespace A.Square.InternalSystem.Modules.Tasks.Domain;

public enum TaskAssignmentStatus
{
    PendingAcceptance = 0,
    Accepted = 1,
    InProgress = 2,
    Completed = 3,
    Rejected = 4,
    Withdrawn = 5,
    Replaced = 6,
}
