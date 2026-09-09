namespace A.Square.InternalSystem.Identity.Domain.Mfa;

public sealed class MfaEnrollment
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public MfaMethodType MethodType { get; set; }
    public string ProtectedSecret { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConfirmedAt { get; set; }
}
