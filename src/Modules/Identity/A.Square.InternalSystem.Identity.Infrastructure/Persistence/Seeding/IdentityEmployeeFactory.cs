using A.Square.InternalSystem.Identity.Domain.Credentials;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

public static class IdentityEmployeeFactory
{
    public static EmployeeCredential CreateCredential(
        Guid employeeId,
        string passwordHash,
        DateTimeOffset now,
        Guid? id = null,
        bool mfaEnabled = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(passwordHash);
        return new EmployeeCredential
        {
            Id = id ?? Guid.NewGuid(),
            EmployeeId = employeeId,
            PasswordHash = passwordHash,
            AuthenticationVersion = 1,
            MfaEnabled = mfaEnabled,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}
