using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Workers.ManagedWorkerCredentials;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;

/// <summary>One credential version, newest first. Never carries the secret hash, only its masked prefix.</summary>
public sealed record ManagedCredentialVersionSummary(
    Guid Id,
    int VersionNumber,
    string SecretPrefix,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RevokedAt,
    string Status);

public sealed record ManagedCredentialDetail(
    Guid Id,
    string ClientId,
    string Name,
    string? Description,
    string? Consumer,
    string? Notes,
    MachineClientCategory Category,
    string Status,
    DateTimeOffset CreatedAt,
    Guid? CreatedByEmployeeId,
    DateTimeOffset? LastRotatedAt,
    Guid? LastRotatedByEmployeeId,
    DateTimeOffset? ExpiresAt,
    IReadOnlyList<ManagedCredentialVersionSummary> Versions);

public sealed record GetManagedCredentialQuery(Guid MachineClientId);

public interface IGetManagedCredential
{
    Task<IdentityResult<ManagedCredentialDetail>> ExecuteAsync(
        GetManagedCredentialQuery query,
        CancellationToken cancellationToken);
}

public sealed class GetManagedCredentialHandler(
    IMachineClientStore machineClients,
    IWorkerStore workers,
    TimeProvider timeProvider) : IGetManagedCredential
{
    public async Task<IdentityResult<ManagedCredentialDetail>> ExecuteAsync(
        GetManagedCredentialQuery query,
        CancellationToken cancellationToken)
    {
        // The Internal / Workers tab is backed by the fixed Worker set rather than MachineClient; try it first
        // since it is the cheaper lookup (three rows) before falling back to the general credential store.
        var worker = await workers.GetByIdAsync(query.MachineClientId, cancellationToken);
        if (worker is not null)
        {
            return IdentityResult<ManagedCredentialDetail>.Success(WorkerCredentialMapper.ToDetail(worker));
        }

        var client = await machineClients.GetByIdAsync(query.MachineClientId, cancellationToken);
        if (client is null)
        {
            return IdentityResult<ManagedCredentialDetail>.Failure(IdentityErrorCodes.NotFound, "Credential was not found.");
        }

        var now = timeProvider.GetUtcNow();
        var versions = await machineClients.ListAllCredentialsAsync(client.Id, cancellationToken);
        var versionSummaries = versions
            .Select(version => new ManagedCredentialVersionSummary(
                version.Id,
                version.VersionNumber,
                version.SecretPrefix,
                version.CreatedAt,
                version.RevokedAt,
                ManagedCredentialStatuses.ForCredential(client, version, now)))
            .ToList();
        var activeCount = versions.Count(version => version.RevokedAt is null);

        return IdentityResult<ManagedCredentialDetail>.Success(new ManagedCredentialDetail(
            client.Id,
            client.ClientId,
            client.Name,
            client.Description,
            client.Consumer,
            client.Notes,
            client.Category,
            ManagedCredentialStatuses.ForClient(client, activeCount, now),
            client.CreatedAt,
            client.CreatedByEmployeeId,
            client.LastRotatedAt,
            client.LastRotatedByEmployeeId,
            client.ExpiresAt,
            versionSummaries));
    }
}
