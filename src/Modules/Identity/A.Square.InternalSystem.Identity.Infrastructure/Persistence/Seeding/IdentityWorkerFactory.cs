using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Domain.Workers;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

public readonly record struct IdentityWorkerSeed(string Name, string Secret);

public readonly record struct IdentityWorkerDefinition(string Name, Guid Id);

public static class IdentityWorkerFactory
{
    public static readonly IdentityWorkerDefinition HumanIdentity = new(
        IdentityWorkers.HumanIdentity,
        Guid.Parse("40000000-0000-0000-0000-000000000010"));

    public static readonly IdentityWorkerDefinition Mfa = new(
        IdentityWorkers.Mfa,
        Guid.Parse("40000000-0000-0000-0000-000000000011"));

    public static readonly IdentityWorkerDefinition MachineIdentity = new(
        IdentityWorkers.MachineIdentity,
        Guid.Parse("40000000-0000-0000-0000-000000000012"));

    public static IReadOnlyList<IdentityWorkerDefinition> All { get; } =
    [
        HumanIdentity,
        Mfa,
        MachineIdentity,
    ];

    public static Guid ResolveId(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var trimmed = name.Trim();
        foreach (var worker in All)
        {
            if (string.Equals(worker.Name, trimmed, StringComparison.Ordinal))
            {
                return worker.Id;
            }
        }

        return Guid.NewGuid();
    }

    public static Worker CreateActive(
        string name,
        string secretHash,
        DateTimeOffset now,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(secretHash);
        var trimmedName = name.Trim();
        return new Worker
        {
            Id = id ?? ResolveId(trimmedName),
            Name = trimmedName,
            SecretHash = secretHash,
            Status = WorkerStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}
