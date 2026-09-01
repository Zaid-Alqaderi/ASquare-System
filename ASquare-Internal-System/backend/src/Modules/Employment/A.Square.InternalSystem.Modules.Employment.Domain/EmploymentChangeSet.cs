using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Domain;

public sealed class EmploymentChangeSet
{
    private EmploymentChangeSet()
    {
    }

    public EmploymentChangeSet(
        Guid id,
        Guid targetEmployeeId,
        EmploymentChangeOperationType operationType,
        Guid performedByEmployeeId,
        string reason,
        string? beforeSnapshot,
        string? afterSnapshot,
        Guid correlationId,
        DateTimeOffset performedAt)
    {
        Id = id;
        TargetEmployeeId = targetEmployeeId;
        OperationType = operationType;
        PerformedByEmployeeId = performedByEmployeeId;
        Reason = reason;
        BeforeSnapshot = beforeSnapshot;
        AfterSnapshot = afterSnapshot;
        CorrelationId = correlationId;
        PerformedAt = performedAt;
    }

    public Guid Id { get; private set; }

    public Guid TargetEmployeeId { get; private set; }

    public EmploymentChangeOperationType OperationType { get; private set; }

    public Guid PerformedByEmployeeId { get; private set; }

    public string Reason { get; private set; } = null!;

    public string? BeforeSnapshot { get; private set; }

    public string? AfterSnapshot { get; private set; }

    public Guid CorrelationId { get; private set; }

    public DateTimeOffset PerformedAt { get; private set; }

    public Employee TargetEmployee { get; private set; } = null!;

    public Employee PerformedByEmployee { get; private set; } = null!;
}
