using A.Square.InternalSystem.Identity.Domain.Employees;

namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityLockoutPolicy
{
    public const int FailuresPerStage = 5;

    public static bool IsTemporarilyLockedOut(Employee employee, DateTimeOffset now) =>
        employee.Status == EmployeeStatus.Active
        && employee.LockoutUntil.HasValue
        && employee.LockoutUntil.Value > now;

    public static void RecordFailedPasswordAttempt(Employee employee, DateTimeOffset now)
    {
        employee.FailedLoginCount++;
        if (employee.FailedLoginCount < FailuresPerStage)
        {
            employee.UpdatedAt = now;
            return;
        }

        employee.FailedLoginCount = 0;
        employee.LockoutLevel++;
        employee.LockoutUntil = employee.LockoutLevel switch
        {
            1 => now.AddMinutes(10),
            2 => now.AddHours(1),
            3 => now.AddHours(4),
            _ => null,
        };

        if (employee.LockoutLevel >= 4)
        {
            employee.LockoutLevel = 4;
            employee.Status = EmployeeStatus.Locked;
        }

        employee.UpdatedAt = now;
    }

    public static void ClearFailures(Employee employee, DateTimeOffset now)
    {
        employee.FailedLoginCount = 0;
        employee.LockoutLevel = 0;
        employee.LockoutUntil = null;
        employee.UpdatedAt = now;
    }
}
