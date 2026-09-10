using A.Square.InternalSystem.Identity.Domain.Workers;

namespace A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;

public static class IdentityWorkerFactory
{
    public static Worker CreateActive(
        string name,
        string secretHash,
        DateTimeOffset now,
        Guid? id = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(secretHash);
        return new Worker
        {
            Id = id ?? Guid.NewGuid(),
            Name = name.Trim(),
            SecretHash = secretHash,
            Status = WorkerStatus.Active,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}
