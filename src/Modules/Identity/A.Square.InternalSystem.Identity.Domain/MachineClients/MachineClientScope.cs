namespace A.Square.InternalSystem.Identity.Domain.MachineClients;

public sealed class MachineClientScope
{
    public Guid Id { get; set; }
    public Guid MachineClientId { get; set; }
    public string Scope { get; set; } = string.Empty;
    public DateTimeOffset GrantedAt { get; set; }
}
