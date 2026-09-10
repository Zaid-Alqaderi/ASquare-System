using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

public static class IdentityEmployeeFactory
{
    public static Employee CreateActive(
        string email,
        string firstName,
        string lastName,
        DateTimeOffset now,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var trimmedEmail = email.Trim().ToLowerInvariant();
        return new Employee
        {
            Id = id ?? Guid.NewGuid(),
            Email = trimmedEmail,
            NormalizedEmail = IdentityEmail.Normalize(trimmedEmail),
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            Status = EmployeeStatus.Active,
            AuthenticationVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    public static EmployeeCredential CreateCredential(
        Guid employeeId,
        string passwordHash,
        DateTimeOffset now,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        return new EmployeeCredential
        {
            Id = id ?? Guid.NewGuid(),
            EmployeeId = employeeId,
            PasswordHash = passwordHash,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}
