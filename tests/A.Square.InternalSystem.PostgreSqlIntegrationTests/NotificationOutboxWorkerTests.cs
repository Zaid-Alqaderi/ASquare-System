using System.Collections.Concurrent;
using A.Square.InternalSystem.Email;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// Proves the notification outbox claim is exclusive (FOR UPDATE SKIP LOCKED) and that rows abandoned in
/// Processing are recovered, against real PostgreSQL.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class NotificationOutboxWorkerTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 9, 24, 12, 0, 0, TimeSpan.Zero);

    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Concurrent_workers_never_claim_or_send_the_same_row()
    {
        const int rowCount = 60;
        var cancellationToken = TestContext.Current.CancellationToken;
        await SeedAsync(
            Enumerable.Range(0, rowCount)
                .Select(index => NewRow($"user{index}@example.test", NotificationOutboxStatuses.Pending, claimedAt: null))
                .ToArray(),
            cancellationToken);

        // Both workers must have claimed their batch before either sends, so their claims genuinely overlap in time.
        var bothClaimed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var arrivals = 0;
        var senderA = new RecordingEmailSender(bothClaimed, () => Interlocked.Increment(ref arrivals) == 2);
        var senderB = new RecordingEmailSender(bothClaimed, () => Interlocked.Increment(ref arrivals) == 2);
        await using var workerA = CreateWorker(senderA, batchSize: 10);
        await using var workerB = CreateWorker(senderB, batchSize: 10);

        await Task.WhenAll(
            Task.Run(() => workerA.Worker.ProcessBatchAsync(cancellationToken), cancellationToken),
            Task.Run(() => workerB.Worker.ProcessBatchAsync(cancellationToken), cancellationToken));

        var firstRoundA = senderA.Recipients.ToArray();
        var firstRoundB = senderB.Recipients.ToArray();
        Assert.Equal(10, firstRoundA.Length);
        Assert.Equal(10, firstRoundB.Length);
        Assert.Empty(firstRoundA.Intersect(firstRoundB));

        // Drain the rest with both workers still racing each other.
        for (var round = 0; round < 10 && senderA.Recipients.Count + senderB.Recipients.Count < rowCount; round++)
        {
            await Task.WhenAll(
                Task.Run(() => workerA.Worker.ProcessBatchAsync(cancellationToken), cancellationToken),
                Task.Run(() => workerB.Worker.ProcessBatchAsync(cancellationToken), cancellationToken));
        }

        var allSent = senderA.Recipients.Concat(senderB.Recipients).ToArray();
        Assert.Equal(rowCount, allSent.Length);
        Assert.Equal(rowCount, allSent.Distinct().Count());

        await using var db = _testDatabase.CreateDbContext();
        var rows = await db.Set<NotificationOutbox>().AsNoTracking().ToListAsync(cancellationToken);
        Assert.Equal(rowCount, rows.Count);
        Assert.All(rows, row =>
        {
            Assert.Equal(NotificationOutboxStatuses.Sent, row.Status);
            Assert.Null(row.ClaimedAt);
            Assert.NotNull(row.SentAt);
        });
    }

    [Fact]
    public async Task Rows_stuck_in_processing_past_the_timeout_are_reset_and_reprocessed_but_fresh_claims_are_left_alone()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var staleWithClaim = NewRow("stale-claimed@example.test", NotificationOutboxStatuses.Processing, Now.AddMinutes(-6));
        var staleWithoutClaim = NewRow("stale-unclaimed@example.test", NotificationOutboxStatuses.Processing, claimedAt: null);
        var freshClaim = NewRow("fresh-claim@example.test", NotificationOutboxStatuses.Processing, Now.AddMinutes(-1));
        await SeedAsync([staleWithClaim, staleWithoutClaim, freshClaim], cancellationToken);

        var sender = new RecordingEmailSender();
        await using var host = CreateWorker(sender, batchSize: 20);

        await host.Worker.ProcessBatchAsync(cancellationToken);

        Assert.Equal(
            ["stale-claimed@example.test", "stale-unclaimed@example.test"],
            sender.Recipients.Order(StringComparer.Ordinal).ToArray());

        await using (var db = _testDatabase.CreateDbContext())
        {
            var rows = await db.Set<NotificationOutbox>().AsNoTracking().ToDictionaryAsync(row => row.Id, cancellationToken);

            Assert.Equal(NotificationOutboxStatuses.Sent, rows[staleWithClaim.Id].Status);
            Assert.Null(rows[staleWithClaim.Id].ClaimedAt);
            Assert.Equal(NotificationOutboxStatuses.Sent, rows[staleWithoutClaim.Id].Status);
            Assert.Null(rows[staleWithoutClaim.Id].ClaimedAt);

            Assert.Equal(NotificationOutboxStatuses.Processing, rows[freshClaim.Id].Status);
            Assert.Equal(Now.AddMinutes(-1), rows[freshClaim.Id].ClaimedAt);
            Assert.Null(rows[freshClaim.Id].SentAt);
        }

        // A second pass must not re-send anything: recovered rows are already Sent, the fresh claim is still owned.
        await host.Worker.ProcessBatchAsync(cancellationToken);
        Assert.Equal(2, sender.Recipients.Count);
    }

    private async Task SeedAsync(IReadOnlyCollection<NotificationOutbox> rows, CancellationToken cancellationToken)
    {
        await using var db = _testDatabase.CreateDbContext();
        db.Set<NotificationOutbox>().AddRange(rows);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static NotificationOutbox NewRow(string recipient, string status, DateTimeOffset? claimedAt) => new()
    {
        Id = Guid.NewGuid(),
        NotificationType = NotificationTypes.ServiceRequestReceipt,
        Recipient = recipient,
        AggregateType = "ServiceRequest",
        AggregateId = Guid.NewGuid(),
        PayloadJson = "{\"referenceCode\":\"REF-" + recipient + "\"}",
        Status = status,
        AttemptCount = 0,
        NextAttemptAt = Now.AddMinutes(-10),
        CreatedAt = Now.AddMinutes(-20),
        ClaimedAt = claimedAt,
    };

    private WorkerHost CreateWorker(IEmailSender sender, int batchSize)
    {
        var services = new ServiceCollection();
        services.AddSingleton(sender);
        services.AddScoped<IInternalSystemDbSession>(_ => _testDatabase.CreateDbContext());
        var provider = services.BuildServiceProvider(validateScopes: true);
        var options = Options.Create(new SubmissionsWorkerOptions
        {
            BatchSize = batchSize,
            MaxAttempts = 8,
            ProcessingTimeoutMinutes = 5,
        });
        var worker = new NotificationOutboxBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            options,
            new FixedTimeProvider(Now),
            NullLogger<NotificationOutboxBackgroundService>.Instance);
        return new WorkerHost(worker, provider);
    }

    private sealed class WorkerHost(NotificationOutboxBackgroundService worker, ServiceProvider provider) : IAsyncDisposable
    {
        public NotificationOutboxBackgroundService Worker { get; } = worker;

        public async ValueTask DisposeAsync()
        {
            Worker.Dispose();
            await provider.DisposeAsync();
        }
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        private readonly TaskCompletionSource? _gate;
        private readonly Func<bool>? _arrive;
        private int _arrived;

        public RecordingEmailSender()
        {
        }

        public RecordingEmailSender(TaskCompletionSource gate, Func<bool> arrive)
        {
            _gate = gate;
            _arrive = arrive;
        }

        public ConcurrentQueue<string> Recipients { get; } = new();

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            if (_gate is not null && Interlocked.Exchange(ref _arrived, 1) == 0 && _arrive!())
            {
                _gate.TrySetResult();
            }

            if (_gate is not null)
            {
                await _gate.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken);
            }

            await Task.Delay(5, cancellationToken);
            Recipients.Enqueue(message.ToEmail);
        }
    }
}
