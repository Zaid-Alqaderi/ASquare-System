using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Workers.ManagedWorkerCredentials;
using A.Square.InternalSystem.Identity.Domain.MachineClients;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;

/// <summary>One row of the Secret Management table. Never carries a secret hash or prefix beyond the masked form.</summary>
public sealed record ManagedCredentialSummary(
    Guid Id,
    string ClientId,
    string Name,
    string? Description,
    string? Consumer,
    MachineClientCategory Category,
    string Status,
    DateTimeOffset CreatedAt,
    Guid? CreatedByEmployeeId,
    DateTimeOffset? LastRotatedAt,
    Guid? LastRotatedByEmployeeId,
    DateTimeOffset? ExpiresAt,
    string? ActiveSecretPrefix);

public sealed record ListManagedCredentialsQuery(MachineClientCategory Category, string? Search);

public interface IListManagedCredentials
{
    Task<IdentityResult<IReadOnlyList<ManagedCredentialSummary>>> ExecuteAsync(
        ListManagedCredentialsQuery query,
        CancellationToken cancellationToken);
}

public sealed class ListManagedCredentialsHandler(
    IMachineClientStore machineClients,
    IWorkerStore workers,
    TimeProvider timeProvider) : IListManagedCredentials
{
    public async Task<IdentityResult<IReadOnlyList<ManagedCredentialSummary>>> ExecuteAsync(
        ListManagedCredentialsQuery query,
        CancellationToken cancellationToken)
    {
        if (query.Category == MachineClientCategory.InternalWorker)
        {
            return IdentityResult<IReadOnlyList<ManagedCredentialSummary>>.Success(
                await ListWorkersAsync(query.Search, cancellationToken));
        }

        var clients = await machineClients.ListAsync(query.Category, query.Search, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var summaries = new List<ManagedCredentialSummary>(clients.Count);
        foreach (var client in clients)
        {
            var active = await machineClients.ListActiveCredentialsAsync(client.Id, cancellationToken);
            var newestActive = active.OrderByDescending(credential => credential.CreatedAt).FirstOrDefault();
            summaries.Add(new ManagedCredentialSummary(
                client.Id,
                client.ClientId,
                client.Name,
                client.Description,
                client.Consumer,
                client.Category,
                ManagedCredentialStatuses.ForClient(client, active.Count, now),
                client.CreatedAt,
                client.CreatedByEmployeeId,
                client.LastRotatedAt,
                client.LastRotatedByEmployeeId,
                client.ExpiresAt,
                newestActive?.SecretPrefix));
        }

        return IdentityResult<IReadOnlyList<ManagedCredentialSummary>>.Success(summaries);
    }

    private async Task<IReadOnlyList<ManagedCredentialSummary>> ListWorkersAsync(
        string? search,
        CancellationToken cancellationToken)
    {
        var all = await workers.ListAsync(cancellationToken);
        var matching = string.IsNullOrWhiteSpace(search)
            ? all
            : all.Where(worker =>
                worker.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || WorkerCredentialMapper.FriendlyName(worker.Name).Contains(search, StringComparison.OrdinalIgnoreCase))
                .ToList();
        return matching.Select(WorkerCredentialMapper.ToSummary).ToList();
    }
}
