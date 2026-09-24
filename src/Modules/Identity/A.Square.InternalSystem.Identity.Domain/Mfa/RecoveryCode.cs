namespace A.Square.InternalSystem.Identity.Domain.Mfa;

public sealed class RecoveryCode
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UsedAt { get; set; }
}
