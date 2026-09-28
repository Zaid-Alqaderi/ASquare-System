using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.Ports;

public interface IMachineClientStore
{
    Task<MachineClient?> GetByClientIdAsync(string clientId, CancellationToken cancellationToken);
    Task<MachineClient?> GetByIdAsync(Guid machineClientId, CancellationToken cancellationToken);
    Task<IReadOnlyList<MachineClientCredential>> ListActiveCredentialsAsync(Guid machineClientId, CancellationToken cancellationToken);
    Task AddCredentialAsync(MachineClientCredential credential, CancellationToken cancellationToken);
    Task<MachineClientCredential?> GetCredentialByIdAsync(Guid credentialId, CancellationToken cancellationToken);
    Task<IReadOnlyList<string>> ListScopesAsync(Guid machineClientId, CancellationToken cancellationToken);

    /// <summary>Secret Management: creates a new credential identity (the parent row).</summary>
    Task AddAsync(MachineClient client, CancellationToken cancellationToken);

    /// <summary>Secret Management: credentials in one category, newest first, optionally filtered by a case-insensitive name/consumer search.</summary>
    Task<IReadOnlyList<MachineClient>> ListAsync(
        MachineClientCategory category,
        string? search,
        CancellationToken cancellationToken);

    /// <summary>Secret Management: every credential version ever issued for a client (history), newest first.</summary>
    Task<IReadOnlyList<MachineClientCredential>> ListAllCredentialsAsync(Guid machineClientId, CancellationToken cancellationToken);

    /// <summary>The version number the next credential for this client should use (1 for the first).</summary>
    Task<int> NextCredentialVersionAsync(Guid machineClientId, CancellationToken cancellationToken);
}
