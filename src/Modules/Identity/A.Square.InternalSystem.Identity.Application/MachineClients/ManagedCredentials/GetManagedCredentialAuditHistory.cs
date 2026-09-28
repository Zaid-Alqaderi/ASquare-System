using A.Square.InternalSystem.Identity.Application.Ports;

namespace A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;

/// <summary>One audit event across every version of a credential. Never carries secret material.</summary>
public sealed record ManagedCredentialAuditEntry(
    Guid Id,
    DateTimeOffset OccurredAt,
    string ActionCode,
    string ActorKind,
    Guid? ActorEmployeeId,
    Guid? ActorSubjectId,
    bool Denied);

public sealed record GetManagedCredentialAuditHistoryQuery(Guid MachineClientId);

public interface IGetManagedCredentialAuditHistory
{
    Task<IdentityResult<IReadOnlyList<ManagedCredentialAuditEntry>>> ExecuteAsync(
        GetManagedCredentialAuditHistoryQuery query,
        CancellationToken cancellationToken);
}

public sealed class GetManagedCredentialAuditHistoryHandler(
    IMachineClientStore machineClients,
    IWorkerStore workers,
    IIdentityAuditHistoryReader auditHistory) : IGetManagedCredentialAuditHistory
{
    public async Task<IdentityResult<IReadOnlyList<ManagedCredentialAuditEntry>>> ExecuteAsync(
        GetManagedCredentialAuditHistoryQuery query,
        CancellationToken cancellationToken)
    {
        // The Internal / Workers tab is backed by the fixed Worker set rather than MachineClient (see
        // WorkerCredentialMapper); try it first since it is the cheaper lookup (three rows).
        var worker = await workers.GetByIdAsync(query.MachineClientId, cancellationToken);
        if (worker is not null)
        {
            var workerEntries = await auditHistory.ListForResourceAsync(
                IdentityAuditCodes.WorkerResourceType,
                [worker.Id],
                cancellationToken);
            return IdentityResult<IReadOnlyList<ManagedCredentialAuditEntry>>.Success(Map(workerEntries));
        }

        var client = await machineClients.GetByIdAsync(query.MachineClientId, cancellationToken);
        if (client is null)
        {
            return IdentityResult<IReadOnlyList<ManagedCredentialAuditEntry>>.Failure(
                IdentityErrorCodes.NotFound,
                "Credential was not found.");
        }

        var versions = await machineClients.ListAllCredentialsAsync(client.Id, cancellationToken);
        var resourceIds = versions.Select(version => version.Id).ToList();
        var entries = await auditHistory.ListForResourceAsync(
            IdentityAuditCodes.MachineClientCredentialResourceType,
            resourceIds,
            cancellationToken);

        return IdentityResult<IReadOnlyList<ManagedCredentialAuditEntry>>.Success(Map(entries));
    }

    private static IReadOnlyList<ManagedCredentialAuditEntry> Map(IEnumerable<IdentityAuditHistoryEntry> entries) =>
        entries
            .Select(entry => new ManagedCredentialAuditEntry(
                entry.Id,
                entry.OccurredAt,
                entry.ActionCode,
                entry.ActorKind,
                entry.ActorEmployeeId,
                entry.ActorSubjectId,
                entry.Denied))
            .ToList();
}
