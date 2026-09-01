namespace A.Square.InternalSystem.Modules.Tasks.Application;

public sealed class TaskValidationException(string message) : Exception(message);

public sealed class TaskAccessDeniedException : Exception
{
    public TaskAccessDeniedException()
        : base("The authenticated employee cannot perform this task operation.")
    {
    }
}

public sealed class TaskNotFoundException : Exception
{
    public TaskNotFoundException()
        : base("The requested task was not found.")
    {
    }
}

public sealed class TaskConcurrencyException : Exception
{
    public TaskConcurrencyException()
        : base("The task changed before this operation completed.")
    {
    }
}

public sealed class TaskDependencyUnavailableException(string message) : Exception(message);
