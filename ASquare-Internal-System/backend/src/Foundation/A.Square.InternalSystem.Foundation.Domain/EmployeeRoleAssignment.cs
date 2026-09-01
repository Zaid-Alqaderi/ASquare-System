namespace A.Square.InternalSystem.Foundation.Domain;

public sealed class EmployeeRoleAssignment
{
    private EmployeeRoleAssignment()
    {
    }

    public EmployeeRoleAssignment(
        Guid id,
        Guid employeeId,
        Guid roleId,
        DateTimeOffset startedAt,
        Guid? assignedByEmployeeId,
        string? reason,
        Guid? scopeDepartmentId = null)
    {
        Id = id;
        EmployeeId = employeeId;
        RoleId = roleId;
        ScopeDepartmentId = scopeDepartmentId;
        StartedAt = startedAt;
        AssignedByEmployeeId = assignedByEmployeeId;
        Reason = reason;
        CreatedAt = startedAt;
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid RoleId { get; private set; }

    public Guid? ScopeDepartmentId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public Guid? AssignedByEmployeeId { get; private set; }

    public string? Reason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Employee Employee { get; private set; } = null!;

    public Role Role { get; private set; } = null!;

    public void End(DateTimeOffset endedAt)
    {
        if (EndedAt is null)
        {
            if (endedAt <= StartedAt)
            {
                throw new InvalidOperationException("A role assignment must end after it starts.");
            }

            EndedAt = endedAt;
        }
    }
}
