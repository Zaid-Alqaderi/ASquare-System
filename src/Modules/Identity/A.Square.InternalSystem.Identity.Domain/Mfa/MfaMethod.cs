namespace A.Square.InternalSystem.Identity.Domain.Mfa;

public sealed class MfaMethod
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public MfaMethodType MethodType { get; set; }
    public string ProtectedSecret { get; set; } = string.Empty;
    public bool IsVerified { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
    public DateTimeOffset? DisabledAt { get; set; }
}
