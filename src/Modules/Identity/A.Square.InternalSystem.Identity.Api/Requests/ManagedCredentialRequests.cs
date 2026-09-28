using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Api.Requests;

public sealed record CreateManagedCredentialRequest(
    MachineClientCategory Category,
    string Name,
    string? Description,
    string? Consumer,
    string? Notes,
    DateTimeOffset? ExpiresAt);
