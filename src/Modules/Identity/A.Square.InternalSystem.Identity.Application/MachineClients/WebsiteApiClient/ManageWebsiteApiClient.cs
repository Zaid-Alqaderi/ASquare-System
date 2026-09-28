using A.Square.InternalSystem.Identity.Application.MachineClients.RevokeCredential;
using A.Square.InternalSystem.Identity.Application.MachineClients.RotateCredential;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.WebsiteApiClient;

/// <summary>What the Main Website panel may know about the BFF's machine client. Never a secret: only hashes are stored.</summary>
public sealed record WebsiteApiClientStatus(
    string ClientId,
    string Name,
    string Status,
    int ActiveCredentialCount,
    DateTimeOffset? LastRotatedAt);

/// <summary>The one moment a new secret exists in plain text: the response to a rotation. It is not stored or logged.</summary>
public sealed record WebsiteApiClientRotation(Guid CredentialId, string Secret, WebsiteApiClientStatus Client);

/// <summary>
/// The panel's view of the <c>main-website-api</c> machine client and nothing else: the panel cannot name another client.
/// Rotation and revocation reuse the existing machine-client handlers; this only composes them.
/// </summary>
public interface IManageWebsiteApiClient
{
    Task<IdentityResult<WebsiteApiClientStatus>> GetAsync(CancellationToken cancellationToken);

    /// <summary>Issues a new credential and keeps the old ones valid, so the BFF is not cut off before it has the new secret.</summary>
    Task<IdentityResult<WebsiteApiClientRotation>> RotateAsync(CancellationToken cancellationToken);

    /// <summary>Revokes every active credential except the newest.</summary>
    Task<IdentityResult<WebsiteApiClientStatus>> RevokePreviousAsync(CancellationToken cancellationToken);
}

public sealed class ManageWebsiteApiClientHandler(
    IMachineClientStore machineClients,
    IRotateMachineClientCredential rotate,
    IRevokeMachineClientCredential revoke) : IManageWebsiteApiClient
{
    public const string ClientId = "main-website-api";

    public async Task<IdentityResult<WebsiteApiClientStatus>> GetAsync(CancellationToken cancellationToken)
    {
        var client = await machineClients.GetByClientIdAsync(ClientId, cancellationToken);
        return client is null ? NotFound<WebsiteApiClientStatus>() : IdentityResult<WebsiteApiClientStatus>.Success(
            await StatusAsync(client, cancellationToken));
    }

    public async Task<IdentityResult<WebsiteApiClientRotation>> RotateAsync(CancellationToken cancellationToken)
    {
        var client = await machineClients.GetByClientIdAsync(ClientId, cancellationToken);
        if (client is null)
        {
            return NotFound<WebsiteApiClientRotation>();
        }

        var result = await rotate.ExecuteAsync(
            new RotateMachineClientCredentialCommand(ClientId, RevokeExisting: false),
            cancellationToken);
        if (!result.Succeeded)
        {
            return IdentityResult<WebsiteApiClientRotation>.Failure(result.Error!.Code, result.Error.Message);
        }

        var status = await StatusAsync(client, cancellationToken);
        return IdentityResult<WebsiteApiClientRotation>.Success(
            new WebsiteApiClientRotation(result.Value!.CredentialId, result.Value.Secret, status));
    }

    public async Task<IdentityResult<WebsiteApiClientStatus>> RevokePreviousAsync(CancellationToken cancellationToken)
    {
        var client = await machineClients.GetByClientIdAsync(ClientId, cancellationToken);
        if (client is null)
        {
            return NotFound<WebsiteApiClientStatus>();
        }

        var active = (await machineClients.ListActiveCredentialsAsync(client.Id, cancellationToken))
            .OrderByDescending(credential => credential.CreatedAt)
            .ToArray();
        foreach (var older in active.Skip(1))
        {
            var result = await revoke.ExecuteAsync(new RevokeMachineClientCredentialCommand(older.Id), cancellationToken);
            if (!result.Succeeded)
            {
                return IdentityResult<WebsiteApiClientStatus>.Failure(result.Error!.Code, result.Error.Message);
            }
        }

        return IdentityResult<WebsiteApiClientStatus>.Success(await StatusAsync(client, cancellationToken));
    }

    private async Task<WebsiteApiClientStatus> StatusAsync(MachineClient client, CancellationToken cancellationToken)
    {
        var active = await machineClients.ListActiveCredentialsAsync(client.Id, cancellationToken);
        return new WebsiteApiClientStatus(
            client.ClientId,
            client.Name,
            client.Status.ToString(),
            active.Count,
            active.Count == 0 ? null : active.Max(credential => credential.CreatedAt));
    }

    private static IdentityResult<T> NotFound<T>() =>
        IdentityResult<T>.Failure(IdentityErrorCodes.NotFound, "The website API client was not found.");
}
