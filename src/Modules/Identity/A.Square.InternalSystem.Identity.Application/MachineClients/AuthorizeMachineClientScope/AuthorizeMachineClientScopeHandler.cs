using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.AuthorizeMachineClientScope;

public interface IAuthorizeMachineClientScope
{
    Task<bool> ExecuteAsync(Guid machineClientId, string requiredScope, CancellationToken cancellationToken);
}

public sealed class AuthorizeMachineClientScopeHandler(IMachineClientStore machineClients)
    : IAuthorizeMachineClientScope
{
    public async Task<bool> ExecuteAsync(
        Guid machineClientId,
        string requiredScope,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requiredScope);
        var scopes = await machineClients.ListScopesAsync(machineClientId, cancellationToken);
        return scopes.Contains(requiredScope, StringComparer.Ordinal);
    }
}
