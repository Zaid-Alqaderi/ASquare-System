using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.AuthenticateMachineClient;

public sealed record AuthenticateMachineClientCommand(string ClientId, string Secret);

public sealed record AuthenticateMachineClientResult(Guid MachineClientId, string ClientId, string Name);

public interface IAuthenticateMachineClient
{
    Task<IdentityResult<AuthenticateMachineClientResult>> ExecuteAsync(
        AuthenticateMachineClientCommand command,
        CancellationToken cancellationToken);
}

public sealed class AuthenticateMachineClientHandler(
    IMachineClientStore machineClients,
    IMachineClientSecretHasher hasher) : IAuthenticateMachineClient
{
    public async Task<IdentityResult<AuthenticateMachineClientResult>> ExecuteAsync(
        AuthenticateMachineClientCommand command,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.ClientId) || string.IsNullOrWhiteSpace(command.Secret))
        {
            return IdentityResult<AuthenticateMachineClientResult>.Failure(
                IdentityErrorCodes.Unauthorized,
                "Machine client authentication is required.");
        }

        var client = await machineClients.GetByClientIdAsync(command.ClientId, cancellationToken);
        if (client is null || client.Status != MachineClientStatus.Active)
        {
            return IdentityResult<AuthenticateMachineClientResult>.Failure(
                IdentityErrorCodes.InvalidCredentials,
                "The machine client credentials are invalid.");
        }

        var secretHash = hasher.Hash(command.Secret);
        var credentials = await machineClients.ListActiveCredentialsAsync(client.Id, cancellationToken);
        if (!credentials.Any(credential => hasher.AreEqual(secretHash, credential.SecretHash)))
        {
            return IdentityResult<AuthenticateMachineClientResult>.Failure(
                IdentityErrorCodes.InvalidCredentials,
                "The machine client credentials are invalid.");
        }

        return IdentityResult<AuthenticateMachineClientResult>.Success(
            new AuthenticateMachineClientResult(client.Id, client.ClientId, client.Name));
    }
}
