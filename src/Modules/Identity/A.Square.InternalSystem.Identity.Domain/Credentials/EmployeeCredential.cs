namespace A.Square.InternalSystem.Identity.Domain.Credentials;

public sealed class EmployeeCredential
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string PasswordHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
