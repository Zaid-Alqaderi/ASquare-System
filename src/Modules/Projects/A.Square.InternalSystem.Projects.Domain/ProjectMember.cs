namespace A.Square.InternalSystem.Projects.Domain;

public sealed class ProjectMember
{
    private ProjectMember()
    {
    }

    public ProjectMember(Guid projectId, Guid employeeId, string role)
    {
        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("A project id is required.", nameof(projectId));
        }

        if (employeeId == Guid.Empty)
        {
            throw new ArgumentException("An employee id is required.", nameof(employeeId));
        }

        if (!ProjectMemberRoles.All.Contains(role))
        {
            throw new ArgumentException("Project member role is invalid.", nameof(role));
        }

        ProjectId = projectId;
        EmployeeId = employeeId;
        Role = role;
    }

    public Guid ProjectId { get; private set; }
    public Guid EmployeeId { get; private set; }
    public string Role { get; set; } = null!;

    /// <summary>
    /// Set when the member is removed. Membership is never hard-deleted; <c>ProjectMember</c> has a global query
    /// filter on <c>RemovedAt == null</c>, so reads see active members only unless they call <c>IgnoreQueryFilters()</c>.
    /// </summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    public bool IsActive => RemovedAt is null;

    public void Remove(DateTimeOffset removedAt)
    {
        RemovedAt ??= removedAt;
    }

    /// <summary>Re-adds a removed member. The primary key is (project, employee), so the removed row is reused.</summary>
    public void Reinstate(string role)
    {
        if (!ProjectMemberRoles.All.Contains(role))
        {
            throw new ArgumentException("Project member role is invalid.", nameof(role));
        }

        Role = role;
        RemovedAt = null;
    }
}
