using A.Square.InternalSystem.Identity.Domain.Credentials;

namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityLockoutPolicy
{
    public const int FailuresPerStage = 5;

    public static bool IsTemporarilyLockedOut(EmployeeCredential credential, DateTimeOffset now) =>
        !credential.IsLocked && credential.IsTemporarilyLockedOut(now);

    /// <summary>Counts a failed password or MFA attempt. Returns true when it escalated the lockout level.</summary>
    public static bool RecordFailedAttempt(EmployeeCredential credential, DateTimeOffset now)
    {
        credential.FailedLoginCount++;
        if (credential.FailedLoginCount < FailuresPerStage)
        {
            credential.UpdatedAt = now;
            return false;
        }

        credential.FailedLoginCount = 0;
        credential.LockoutLevel++;
        credential.LockoutUntil = credential.LockoutLevel switch
        {
            1 => now.AddMinutes(10),
            2 => now.AddHours(1),
            3 => now.AddHours(4),
            _ => null,
        };

        if (credential.LockoutLevel >= EmployeeCredential.PermanentLockoutLevel)
        {
            credential.LockoutLevel = EmployeeCredential.PermanentLockoutLevel;
        }

        credential.UpdatedAt = now;
        return true;
    }

    public static void ClearFailures(EmployeeCredential credential, DateTimeOffset now)
    {
        credential.FailedLoginCount = 0;
        credential.LockoutLevel = 0;
        credential.LockoutUntil = null;
        credential.UpdatedAt = now;
    }
}
