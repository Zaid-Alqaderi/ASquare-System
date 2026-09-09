using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;

public sealed record RotateMachineClientCredentialCommand(string ClientId);

public sealed record RotateMachineClientCredentialResult(Guid CredentialId, string Secret);

public interface IRotateMachineClientCredential
{
    Task<IdentityResult<RotateMachineClientCredentialResult>> ExecuteAsync(
        RotateMachineClientCredentialCommand command,
        CancellationToken cancellationToken);
}

public sealed class RotateMachineClientCredentialHandler(
    IEmployeeStore employees,
    IMachineClientStore machineClients,
    IMachineClientCredentialVerifier verifier,
    ISecureTokenGenerator tokens,
    TimeProvider timeProvider) : IRotateMachineClientCredential
{
    public async Task<IdentityResult<RotateMachineClientCredentialResult>> ExecuteAsync(
        RotateMachineClientCredentialCommand command,
        CancellationToken cancellationToken)
    {
        var client = await machineClients.GetByClientIdAsync(command.ClientId, cancellationToken);
        if (client is null || client.Status != MachineClientStatus.Active)
        {
            return IdentityResult<RotateMachineClientCredentialResult>.Failure(
                IdentityErrorCodes.NotFound,
                "Machine client was not found.");
        }

        var now = timeProvider.GetUtcNow();
        foreach (var existing in await machineClients.ListActiveCredentialsAsync(client.Id, cancellationToken))
        {
            existing.RevokedAt = now;
        }

        var secret = tokens.Generate();
        var credential = new MachineClientCredential
        {
            Id = Guid.NewGuid(),
            MachineClientId = client.Id,
            SecretHash = verifier.Hash(secret),
            CreatedAt = now,
        };
        await machineClients.AddCredentialAsync(credential, cancellationToken);
        client.UpdatedAt = now;
        await employees.SaveChangesAsync(cancellationToken);
        return IdentityResult<RotateMachineClientCredentialResult>.Success(
            new RotateMachineClientCredentialResult(credential.Id, secret));
    }
}
