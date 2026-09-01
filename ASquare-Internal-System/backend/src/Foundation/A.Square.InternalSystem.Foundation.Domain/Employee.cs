namespace A.Square.InternalSystem.Foundation.Domain;

/// <summary>
/// Shared employee identity and lifecycle foundation used by internal modules.
/// </summary>
public sealed class Employee
{
    private Employee()
    {
    }

    public Employee(
        Guid id,
        string employeeNumber,
        string displayName,
        string workEmail,
        EmploymentStatus employmentStatus,
        DateTimeOffset hiredAt,
        Guid? createdByEmployeeId,
        DateTimeOffset createdAt)
    {
        Id = id;
        EmployeeNumber = employeeNumber;
        DisplayName = displayName;
        WorkEmail = workEmail;
        EmploymentStatus = employmentStatus;
        HiredAt = hiredAt;
        CreatedByEmployeeId = createdByEmployeeId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = 1;
    }

    public Guid Id { get; private set; }

    public string EmployeeNumber { get; private set; } = null!;

    public string DisplayName { get; private set; } = null!;

    public string WorkEmail { get; private set; } = null!;

    public EmploymentStatus EmploymentStatus { get; private set; }

    public DateTimeOffset HiredAt { get; private set; }

    public DateTimeOffset? ActivatedAt { get; private set; }

    public DateTimeOffset? DeactivatedAt { get; private set; }

    public Guid? CreatedByEmployeeId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public long RowVersion { get; private set; }

    public void Activate(DateTimeOffset activatedAt)
    {
        if (EmploymentStatus == EmploymentStatus.Active)
        {
            return;
        }

        if (EmploymentStatus is not (EmploymentStatus.PendingOnboarding or EmploymentStatus.Deactivated))
        {
            throw new InvalidOperationException("Only pending or deactivated employees can be activated.");
        }

        EmploymentStatus = EmploymentStatus.Active;
        ActivatedAt ??= activatedAt;
        UpdatedAt = activatedAt;
        RowVersion++;
    }

    public void Deactivate(DateTimeOffset deactivatedAt)
    {
        if (EmploymentStatus == EmploymentStatus.Deactivated)
        {
            return;
        }

        if (EmploymentStatus is not (EmploymentStatus.PendingOnboarding or EmploymentStatus.Active))
        {
            throw new InvalidOperationException("Only pending or active employees can be deactivated.");
        }

        EmploymentStatus = EmploymentStatus.Deactivated;
        DeactivatedAt = deactivatedAt;
        UpdatedAt = deactivatedAt;
        RowVersion++;
    }

    public void Touch(DateTimeOffset updatedAt)
    {
        UpdatedAt = updatedAt;
        RowVersion++;
    }
}
