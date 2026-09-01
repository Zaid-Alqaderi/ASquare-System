namespace A.Square.InternalSystem.Modules.Employment.Application;

public sealed class EmploymentValidationException(string message) : Exception(message);

public sealed class EmploymentAccessDeniedException : Exception
{
    public EmploymentAccessDeniedException()
        : base("Only the active CEO may use the Employment Portal.")
    {
    }
}

public sealed class EmploymentNotFoundException : Exception
{
    public EmploymentNotFoundException()
        : base("The requested employee or employment record was not found.")
    {
    }
}

public sealed class EmploymentConcurrencyException : Exception
{
    public EmploymentConcurrencyException()
        : base("The employment record changed before this operation completed.")
    {
    }
}

public sealed class EmploymentPrerequisiteException(string message) : Exception(message);

public sealed class EmploymentDependencyUnavailableException(string message) : Exception(message);
