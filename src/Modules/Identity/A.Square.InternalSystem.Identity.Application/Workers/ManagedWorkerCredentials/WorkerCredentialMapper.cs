using A.Square.InternalSystem.Identity.Application.MachineClients.ManagedCredentials;
using A.Square.InternalSystem.Identity.Domain.MachineClients;
using A.Square.InternalSystem.Identity.Domain.Workers;

namespace A.Square.InternalSystem.Identity.Application.Workers.ManagedWorkerCredentials;

/// <summary>
/// Secret Management "Internal / Workers" tab: the fixed set of workers (identity-worker, mfa-worker,
/// machine-identity-worker, ...) is a deployment fact discovered from <c>infrastructure/cloudflare</c> at seed time
/// (<c>DevelopmentWorkerEnvironment</c>), never created from this UI (see <see cref="IWorkerStore.ListAsync"/>). This
/// maps a <see cref="Worker"/> onto the same <see cref="ManagedCredentialSummary"/>/<see cref="ManagedCredentialDetail"/>
/// shapes the API Keys and Websites tabs use, so the frontend needs no separate code path per tab.
/// </summary>
public static class WorkerCredentialMapper
{
    private static readonly Dictionary<string, string> FriendlyNames = new(StringComparer.Ordinal)
    {
        [IdentityWorkers.HumanIdentity] = "Human Identity Worker",
        [IdentityWorkers.Mfa] = "MFA Worker",
        [IdentityWorkers.MachineIdentity] = "Machine Identity Worker",
    };

    private const string Description =
        "Cloudflare Worker service secret used to authenticate this worker to the internal API.";

    public static string FriendlyName(string workerName) =>
        FriendlyNames.TryGetValue(workerName, out var friendly) ? friendly : Humanize(workerName);

    public static string Status(Worker worker) =>
        worker.Status == WorkerStatus.Active && worker.DisabledAt is null
            ? ManagedCredentialStatuses.Active
            : ManagedCredentialStatuses.Revoked;

    /// <summary>Null until the worker's secret has been rotated or disabled at least once (Worker has no separate "created vs. updated" flag).</summary>
    private static DateTimeOffset? LastRotatedAt(Worker worker) =>
        worker.UpdatedAt > worker.CreatedAt ? worker.UpdatedAt : null;

    public static ManagedCredentialSummary ToSummary(Worker worker) =>
        new(
            worker.Id,
            worker.Name,
            FriendlyName(worker.Name),
            Description,
            worker.Name,
            MachineClientCategory.InternalWorker,
            Status(worker),
            worker.CreatedAt,
            CreatedByEmployeeId: null,
            LastRotatedAt(worker),
            LastRotatedByEmployeeId: null,
            ExpiresAt: null,
            ActiveSecretPrefix: null);

    public static ManagedCredentialDetail ToDetail(Worker worker) =>
        new(
            worker.Id,
            worker.Name,
            FriendlyName(worker.Name),
            Description,
            worker.Name,
            Notes: "Part of the fixed set of workers discovered from infrastructure/cloudflare; it can be rotated or disabled here, never created.",
            MachineClientCategory.InternalWorker,
            Status(worker),
            worker.CreatedAt,
            CreatedByEmployeeId: null,
            LastRotatedAt(worker),
            LastRotatedByEmployeeId: null,
            ExpiresAt: null,
            Versions:
            [
                new ManagedCredentialVersionSummary(
                    worker.Id,
                    VersionNumber: 1,
                    SecretPrefix: string.Empty,
                    worker.CreatedAt,
                    worker.DisabledAt,
                    Status(worker)),
            ]);

    private static string Humanize(string workerName)
    {
        var parts = workerName.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length == 0
            ? workerName
            : string.Join(' ', parts.Select(part => char.ToUpperInvariant(part[0]) + part[1..]));
    }
}
