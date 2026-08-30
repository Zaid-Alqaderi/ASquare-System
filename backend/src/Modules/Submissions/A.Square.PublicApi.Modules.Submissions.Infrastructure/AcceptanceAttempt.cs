using System.Data.Common;
using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal enum AcceptanceAttemptKind
{
    /// <summary>The transaction committed; the record is durable.</summary>
    Committed,

    /// <summary>A reference-code collision rolled back cleanly and the insert can be retried.</summary>
    RetryReference,

    /// <summary>The transaction rolled back for a known reason; nothing was written.</summary>
    KnownFailure,

    /// <summary>The outcome cannot be proven, so the session must be handed to the supervisor.</summary>
    Ambiguous,
}

internal sealed class AcceptanceAttempt<TRecord>
    where TRecord : class
{
    private AcceptanceAttempt(
        AcceptanceAttemptKind kind,
        TRecord? record,
        Exception? failure,
        IReadOnlyList<IQuarantineBlobLease> leases)
    {
        Kind = kind;
        Record = record;
        Failure = failure;
        Leases = leases;
    }

    public AcceptanceAttemptKind Kind { get; }

    public TRecord? Record { get; }

    public Exception? Failure { get; }

    public IReadOnlyList<IQuarantineBlobLease> Leases { get; }

    public static AcceptanceAttempt<TRecord> Committed(
        TRecord record,
        IReadOnlyList<IQuarantineBlobLease> leases) =>
        new(AcceptanceAttemptKind.Committed, record, null, leases);

    public static AcceptanceAttempt<TRecord> RetryReference(IReadOnlyList<IQuarantineBlobLease> leases) =>
        new(AcceptanceAttemptKind.RetryReference, null, null, leases);

    public static AcceptanceAttempt<TRecord> KnownFailure(
        Exception failure,
        IReadOnlyList<IQuarantineBlobLease> leases) =>
        new(AcceptanceAttemptKind.KnownFailure, null, failure, leases);

    public static AcceptanceAttempt<TRecord> Ambiguous(
        Exception failure,
        IReadOnlyList<IQuarantineBlobLease> leases) =>
        new(AcceptanceAttemptKind.Ambiguous, null, failure, leases);
}

internal static class AcceptanceFlow
{
    /// <summary>
    /// Floor for terminating an abandoned session out of band. Short acceptance budgets must not make
    /// a routine socket close look like a missed deadline, which would fail readiness closed.
    /// </summary>
    private static readonly TimeSpan MinimumSessionCleanupBudget = TimeSpan.FromSeconds(15);

    public static TimeSpan ResolveSessionCleanupBudget(ISubmissionCleanupSettings cleanup)
    {
        var configured = cleanup.AmbiguousOutcomeResolutionTimeout;
        return configured > MinimumSessionCleanupBudget ? configured : MinimumSessionCleanupBudget;
    }

    /// <summary>
    /// Rolls back a known failure and reports it as such, or reports the outcome as ambiguous when
    /// the rollback itself cannot be completed.
    /// </summary>
    public static async Task<AcceptanceAttempt<TRecord>> RollbackKnownAsync<TRecord>(
        AcceptanceDbSession session,
        IDbContextTransaction? transaction,
        Exception failure,
        IReadOnlyList<IQuarantineBlobLease> leases,
        CancellationToken cancellationToken)
        where TRecord : class
    {
        try
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            session.DetachTracked();
            return AcceptanceAttempt<TRecord>.KnownFailure(failure, leases);
        }
        catch (Exception rollbackFailure)
        {
            return AcceptanceAttempt<TRecord>.Ambiguous(rollbackFailure, leases);
        }
    }

    public static async Task<AcceptanceAttempt<TRecord>> RollbackForRetryAsync<TRecord>(
        AcceptanceDbSession session,
        IDbContextTransaction? transaction,
        IReadOnlyList<IQuarantineBlobLease> leases,
        CancellationToken cancellationToken)
        where TRecord : class
    {
        try
        {
            if (transaction is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
            }

            session.DetachTracked();
            return AcceptanceAttempt<TRecord>.RetryReference(leases);
        }
        catch (Exception rollbackFailure)
        {
            return AcceptanceAttempt<TRecord>.Ambiguous(rollbackFailure, leases);
        }
    }

    public static async Task DisposeQuietlyAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.DisposeAsync();
        }
        catch
        {
            // The transaction is only disposed after a proven outcome, so failures here are inert.
        }
    }

    public static async Task DisposeQuietlyAsync(AcceptanceDbSession session, IDbContextTransaction? transaction)
    {
        if (transaction is not null)
        {
            await DisposeQuietlyAsync(transaction);
        }

        try
        {
            await session.DisposeOwnedTransactionAsync();
        }
        catch
        {
        }
    }

    public static async Task DisposeQuietlyAsync(AcceptanceDbSession session)
    {
        try
        {
            await session.DisposeAsync();
        }
        catch
        {
            // Session disposal must never replace the outcome the caller already determined.
        }
    }

    /// <summary>
    /// Keeps leases protected until they expire without spending any network call, used when the
    /// database outcome is unknown and releasing could hand the blob to reconciliation too early.
    /// </summary>
    public static async Task AbandonLeasesAsync(IReadOnlyList<IQuarantineBlobLease> leases)
    {
        foreach (var lease in leases)
        {
            try
            {
                lease.AbandonUntilExpiry();
            }
            catch
            {
                // An unabandonable lease still expires on its own finite duration.
            }
        }

        await QuarantineBlobLeaseAcquisition.ReleaseQuietlyAsync(leases, TimeSpan.Zero);
    }

    public static bool IsUniqueViolation(DbUpdateException exception, string constraint) =>
        exception.InnerException is DbException db
        && db.SqlState == "23505"
        && db.Message.Contains(constraint, StringComparison.OrdinalIgnoreCase);

    public static void AddParameter(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
