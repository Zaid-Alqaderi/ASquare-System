using System.Reflection;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class QuarantineReconciliationOwnedSessionPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public QuarantineReconciliationOwnedSessionPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Saturated_reconciliation_opens_no_session_or_lease()
    {
        var options = CreateOptions(maxReconciliation: 1);
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        var supervisor = provider.GetRequiredService<ISubmissionCleanupSupervisor>();
        await using var held = await supervisor.ReserveReconciliationAsync(CancellationToken.None);

        var blob = new SpyQuarantineBlobStorage(supportsEnumeration: true);
        await blob.StageKnownKeyAsync("sat-key");
        blob.SetStagedAge("sat-key", DateTimeOffset.UtcNow.AddHours(-2));
        var coordination = new SubmissionAcceptanceTestCoordination();
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            CleanupSupervisorTestRegistration.CreateOwnedSessions(_fixture.ConnectionString, options),
            supervisor,
            new CleanupSupervisorTestRegistration.TestHostEnvironment(),
            options,
            lookup: new AlwaysUnreferencedLookup(),
            coordination: coordination);

        await InvokeCycleAsync(service);
        Assert.Equal(0, coordination.ReconciliationSessionsOpened);
        Assert.Equal(0, blob.AcquireLeaseCount);
        Assert.Equal(0, blob.LeaseReleaseCalls);
    }

    [Fact]
    public async Task Ambiguous_delete_abandons_lease_with_zero_releases_and_converts_reservation()
    {
        var options = CreateOptions(maxReconciliation: 1);
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        var supervisor = provider.GetRequiredService<SubmissionCleanupSupervisor>();
        var blob = new SpyQuarantineBlobStorage(supportsEnumeration: true) { FailDelete = true };
        await blob.StageKnownKeyAsync("amb-del");
        blob.SetStagedAge("amb-del", DateTimeOffset.UtcNow.AddHours(-2));
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            CleanupSupervisorTestRegistration.CreateOwnedSessions(_fixture.ConnectionString, options),
            supervisor,
            new CleanupSupervisorTestRegistration.TestHostEnvironment(),
            options,
            lookup: new AlwaysUnreferencedLookup());

        await InvokeCycleAsync(service);
        Assert.Equal(0, blob.LeaseReleaseCalls);
        Assert.True(blob.HasActiveLease("amb-del"));
    }

    [Fact]
    public async Task Stalled_commit_after_delete_converts_without_lease_release()
    {
        var options = CreateOptions(maxReconciliation: 1, cycleTimeoutSeconds: 1);
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        var supervisor = provider.GetRequiredService<SubmissionCleanupSupervisor>();
        var blob = new SpyQuarantineBlobStorage(supportsEnumeration: true);
        await blob.StageKnownKeyAsync("stall-commit");
        blob.SetStagedAge("stall-commit", DateTimeOffset.UtcNow.AddHours(-2));
        var coordination = new SubmissionAcceptanceTestCoordination
        {
            ReconciliationCommitBarrier = new ManualResetEventSlim(false),
        };
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            CleanupSupervisorTestRegistration.CreateOwnedSessions(_fixture.ConnectionString, options),
            supervisor,
            new CleanupSupervisorTestRegistration.TestHostEnvironment(),
            options,
            lookup: new AlwaysUnreferencedLookup(),
            coordination: coordination);

        await InvokeCycleAsync(service);
        Assert.Equal(0, blob.LeaseReleaseCalls);
    }

    [Fact]
    public async Task Stalled_dispose_converts_transport_to_supervisor_without_blob_release()
    {
        var options = CreateOptions(maxReconciliation: 1, cycleTimeoutSeconds: 1);
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        var supervisor = provider.GetRequiredService<SubmissionCleanupSupervisor>();
        var blob = new SpyQuarantineBlobStorage(supportsEnumeration: true) { FailDelete = true };
        await blob.StageKnownKeyAsync("stall-dispose");
        blob.SetStagedAge("stall-dispose", DateTimeOffset.UtcNow.AddHours(-2));
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            CleanupSupervisorTestRegistration.CreateOwnedSessions(_fixture.ConnectionString, options),
            supervisor,
            new CleanupSupervisorTestRegistration.TestHostEnvironment(),
            options,
            lookup: new AlwaysUnreferencedLookup());

        await InvokeCycleAsync(service);
        Assert.Equal(0, blob.LeaseReleaseCalls);
        Assert.True(blob.HasActiveLease("stall-dispose"));
        await supervisor.DrainAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        Assert.Equal(0, supervisor.PendingJobs);
    }

    [Fact]
    public async Task Stalled_rollback_converts_without_lease_release()
    {
        var options = CreateOptions(maxReconciliation: 1, cycleTimeoutSeconds: 1);
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        var supervisor = provider.GetRequiredService<SubmissionCleanupSupervisor>();
        var blob = new SpyQuarantineBlobStorage(supportsEnumeration: true);
        await blob.StageKnownKeyAsync("stall-rb");
        blob.SetStagedAge("stall-rb", DateTimeOffset.UtcNow.AddHours(-2));
        var coordination = new SubmissionAcceptanceTestCoordination
        {
            ReconciliationDisposeBarrier = new ManualResetEventSlim(false),
        };
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            CleanupSupervisorTestRegistration.CreateOwnedSessions(_fixture.ConnectionString, options),
            supervisor,
            new CleanupSupervisorTestRegistration.TestHostEnvironment(),
            options,
            lookup: new ThrowingLookup(),
            coordination: coordination);

        await InvokeCycleAsync(service);
        Assert.Equal(0, blob.LeaseReleaseCalls);
    }

    [Fact]
    public async Task Owned_reconciliation_sessions_are_non_pooled_with_distinct_backend_pids()
    {
        var options = CreateOptions(maxReconciliation: 2);
        var sessions = CleanupSupervisorTestRegistration.CreateOwnedSessions(_fixture.ConnectionString, options);
        await using var first = await sessions.CreateReconciliationAsync(CancellationToken.None);
        await using var second = await sessions.CreateReconciliationAsync(CancellationToken.None);
        var firstConnection = (NpgsqlConnection)first.Context.Database.GetDbConnection();
        var secondConnection = (NpgsqlConnection)second.Context.Database.GetDbConnection();
        var firstBuilder = new NpgsqlConnectionStringBuilder(firstConnection.ConnectionString);
        Assert.False(firstBuilder.Pooling);
        Assert.Equal("asquare-public-api-submission-reconciliation", firstBuilder.ApplicationName);
        var firstPid = await ReadBackendPidAsync(firstConnection);
        var secondPid = await ReadBackendPidAsync(secondConnection);
        Assert.NotEqual(firstPid, secondPid);

        var firstPidCopy = firstPid;
        await first.DisposeAsync();
        await using var third = await sessions.CreateReconciliationAsync(CancellationToken.None);
        var thirdConnection = (NpgsqlConnection)third.Context.Database.GetDbConnection();
        var thirdBuilder = new NpgsqlConnectionStringBuilder(thirdConnection.ConnectionString);
        Assert.False(thirdBuilder.Pooling);
        var thirdPid = await ReadBackendPidAsync(thirdConnection);
        Assert.NotEqual(firstPidCopy, thirdPid);
    }

    [Fact]
    public async Task Advisory_lock_is_released_after_a_known_cycle()
    {
        var options = CreateOptions(maxReconciliation: 1);
        var blob = new SpyQuarantineBlobStorage(supportsEnumeration: true);
        await blob.StageKnownKeyAsync("lock-key");
        blob.SetStagedAge("lock-key", DateTimeOffset.UtcNow.AddHours(-2));
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            _fixture.ConnectionString,
            options,
            new CleanupSupervisorTestRegistration.TestHostEnvironment(),
            lookup: new AlwaysReferencedLookup());
        await InvokeCycleAsync(service);

        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT pg_try_advisory_lock(@key);";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@key";
        parameter.Value = StorageKeyAdvisoryLocks.Derive("lock-key");
        command.Parameters.Add(parameter);
        var acquired = Assert.IsType<bool>(await command.ExecuteScalarAsync());
        Assert.True(acquired);
        await using var unlock = connection.CreateCommand();
        unlock.CommandText = "SELECT pg_advisory_unlock(@key);";
        var unlockParameter = unlock.CreateParameter();
        unlockParameter.ParameterName = "@key";
        unlockParameter.Value = StorageKeyAdvisoryLocks.Derive("lock-key");
        unlock.Parameters.Add(unlockParameter);
        await unlock.ExecuteScalarAsync();
    }

    private static SubmissionsOptions CreateOptions(int maxReconciliation, int cycleTimeoutSeconds = 30) =>
        new()
        {
            Supervisor = { MaxReconciliationSessions = maxReconciliation, MaxAcceptanceSessions = 4 },
            Blob =
            {
                ServiceUri = "https://example.blob.core.windows.net",
                ContainerName = AzureQuarantineBlobStorage.ContainerName,
                UseDevelopmentEmulator = true,
                DeleteTimeoutSeconds = 1,
            },
            Multipart = { MultipartBodyTimeoutSeconds = 30, MaxInFlightRequestBodySeconds = 30 },
            Acceptance = { DbTimeoutSeconds = 2 },
            Reconciliation =
            {
                MinimumOrphanAgeSeconds = 900,
                QuarantineBatchSize = 100,
                MaxCandidatesPerCycle = 100,
                MaxPagesPerCycle = 10,
                CycleTimeoutSeconds = cycleTimeoutSeconds,
            },
        };

    private static async Task InvokeCycleAsync(QuarantineBlobReconciliationHostedService service)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        await (Task)method.Invoke(service, [CancellationToken.None])!;
    }

    private static async Task<int> ReadBackendPidAsync(NpgsqlConnection connection)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT pg_backend_pid();";
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }

    private sealed class AlwaysUnreferencedLookup : IReferencedStorageKeyLookup
    {
        public Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }

    private sealed class ThrowingLookup : IReferencedStorageKeyLookup
    {
        public Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("forced reconciliation lookup failure");
    }

    private sealed class AlwaysReferencedLookup : IReferencedStorageKeyLookup
    {
        public Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }
}
