namespace A.Square.InternalSystem.Identity.Domain.Employees;

public sealed class Employee
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public EmployeeStatus Status { get; set; }
    public Guid? DepartmentId { get; set; }
    public long AuthenticationVersion { get; set; }
    public bool MfaEnabled { get; set; }
    public int FailedLoginCount { get; set; }
    public int LockoutLevel { get; set; }
    public DateTimeOffset? LockoutUntil { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset? OffboardedAt { get; set; }
}
