namespace A.Square.InternalSystem.Identity.Domain.Workers;

public sealed class Worker
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string SecretHash { get; set; } = string.Empty;
    public string? PreviousSecretHash { get; set; }
    public DateTimeOffset? PreviousSecretExpiresAt { get; set; }
    public WorkerStatus Status { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? DisabledAt { get; set; }
}
