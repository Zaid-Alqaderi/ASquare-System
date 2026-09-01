using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Domain;

public sealed class OrganizationalGroupMembership
{
    private OrganizationalGroupMembership()
    {
    }

    public OrganizationalGroupMembership(
        Guid id,
        Guid organizationalGroupId,
        Guid employeeId,
        DateTimeOffset startedAt,
        Guid assignedByEmployeeId,
        string? reason)
    {
        Id = id;
        OrganizationalGroupId = organizationalGroupId;
        EmployeeId = employeeId;
        StartedAt = startedAt;
        AssignedByEmployeeId = assignedByEmployeeId;
        Reason = reason;
        CreatedAt = startedAt;
    }

    public Guid Id { get; private set; }

    public Guid OrganizationalGroupId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public Guid AssignedByEmployeeId { get; private set; }

    public string? Reason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public OrganizationalGroup OrganizationalGroup { get; private set; } = null!;

    public Employee Employee { get; private set; } = null!;

    public void End(DateTimeOffset endedAt)
    {
        if (EndedAt is null)
        {
            if (endedAt <= StartedAt)
            {
                throw new InvalidOperationException("A group membership must end after it starts.");
            }

            EndedAt = endedAt;
        }
    }
}
