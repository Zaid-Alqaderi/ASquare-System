namespace A.Square.InternalSystem.Identity.Domain.Credentials;

/// <summary>
/// An employee's password credential and its credential-level security state (D-028). The employee
/// (<see cref="EmployeeId"/> is <c>employees.id</c>) and their employment status belong to Organization;
/// Identity owns only what it takes to prove who is signing in: the password, the authentication version
/// that sessions are bound to, MFA enablement, failed-attempt lockout and administrative suspension.
/// </summary>
public sealed class EmployeeCredential
{
    /// <summary>The lockout level at which the credential stays locked until an administrator restores it.</summary>
    public const int PermanentLockoutLevel = 4;

    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public long AuthenticationVersion { get; set; } = 1;
    public bool MfaEnabled { get; set; }
    public int FailedLoginCount { get; set; }
    public int LockoutLevel { get; set; }
    public DateTimeOffset? LockoutUntil { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset? SuspendedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>Locked after repeated failures until an administrator restores the credential.</summary>
    public bool IsLocked => LockoutLevel >= PermanentLockoutLevel;

    public bool IsSuspended => SuspendedAt is not null;

    public bool IsTemporarilyLockedOut(DateTimeOffset now) => LockoutUntil is { } until && until > now;
}
