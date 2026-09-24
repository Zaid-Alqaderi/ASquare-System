namespace A.Square.InternalSystem.Identity.Domain.MachineClients;

public sealed class MachineClientCredential
{
    public Guid Id { get; set; }
    public Guid MachineClientId { get; set; }
    public string SecretHash { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}
