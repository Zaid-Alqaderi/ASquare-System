namespace A.Square.InternalSystem.Identity.Domain.Mfa;

public sealed class MfaChallenge
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? EnrollmentId { get; set; }
    public MfaChallengePurpose Purpose { get; set; }
    public int FailedAttemptCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
