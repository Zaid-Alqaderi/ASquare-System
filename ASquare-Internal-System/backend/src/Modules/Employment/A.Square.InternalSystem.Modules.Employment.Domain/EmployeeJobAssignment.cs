using A.Square.InternalSystem.Foundation.Domain;

namespace A.Square.InternalSystem.Modules.Employment.Domain;

public sealed class EmployeeJobAssignment
{
    private EmployeeJobAssignment()
    {
    }

    public EmployeeJobAssignment(
        Guid id,
        Guid employeeId,
        string jobTitle,
        DateTimeOffset startedAt,
        string changeReason,
        Guid assignedByEmployeeId)
    {
        Id = id;
        EmployeeId = employeeId;
        JobTitle = jobTitle;
        StartedAt = startedAt;
        ChangeReason = changeReason;
        AssignedByEmployeeId = assignedByEmployeeId;
        CreatedAt = startedAt;
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public string JobTitle { get; private set; } = null!;

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? EndedAt { get; private set; }

    public string ChangeReason { get; private set; } = null!;

    public Guid AssignedByEmployeeId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public Employee Employee { get; private set; } = null!;

    public void End(DateTimeOffset endedAt)
    {
        if (EndedAt is null)
        {
            if (endedAt <= StartedAt)
            {
                throw new InvalidOperationException("A job assignment must end after it starts.");
            }

            EndedAt = endedAt;
        }
    }
}
