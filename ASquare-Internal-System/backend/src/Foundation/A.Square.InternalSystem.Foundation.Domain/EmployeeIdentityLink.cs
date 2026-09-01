namespace A.Square.InternalSystem.Foundation.Domain;

/// <summary>
/// Links an authenticated external subject to a local employee.
/// The external provider owns authentication; this record owns only the local link.
/// </summary>
public sealed class EmployeeIdentityLink
{
    private EmployeeIdentityLink()
    {
    }

    public EmployeeIdentityLink(
        Guid id,
        Guid employeeId,
        string identityProvider,
        string? tenantId,
        string subjectId,
        DateTimeOffset linkedAt,
        Guid? linkedByEmployeeId)
    {
        Id = id;
        EmployeeId = employeeId;
        IdentityProvider = identityProvider;
        TenantId = tenantId;
        SubjectId = subjectId;
        LinkedAt = linkedAt;
        LinkedByEmployeeId = linkedByEmployeeId;
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public string IdentityProvider { get; private set; } = null!;

    public string? TenantId { get; private set; }

    public string SubjectId { get; private set; } = null!;

    public DateTimeOffset LinkedAt { get; private set; }

    public DateTimeOffset? UnlinkedAt { get; private set; }

    public Guid? LinkedByEmployeeId { get; private set; }

    public Employee Employee { get; private set; } = null!;
}
