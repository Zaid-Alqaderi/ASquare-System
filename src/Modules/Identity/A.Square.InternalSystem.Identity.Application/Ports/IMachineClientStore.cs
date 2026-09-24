using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IMachineClientStore
{
    Task<MachineClient?> GetByClientIdAsync(string clientId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MachineClientCredential>> ListActiveCredentialsAsync(Guid machineClientId, CancellationToken cancellationToken);
    Task AddCredentialAsync(MachineClientCredential credential, CancellationToken cancellationToken);
    Task<MachineClientCredential?> GetCredentialByIdAsync(Guid credentialId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> ListScopesAsync(Guid machineClientId, CancellationToken cancellationToken);
}
