namespace A.Square.InternalSystem.Identity.Domain.Mfa;

/// <summary>
/// Server-side record of an opaque MFA-login proof. Only the SHA-256 hash of the value is stored; the raw value is
/// handed to the browser once and looked up by hash on every check.
/// </summary>
public sealed class MfaPendingProofToken
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}
