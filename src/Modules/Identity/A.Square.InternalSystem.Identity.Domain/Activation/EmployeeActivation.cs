namespace A.Square.InternalSystem.Identity.Domain.Activation;

public sealed class EmployeeActivation
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? ConsumedAt { get; set; }
}
