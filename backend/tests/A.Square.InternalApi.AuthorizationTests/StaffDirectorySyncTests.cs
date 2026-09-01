using A.Square.InternalApi.Authorization;

namespace A.Square.InternalApi.AuthorizationTests;

public sealed class StaffDirectorySyncTests
{
    [Fact]
    public async Task Synchronization_upserts_source_and_deactivates_missing_rows()
    {
        var tenant = Guid.NewGuid();
        var objectId = Guid.NewGuid();
        var existingObjectId = Guid.NewGuid();
        var entry = StaffDirectoryEntry.CreateFromPersistence(
            tenant,
            objectId,
            "Active employee",
            BusinessRole.Employee,
            [],
            false);
        var store = new FakeStore(existingObjectId, tenant);
        var source = new FakeSource(entry);
        var synchronizer = new StaffDirectorySynchronizer(
            store,
            source,
            new FixedTimeProvider(DateTimeOffset.Parse("2026-09-01T00:00:00Z")));

        var result = await synchronizer.SynchronizeAsync();

        Assert.True(result.SourceAvailable);
        Assert.Equal(1, result.Upserted);
        Assert.Equal(1, result.Deactivated);
        Assert.Contains(store.Upserted, value => value.ObjectId == objectId);
    }

    private sealed class FakeSource(StaffDirectoryEntry entry) : IStaffDirectorySource
    {
        public Task<IReadOnlyList<StaffDirectoryEntry>> ReadActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StaffDirectoryEntry>>([entry]);
    }

    private sealed class FakeStore(Guid existingObjectId, Guid tenantId) : IStaffDirectoryStore
    {
        public List<StaffDirectoryEntry> Upserted { get; } = [];

        public ValueTask<StaffDirectoryEntry?> FindActiveAsync(Guid tenantId, Guid objectId, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult<StaffDirectoryEntry?>(null);

        public Task<IReadOnlyList<StaffDirectoryEntry>> ListActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<StaffDirectoryEntry>>([]);

        public Task UpsertAsync(StaffDirectoryEntry entry, DateTimeOffset observedAt, CancellationToken cancellationToken = default)
        {
            Upserted.Add(entry);
            return Task.CompletedTask;
        }

        public Task<int> DeactivateMissingAsync(IReadOnlySet<(Guid TenantId, Guid ObjectId)> activeKeys, DateTimeOffset observedAt, CancellationToken cancellationToken = default) =>
            Task.FromResult(activeKeys.Contains((tenantId, existingObjectId)) ? 0 : 1);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
