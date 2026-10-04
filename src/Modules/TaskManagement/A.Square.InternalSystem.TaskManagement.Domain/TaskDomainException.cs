namespace A.Square.InternalSystem.TaskManagement.Domain;

public sealed class TaskDomainException : Exception
{
    public TaskDomainException(string message)
        : base(message)
    {
    }
}
