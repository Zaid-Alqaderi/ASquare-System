namespace A.Square.InternalSystem.Identity.Domain.Sessions;

public sealed class EmployeeSession
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public long BoundAuthenticationVersion { get; set; }
    public string RefreshHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset FamilyStartedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset LastActivityAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public Guid? ReplacedBySessionId { get; set; }
}
