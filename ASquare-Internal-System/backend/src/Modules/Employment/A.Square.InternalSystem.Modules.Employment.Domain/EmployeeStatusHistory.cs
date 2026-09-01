using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Domain;

public sealed class EmployeeStatusHistory
{
    private EmployeeStatusHistory()
    {
    }

    public EmployeeStatusHistory(
        Guid id,
        Guid employeeId,
        EmploymentStatus? previousStatus,
        EmploymentStatus newStatus,
        string? reason,
        Guid changedByEmployeeId,
        DateTimeOffset changedAt,
        Guid operationId)
    {
        Id = id;
        EmployeeId = employeeId;
        PreviousStatus = previousStatus;
        NewStatus = newStatus;
        Reason = reason;
        ChangedByEmployeeId = changedByEmployeeId;
        ChangedAt = changedAt;
        OperationId = operationId;
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public EmploymentStatus? PreviousStatus { get; private set; }

    public EmploymentStatus NewStatus { get; private set; }

    public string? Reason { get; private set; }

    public Guid ChangedByEmployeeId { get; private set; }

    public DateTimeOffset ChangedAt { get; private set; }

    public Guid OperationId { get; private set; }

    public Employee Employee { get; private set; } = null!;
}
