using System.Data;
using System.Net;
using System.Reflection;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class AcceptanceTransportOwnershipPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public AcceptanceTransportOwnershipPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task BeginOwnedTransaction_enlists_externally_owned_ef_wrapper()
    {
        var options = CreateOptions();
        var sessions = CleanupSupervisorTestRegistration.CreateOwnedSessions(_fixture.ConnectionString, options);
        await using var session = await sessions.CreateAsync(CancellationToken.None);
        var transaction = await session.BeginOwnedTransactionAsync(IsolationLevel.ReadCommitted, CancellationToken.None);
        EfCore10TransactionOwnershipAssertions.AssertTransactionIsExternallyOwned(transaction);
        await transaction.RollbackAsync();
    }

    [Fact]
    public async Task Context_dispose_does_not_rollback_externally_owned_transaction()
    {
        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var npgsqlTx = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        await using var context = CreateContext(connection);
        var efTx = await context.Database.UseTransactionAsync(npgsqlTx);
        EfCore10TransactionOwnershipAssertions.AssertTransactionIsExternallyOwned(efTx!);

        await using (var command = connection.CreateCommand())
        {
            command.Transaction = npgsqlTx;
            command.CommandText = "SELECT 1;";
            Assert.Equal(1, await command.ExecuteScalarAsync());
        }

        context.Dispose();
        // Underlying transaction must still be usable after non-owning context disposal.
        await using (var command = connection.CreateCommand())
        {
            command.Transaction = npgsqlTx;
            command.CommandText = "SELECT 2;";
            Assert.Equal(2, await command.ExecuteScalarAsync());
        }

        await npgsqlTx.RollbackAsync();
    }

    [Fact]
    public async Task Career_ambiguous_handoff_converts_before_stalled_transport_cleanup()
    {
        await RunAcceptanceAmbiguousStallAsync(career: true);
    }

    [Fact]
    public async Task Service_ambiguous_handoff_converts_before_stalled_transport_cleanup()
    {
        await RunAcceptanceAmbiguousStallAsync(career: false);
    }

    [Fact]
    public async Task Reconciliation_ambiguous_handoff_converts_before_stalled_transport_cleanup()
    {
        const string storageKey = "recon-amb-stall";
        var options = CreateOptions(maxReconciliation: 1);
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        var supervisor = provider.GetRequiredService<SubmissionCleanupSupervisor>();
        var coordination = new SubmissionAcceptanceTestCoordination
        {
            BlobLeaseAcquiredSignal = new ManualResetEventSlim(false),
            TransportTerminateBarrier = new ManualResetEventSlim(false),
            TransportTerminateEnteredSignal = new ManualResetEventSlim(false),
            TransportRelinquishedSignal = new ManualResetEventSlim(false),
        };
        var blob = new SpyQuarantineBlobStorage(supportsEnumeration: true) { FailDelete = true };
        await blob.StageKnownKeyAsync(storageKey);
        blob.SetStagedAge(storageKey, DateTimeOffset.UtcNow.AddHours(-2));
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            CleanupSupervisorTestRegistration.CreateOwnedSessions(
                _fixture.ConnectionString,
                options,
                coordination),
            supervisor,
            new CleanupSupervisorTestRegistration.TestHostEnvironment(),
            options,
            lookup: new AlwaysUnreferencedLookup(),
            coordination: coordination);

        var cycleTask = Task.Run(async () => await InvokeCycleAsync(service));
        Assert.True(
            coordination.BlobLeaseAcquiredSignal!.Wait(TimeSpan.FromSeconds(30)),
            "Production reconciliation must acquire a blob lease before ambiguous conversion.");
        Assert.True(
            coordination.TransportRelinquishedSignal!.Wait(TimeSpan.FromSeconds(10)),
            "Production reconciliation must relinquish transport before stalled cleanup.");
        Assert.Equal(1, coordination.TransportRelinquishedCount);
        Assert.Equal(0, blob.LeaseReleaseCalls);
        Assert.True(blob.HasActiveLease(storageKey));
        Assert.True(
            coordination.TransportTerminateEnteredSignal!.Wait(TimeSpan.FromSeconds(10)),
            "Supervisor must enter stalled transport terminate via ConvertAmbiguousAsync.");
        Assert.True(supervisor.PendingJobs >= 1);

        coordination.TransportTerminateBarrier!.Set();
        await cycleTask;
        await supervisor.DrainAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
        Assert.Equal(0, supervisor.PendingJobs);
        Assert.Equal(0, blob.LeaseReleaseCalls);
        Assert.True(await AdvisoryLockIsFreeAsync(storageKey));
    }

    [Fact]
    public async Task Reconciliation_failed_delete_abandons_lease_with_zero_releases_under_external_tx()
    {
        var options = CreateOptions(maxReconciliation: 1);
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        var supervisor = provider.GetRequiredService<SubmissionCleanupSupervisor>();
        var blob = new SpyQuarantineBlobStorage(supportsEnumeration: true) { FailDelete = true };
        await blob.StageKnownKeyAsync("amb-del-ext");
        blob.SetStagedAge("amb-del-ext", DateTimeOffset.UtcNow.AddHours(-2));
        var service = CleanupSupervisorTestRegistration.CreateReconciliationService(
            blob,
            CleanupSupervisorTestRegistration.CreateOwnedSessions(_fixture.ConnectionString, options),
            supervisor,
            new CleanupSupervisorTestRegistration.TestHostEnvironment(),
            options,
            lookup: new AlwaysUnreferencedLookup());

        await InvokeCycleAsync(service);
        Assert.Equal(0, blob.LeaseReleaseCalls);
        Assert.True(blob.HasActiveLease("amb-del-ext"));
        await supervisor.DrainAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        Assert.Equal(0, supervisor.PendingJobs);
        Assert.True(await AdvisoryLockIsFreeAsync("amb-del-ext"));
    }

    private async Task RunAcceptanceAmbiguousStallAsync(bool career)
    {
        var coordination = new SubmissionAcceptanceTestCoordination
        {
            TransportTerminateBarrier = new ManualResetEventSlim(false),
            TransportTerminateEnteredSignal = new ManualResetEventSlim(false),
            TransportRelinquishedSignal = new ManualResetEventSlim(false),
            ThrowAmbiguousAfterTransactionOpen = true,
        };
        await using var harness = await SubmissionTestSupport.CreateEnabledHarnessAsync(
            _fixture.ConnectionString,
            new SubmissionTestHostOptions());
        // Replace coordination singleton fields on the harness instance already registered.
        harness.TestCoordination.TransportTerminateBarrier = coordination.TransportTerminateBarrier;
        harness.TestCoordination.TransportTerminateEnteredSignal = coordination.TransportTerminateEnteredSignal;
        harness.TestCoordination.TransportRelinquishedSignal = coordination.TransportRelinquishedSignal;
        harness.TestCoordination.ThrowAmbiguousAfterTransactionOpen = true;

        var slug = career ? "wp13-transport-career" : null;
        if (career)
        {
            await SubmissionTestSupport.SeedOpportunityAsync(harness.Factory.Services, slug!);
        }

        var supervisor = harness.Factory.Services.GetRequiredService<SubmissionCleanupSupervisor>();
        using var request = career
            ? SubmissionTestSupport.CreateCareerApplicationMessage(
                slug!,
                Guid.NewGuid(),
                SubmissionTestSupport.BaseCareerScalars())
            : SubmissionTestSupport.CreateServiceRequestMessage(
                Guid.NewGuid(),
                SubmissionTestSupport.BaseServiceScalars(DepartmentSeedData.ItSolutionsSlug));

        var send = harness.Client.SendAsync(request);
        Assert.True(
            harness.TestCoordination.TransportRelinquishedSignal!.Wait(TimeSpan.FromSeconds(15)),
            "Acceptance must relinquish transport before stalled Npgsql cleanup.");
        Assert.Equal(1, harness.TestCoordination.TransportRelinquishedCount);
        Assert.True(
            harness.TestCoordination.TransportTerminateEnteredSignal!.Wait(TimeSpan.FromSeconds(10)),
            "Supervisor must own stalled transport terminate.");
        Assert.True(supervisor.PendingJobs >= 1);
        Assert.Equal(0, harness.BlobSpy.LeaseReleaseCalls);

        harness.TestCoordination.TransportTerminateBarrier!.Set();
        using var response = await send;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        await supervisor.DrainAsync(TimeSpan.FromSeconds(10), CancellationToken.None);
        Assert.Equal(0, supervisor.PendingJobs);
        Assert.Equal(0, harness.BlobSpy.LeaseReleaseCalls);
    }

    private static SubmissionsOptions CreateOptions(int maxReconciliation = 2, int cycleTimeoutSeconds = 30) =>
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
            Acceptance = { DbTimeoutSeconds = 15 },
            Reconciliation =
            {
                MinimumOrphanAgeSeconds = 900,
                QuarantineBatchSize = 100,
                MaxCandidatesPerCycle = 100,
                MaxPagesPerCycle = 10,
                CycleTimeoutSeconds = cycleTimeoutSeconds,
            },
        };

    private static PublicWebsiteDbContext CreateContext(NpgsqlConnection connection)
    {
        var options = new DbContextOptionsBuilder<PublicWebsiteDbContext>()
            .UseNpgsql(connection, contextOwnsConnection: false)
            .Options;
        return new PublicWebsiteDbContext(options, []);
    }

    private static async Task InvokeCycleAsync(QuarantineBlobReconciliationHostedService service)
    {
        var method = typeof(QuarantineBlobReconciliationHostedService).GetMethod(
            "RunCycleAsync",
            BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.NotNull(method);
        await (Task)method.Invoke(service, [CancellationToken.None])!;
    }

    private async Task<bool> AdvisoryLockIsFreeAsync(string storageKey)
    {
        await using var connection = new NpgsqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT pg_try_advisory_lock(@key);";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@key";
        parameter.Value = StorageKeyAdvisoryLocks.Derive(storageKey);
        command.Parameters.Add(parameter);
        var acquired = Assert.IsType<bool>(await command.ExecuteScalarAsync());
        if (acquired)
        {
            await using var unlock = connection.CreateCommand();
            unlock.CommandText = "SELECT pg_advisory_unlock(@key);";
            var unlockParameter = unlock.CreateParameter();
            unlockParameter.ParameterName = "@key";
            unlockParameter.Value = StorageKeyAdvisoryLocks.Derive(storageKey);
            unlock.Parameters.Add(unlockParameter);
            await unlock.ExecuteScalarAsync();
        }

        return acquired;
    }

    private sealed class AlwaysUnreferencedLookup : IReferencedStorageKeyLookup
    {
        public Task<bool> IsReferencedAsync(string storageKey, CancellationToken cancellationToken) =>
            Task.FromResult(false);
    }
}
