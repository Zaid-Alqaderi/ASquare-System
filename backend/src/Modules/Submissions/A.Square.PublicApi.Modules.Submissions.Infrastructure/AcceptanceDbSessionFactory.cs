using System.Data;
using System.Data.Common;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal interface IAcceptanceDbSessionFactory
{
    /// <summary>Opens a session the caller owns end to end, including the physical connection.</summary>
    ValueTask<AcceptanceDbSession> CreateAsync(CancellationToken cancellationToken);

    /// <summary>Opens a reconciliation-owned non-pooled session with the same fencing as acceptance.</summary>
    ValueTask<AcceptanceDbSession> CreateReconciliationAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Creates acceptance sessions on non-pooled connections. Acceptance must be able to cancel and
/// destroy a connection whose outcome is unknown; a pooled connection would be returned to the pool
/// and reused by unrelated requests, so pooling is disabled for this path only.
/// </summary>
internal sealed class AcceptanceDbSessionFactory : IAcceptanceDbSessionFactory
{
    private readonly string _configuredConnectionString;
    private readonly IEnumerable<IEntityModelContributor> _modelContributors;
    private readonly AcceptanceSessionTimeouts _timeouts;
    private readonly ISubmissionAcceptanceTestCoordination? _testCoordination;

    public AcceptanceDbSessionFactory(
        IConfiguration configuration,
        IOptions<SubmissionsOptions> options,
        IEnumerable<IEntityModelContributor> modelContributors,
        IEnumerable<ISubmissionAcceptanceTestCoordination>? testCoordination = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(modelContributors);

        var configured = configuration.GetConnectionString(
            PersistenceServiceCollectionExtensions.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(configured))
        {
            throw new InvalidOperationException(
                $"Connection string '{PersistenceServiceCollectionExtensions.ConnectionStringName}' is not configured.");
        }

        _timeouts = AcceptanceSessionTimeouts.FromOptions(options.Value);
        _configuredConnectionString = configured;
        _modelContributors = modelContributors;
        _testCoordination = testCoordination?.SingleOrDefault();
    }

    public ValueTask<AcceptanceDbSession> CreateAsync(CancellationToken cancellationToken) =>
        CreateCoreAsync("asquare-public-api-submission-acceptance", cancellationToken);

    public ValueTask<AcceptanceDbSession> CreateReconciliationAsync(CancellationToken cancellationToken) =>
        CreateCoreAsync("asquare-public-api-submission-reconciliation", cancellationToken);

    private async ValueTask<AcceptanceDbSession> CreateCoreAsync(
        string applicationName,
        CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(BuildOwnedConnectionString(_configuredConnectionString, _timeouts, applicationName));
        try
        {
            // Opening before the context is built keeps the connection outside EF's lifetime: EF
            // never closes a connection it found open, so ownership stays with the session.
            await connection.OpenAsync(cancellationToken);
            var context = new PublicWebsiteDbContext(BuildContextOptions(connection), _modelContributors);
            return new AcceptanceDbSession(connection, context, _timeouts, _testCoordination);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private DbContextOptions<PublicWebsiteDbContext> BuildContextOptions(NpgsqlConnection connection) =>
        new DbContextOptionsBuilder<PublicWebsiteDbContext>()
            .UseNpgsql(
                connection,
                contextOwnsConnection: false,
                npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(PublicWebsiteDbContext).Assembly.FullName);
                    npgsql.CommandTimeout(_timeouts.CommandTimeoutSeconds);
                })
            .Options;

    private static string BuildOwnedConnectionString(
        string configured,
        AcceptanceSessionTimeouts timeouts,
        string applicationName) =>
        new NpgsqlConnectionStringBuilder(configured)
        {
            Pooling = false,
            Timeout = timeouts.ConnectTimeoutSeconds,
            CommandTimeout = timeouts.CommandTimeoutSeconds,
            CancellationTimeout = timeouts.CancellationTimeoutMilliseconds,
            ApplicationName = applicationName,
        }.ConnectionString;
}

/// <summary>
/// Owns the physical Npgsql connection, the underlying Npgsql transaction, and the DbContext while
/// synchronous application work is active. EF enlists via <c>UseTransaction</c> with
/// <c>transactionOwned: false</c>, so disposing the context never commits, rolls back, or disposes
/// the underlying transaction. Ambiguous handoff clears the tracker, disposes the non-owning
/// context/wrapper without network I/O, and hands the raw transport to the supervisor.
/// </summary>
internal sealed class AcceptanceDbSession : IAsyncDisposable
{
    private readonly NpgsqlConnection _connection;
    private readonly AcceptanceSessionTimeouts _timeouts;
    private readonly ISubmissionAcceptanceTestCoordination? _testCoordination;
    private PublicWebsiteDbContext? _context;
    private DbTransaction? _ownedTransaction;
    private IDbContextTransaction? _efTransaction;
    private int _transportSettled;
    private int _nonReusable;

    internal AcceptanceDbSession(
        NpgsqlConnection connection,
        PublicWebsiteDbContext context,
        AcceptanceSessionTimeouts timeouts,
        ISubmissionAcceptanceTestCoordination? testCoordination = null)
    {
        _connection = connection;
        _context = context;
        _timeouts = timeouts;
        _testCoordination = testCoordination;
    }

    public PublicWebsiteDbContext Context =>
        _context ?? throw new ObjectDisposedException(nameof(AcceptanceDbSession));

    public int CommandTimeoutSeconds => _timeouts.CommandTimeoutSeconds;

    /// <summary>
    /// Begins an Npgsql transaction outside EF, then enlists the context with
    /// <c>transactionOwned: false</c> so context disposal cannot roll it back.
    /// </summary>
    public async Task<IDbContextTransaction> BeginOwnedTransactionAsync(
        IsolationLevel isolationLevel,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_context is null, this);
        if (_ownedTransaction is not null || _efTransaction is not null)
        {
            throw new InvalidOperationException("A transaction is already open on this acceptance session.");
        }

        var npgsql = await _connection.BeginTransactionAsync(isolationLevel, cancellationToken);
        _ownedTransaction = npgsql;
        try
        {
            _efTransaction = await Context.Database.UseTransactionAsync(npgsql, cancellationToken)
                ?? throw new InvalidOperationException("EF failed to enlist the externally owned transaction.");
        }
        catch
        {
            await npgsql.DisposeAsync();
            _ownedTransaction = null;
            _efTransaction = null;
            throw;
        }

        return _efTransaction;
    }

    /// <summary>
    /// Disposes the non-owning EF wrapper and the completed underlying transaction so the same
    /// session can begin another owned transaction (for example reference-code retries).
    /// </summary>
    public async Task DisposeOwnedTransactionAsync()
    {
        var efTransaction = Interlocked.Exchange(ref _efTransaction, null);
        var ownedTransaction = Interlocked.Exchange(ref _ownedTransaction, null);
        if (efTransaction is not null)
        {
            try
            {
                await efTransaction.DisposeAsync();
            }
            catch
            {
            }
        }

        if (ownedTransaction is not null)
        {
            try
            {
                await ownedTransaction.DisposeAsync();
            }
            catch
            {
            }
        }
    }

    /// <summary>
    /// Bounds the server side of the open transaction. Applied with SET LOCAL so the values revert
    /// with the transaction, and ordered lock &lt; statement &lt; idle so a contended lock cannot
    /// consume the whole statement budget and an abandoned transaction cannot sit open forever.
    /// </summary>
    public async Task ApplyTransactionGuardsAsync(CancellationToken cancellationToken)
    {
        DbConnection connection = _connection;
        await using var command = connection.CreateCommand();
        command.Transaction = _ownedTransaction ?? Context.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandTimeout = _timeouts.CommandTimeoutSeconds;
        command.CommandText =
            $"""
            SET LOCAL lock_timeout = '{_timeouts.LockTimeoutMilliseconds}ms';
            SET LOCAL statement_timeout = '{_timeouts.StatementTimeoutMilliseconds}ms';
            SET LOCAL idle_in_transaction_session_timeout = '{_timeouts.IdleInTransactionTimeoutMilliseconds}ms';
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>
    /// Marks the connection as unfit for further work, so no close handshake is attempted on it and
    /// disposal goes straight to terminating the socket. Npgsql delivers its own PostgreSQL cancel
    /// request when a command token trips, and terminating the session is what finally releases any
    /// server-side lock the abandoned transaction still holds.
    /// </summary>
    public void MarkNonReusable() => Volatile.Write(ref _nonReusable, 1);

    /// <summary>
    /// Clears tracked entities, disposes the non-owning EF wrapper and DbContext without rolling
    /// back the underlying Npgsql transaction, and returns a transport handle that owns the raw
    /// transaction and connection for supervisor-bounded cleanup.
    /// </summary>
    public SupervisorTransportHandle ReleaseTransportOwnership()
    {
        if (Interlocked.Exchange(ref _transportSettled, 1) == 1)
        {
            throw new InvalidOperationException("The acceptance session was already settled.");
        }

        MarkNonReusable();
        var context = Interlocked.Exchange(ref _context, null);
        var efTransaction = Interlocked.Exchange(ref _efTransaction, null);
        var ownedTransaction = Interlocked.Exchange(ref _ownedTransaction, null);
        var connection = _connection;
        var coordination = _testCoordination;

        if (context is not null)
        {
            DetachTracked(context);
            try
            {
                // transactionOwned: false — wrapper dispose must not touch the Npgsql transaction.
                efTransaction?.Dispose();
            }
            catch
            {
            }

            try
            {
                context.Dispose();
            }
            catch
            {
                // The context cannot outlive the request; the transport is terminated regardless.
            }
        }

        coordination?.NotifyTransportRelinquished();

        return new SupervisorTransportHandle(async cancellationToken =>
        {
            try
            {
                if (ownedTransaction is not null)
                {
                    try
                    {
                        if (ownedTransaction.Connection is not null)
                        {
                            if (coordination?.ShouldStallTransportTerminate == true)
                            {
                                coordination.NotifyTransportTerminateEntered(cancellationToken);
                                coordination.AwaitTransportTerminate(cancellationToken);
                            }

                            await ownedTransaction.RollbackAsync(cancellationToken);
                        }
                    }
                    catch
                    {
                    }

                    try
                    {
                        await ownedTransaction.DisposeAsync();
                    }
                    catch
                    {
                    }
                }
            }
            finally
            {
                // Npgsql terminates the backend on dispose, which releases every server-side lock the
                // abandoned transaction still holds.
                await connection.DisposeAsync();
            }
        });
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _transportSettled, 1) == 1)
        {
            return;
        }

        var context = Interlocked.Exchange(ref _context, null);
        var efTransaction = Interlocked.Exchange(ref _efTransaction, null);
        var ownedTransaction = Interlocked.Exchange(ref _ownedTransaction, null);

        if (context is not null)
        {
            DetachTracked(context);
            try
            {
                efTransaction?.Dispose();
            }
            catch
            {
            }

            try
            {
                await context.DisposeAsync();
            }
            catch
            {
                // Disposal failures must not mask the outcome the caller already determined.
            }
        }

        if (ownedTransaction is not null)
        {
            try
            {
                await ownedTransaction.DisposeAsync();
            }
            catch
            {
            }
        }

        if (Volatile.Read(ref _nonReusable) == 0)
        {
            try
            {
                await _connection.CloseAsync();
            }
            catch
            {
                // Fall through to disposal, which terminates the backend.
            }
        }

        await _connection.DisposeAsync();
    }

    public void DetachTracked()
    {
        var context = _context;
        if (context is not null)
        {
            DetachTracked(context);
        }
    }

    private static void DetachTracked(DbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            entry.State = EntityState.Detached;
        }
    }
}

internal sealed class AcceptanceSessionTimeouts
{
    private const int MinimumAcceptanceSeconds = 1;
    private const int MaximumAcceptanceSeconds = 600;

    private AcceptanceSessionTimeouts(
        int commandTimeoutSeconds,
        int connectTimeoutSeconds,
        int cancellationTimeoutMilliseconds,
        int lockTimeoutMilliseconds,
        int statementTimeoutMilliseconds,
        int idleInTransactionTimeoutMilliseconds)
    {
        CommandTimeoutSeconds = commandTimeoutSeconds;
        ConnectTimeoutSeconds = connectTimeoutSeconds;
        CancellationTimeoutMilliseconds = cancellationTimeoutMilliseconds;
        LockTimeoutMilliseconds = lockTimeoutMilliseconds;
        StatementTimeoutMilliseconds = statementTimeoutMilliseconds;
        IdleInTransactionTimeoutMilliseconds = idleInTransactionTimeoutMilliseconds;
    }

    public int CommandTimeoutSeconds { get; }

    public int ConnectTimeoutSeconds { get; }

    public int CancellationTimeoutMilliseconds { get; }

    public int LockTimeoutMilliseconds { get; }

    public int StatementTimeoutMilliseconds { get; }

    public int IdleInTransactionTimeoutMilliseconds { get; }

    public static AcceptanceSessionTimeouts FromOptions(SubmissionsOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var acceptanceSeconds = Math.Clamp(
            options.Acceptance.DbTimeoutSeconds is > 0
                ? options.Acceptance.DbTimeoutSeconds.Value
                : SubmissionsDeadlineCalculator.DefaultDbAcceptanceTimeoutSeconds,
            MinimumAcceptanceSeconds,
            MaximumAcceptanceSeconds);
        var acceptanceMilliseconds = acceptanceSeconds * 1000;

        // The client token and the Npgsql command timeout still fire first. These server-side guards
        // are the backstop for a client that never gets to run its cancellation.
        var lockTimeout = Math.Max(500, acceptanceMilliseconds);
        var statementTimeout = Math.Max(lockTimeout + 1000, acceptanceMilliseconds * 2);
        var idleTimeout = statementTimeout + Math.Max(1000, acceptanceMilliseconds);
        return new AcceptanceSessionTimeouts(
            commandTimeoutSeconds: acceptanceSeconds,
            connectTimeoutSeconds: Math.Clamp(acceptanceSeconds, 2, 15),
            cancellationTimeoutMilliseconds: 2000,
            lockTimeoutMilliseconds: lockTimeout,
            statementTimeoutMilliseconds: statementTimeout,
            idleInTransactionTimeoutMilliseconds: idleTimeout);
    }
}
