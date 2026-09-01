namespace A.Square.InternalSystem.Foundation.Domain;

/// <summary>
/// Historical department membership. The active row is the authoritative task-scope relationship.
/// </summary>
public sealed class EmployeeDepartmentMembership
{
    private EmployeeDepartmentMembership()
    {
    }

    public EmployeeDepartmentMembership(
        Guid id,
        Guid employeeId,
        Guid departmentId,
        DateTimeOffset startedAt,
        Guid? assignedByEmployeeId,
        string? changeReason)
    {
        Id = id;
        EmployeeId = employeeId;
        DepartmentId = departmentId;
        StartedAt = startedAt;
        AssignedByEmployeeId = assignedByEmployeeId;
        ChangeReason = changeReason;
        CreatedAt = startedAt;
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid DepartmentId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public Guid? AssignedByEmployeeId { get; private set; }

    public string? ChangeReason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public void End(DateTimeOffset endedAt)
    {
        if (EndedAt is null)
        {
            if (endedAt <= StartedAt)
            {
                throw new InvalidOperationException("A department membership must end after it starts.");
            }

            EndedAt = endedAt;
        }
    }
}
