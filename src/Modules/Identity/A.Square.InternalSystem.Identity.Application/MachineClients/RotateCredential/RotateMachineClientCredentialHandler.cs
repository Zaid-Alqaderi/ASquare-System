using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;

/// <summary>
/// <c>RevokeExisting</c> (default) invalidates every current credential at once. With <c>false</c> the new credential is
/// added next to the old ones, so a consumer that still holds the old secret keeps working until the operator revokes it.
/// <c>PerformedByEmployeeId</c> is display metadata only (the parent's <c>LastRotatedByEmployeeId</c>) for the Secret
/// Management UI; it does not change who the rotation is audited as (still the machine client itself, D-028).
/// </summary>
public sealed record RotateMachineClientCredentialCommand(
    string ClientId,
    bool RevokeExisting = true,
    Guid? PerformedByEmployeeId = null);

public sealed record RotateMachineClientCredentialResult(Guid CredentialId, string Secret);

public interface IRotateMachineClientCredential
{
    Task<IdentityResult<RotateMachineClientCredentialResult>> ExecuteAsync(
        RotateMachineClientCredentialCommand command,
        CancellationToken cancellationToken);
}

public sealed class RotateMachineClientCredentialHandler(
    IIdentityUnitOfWork unitOfWork,
    IIdentityAuditWriter audit,
    IMachineClientStore machineClients,
    IMachineClientSecretHasher hasher,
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
        if (command.RevokeExisting)
        {
            foreach (var existing in await machineClients.ListActiveCredentialsAsync(client.Id, cancellationToken))
            {
                existing.RevokedAt = now;
            }
        }

        var secret = tokens.Generate();
        var credential = new MachineClientCredential
        {
            Id = Guid.NewGuid(),
            MachineClientId = client.Id,
            SecretHash = hasher.Hash(secret),
            CreatedAt = now,
            VersionNumber = await machineClients.NextCredentialVersionAsync(client.Id, cancellationToken),
            SecretPrefix = secret[..Math.Min(8, secret.Length)],
        };
        await machineClients.AddCredentialAsync(credential, cancellationToken);
        client.UpdatedAt = now;
        client.LastRotatedAt = now;
        client.LastRotatedByEmployeeId = command.PerformedByEmployeeId;
        await audit.RecordAsync(
            new IdentityAuditEvent(
                client.Id,
                IdentityAuditCodes.MachineClientCredentialRotated,
                Denied: false,
                Actor: IdentityAuditActor.MachineClient,
                ResourceId: credential.Id),
            cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return IdentityResult<RotateMachineClientCredentialResult>.Success(
            new RotateMachineClientCredentialResult(credential.Id, secret));
    }
}
