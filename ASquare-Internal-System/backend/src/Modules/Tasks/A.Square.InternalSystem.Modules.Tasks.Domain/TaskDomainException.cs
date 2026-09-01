namespace A.Square.InternalSystem.Modules.Tasks.Domain;

public sealed class TaskDomainException(string message) : InvalidOperationException(message);
