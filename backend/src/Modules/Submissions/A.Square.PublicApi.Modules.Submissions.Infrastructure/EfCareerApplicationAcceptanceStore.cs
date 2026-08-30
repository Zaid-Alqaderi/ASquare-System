using System.Data;
using System.Runtime.ExceptionServices;
using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class EfCareerApplicationAcceptanceStore : ICareerApplicationAcceptanceStore
{
    private const int MaxReferenceRetries = 5;
    private const string DiagnosticCategory = "career-application-acceptance";

    private readonly PublicWebsiteDbContext _readContext;
    private readonly IAcceptanceDbSessionFactory _sessions;
    private readonly ISubmissionCleanupSupervisor _supervisor;
    private readonly ISubmissionReferenceCodeGenerator _referenceCodes;
    private readonly IQuarantineBlobStorage _blobStorage;
    private readonly ISubmissionCleanupSettings _cleanup;
    private readonly TimeProvider _timeProvider;
    private readonly ISubmissionAcceptanceTestCoordination? _testCoordination;

    public EfCareerApplicationAcceptanceStore(
        PublicWebsiteDbContext dbContext,
        IAcceptanceDbSessionFactory sessions,
        ISubmissionCleanupSupervisor supervisor,
        ISubmissionReferenceCodeGenerator referenceCodes,
        IQuarantineBlobStorage blobStorage,
        ISubmissionCleanupSettings cleanup,
        TimeProvider timeProvider,
        ISubmissionAcceptanceTestCoordination? testCoordination = null)
    {
        _readContext = dbContext;
        _sessions = sessions;
        _supervisor = supervisor;
        _referenceCodes = referenceCodes;
        _blobStorage = blobStorage;
        _cleanup = cleanup;
        _timeProvider = timeProvider;
        _testCoordination = testCoordination;
    }

    public async Task<CareerApplicationAcceptanceRecord?> FindByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken)
    {
        var application = await _readContext.Set<CareerApplication>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.IdempotencyKey == idempotencyKey, cancellationToken);
        if (application is null)
        {
            return null;
        }

        var cv = await _readContext.Set<CvFile>()
            .AsNoTracking()
            .SingleAsync(item => item.ApplicationId == application.Id, cancellationToken);
        return new CareerApplicationAcceptanceRecord
        {
            Application = application,
            Cv = cv,
        };
    }

    /// <summary>
    /// Reserves supervisor capacity, then runs the insert on a session this method owns outright.
    /// Proven outcomes close the database side before any blob lease is released; an unproven outcome
    /// abandons its leases and hands the connection to the supervisor for out-of-band termination.
    /// </summary>
    public async Task<CareerApplicationAcceptanceRecord> InsertAsync(
        CareerApplicationAcceptanceInsertRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        using var insertTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_cleanup.DatabaseAcceptanceTimeout > TimeSpan.Zero)
        {
            insertTimeout.CancelAfter(_cleanup.DatabaseAcceptanceTimeout);
        }

        var insertCt = insertTimeout.Token;
        var reservation = await _supervisor.ReserveAcceptanceAsync(cancellationToken);
        AcceptanceDbSession session;
        try
        {
            session = await _sessions.CreateAsync(insertCt);
        }
        catch
        {
            reservation.Release();
            throw;
        }

        var settled = false;
        try
        {
            for (var attempt = 0; attempt < MaxReferenceRetries; attempt++)
            {
                var outcome = await RunAttemptAsync(session, request, attempt, insertCt);
                switch (outcome.Kind)
                {
                    case AcceptanceAttemptKind.Committed:
                        await AcceptanceFlow.DisposeQuietlyAsync(session);
                        await ReleaseLeasesAsync(outcome.Leases);
                        reservation.Release();
                        settled = true;
                        return outcome.Record!;

                    case AcceptanceAttemptKind.KnownFailure:
                        await AcceptanceFlow.DisposeQuietlyAsync(session);
                        await ReleaseLeasesAsync(outcome.Leases);
                        reservation.Release();
                        settled = true;
                        ExceptionDispatchInfo.Throw(outcome.Failure!);
                        break;

                    case AcceptanceAttemptKind.RetryReference:
                        await ReleaseLeasesAsync(outcome.Leases);
                        request.Application.ReferenceCode = _referenceCodes.Generate();
                        break;

                    default:
                        await AcceptanceFlow.AbandonLeasesAsync(outcome.Leases);
                        session.MarkNonReusable();
                        reservation.ConvertToJob(
                            session.ReleaseTransportOwnership(),
                            SupervisorCleanupState.Ambiguous,
                            _timeProvider.GetUtcNow() + AcceptanceFlow.ResolveSessionCleanupBudget(_cleanup),
                            DiagnosticCategory);
                        settled = true;
                        ExceptionDispatchInfo.Throw(outcome.Failure!);
                        break;
                }
            }

            await AcceptanceFlow.DisposeQuietlyAsync(session);
            reservation.Release();
            settled = true;
            throw SubmissionException.DependencyUnavailable();
        }
        finally
        {
            if (!settled)
            {
                // No settle path ran, so the session cannot be accounted for. Close what can still be
                // closed here and fail closed on the slot itself.
                await AcceptanceFlow.DisposeQuietlyAsync(session);
                await reservation.DisposeAsync();
            }
        }
    }

    private async Task<AcceptanceAttempt<CareerApplicationAcceptanceRecord>> RunAttemptAsync(
        AcceptanceDbSession session,
        CareerApplicationAcceptanceInsertRequest request,
        int attempt,
        CancellationToken insertCt)
    {
        IReadOnlyList<IQuarantineBlobLease> leases = [];
        IDbContextTransaction? transaction = null;
        var ambiguous = false;
        try
        {
            transaction = await session.BeginOwnedTransactionAsync(
                IsolationLevel.ReadCommitted,
                insertCt);
            await session.ApplyTransactionGuardsAsync(insertCt);
            _testCoordination?.MaybeThrowAmbiguousFailure();
            await PostgreSqlAdvisoryLocks.AcquireSortedAsync(
                session.Context,
                StorageKeyAdvisoryLocks.DeriveSorted([request.Cv.StorageKey]),
                insertCt,
                _testCoordination);

            var opportunityId = await LockApplicableOpportunityAsync(session, request.OpportunitySlug, insertCt);
            if (opportunityId is null)
            {
                return await AcceptanceFlow.RollbackKnownAsync<CareerApplicationAcceptanceRecord>(
                    session,
                    transaction,
                    SubmissionException.OpportunityClosed(),
                    leases,
                    insertCt);
            }

            _testCoordination?.NotifyAfterApplicabilityLock(insertCt);

            leases = await QuarantineBlobLeaseAcquisition.AcquireSortedAsync(
                _blobStorage,
                [request.Cv.StorageKey],
                insertCt,
                _cleanup.BlobLeaseReleaseTimeout,
                _testCoordination);

            using (var existsTimeout = CancellationTokenSource.CreateLinkedTokenSource(insertCt))
            {
                if (_cleanup.BlobExistenceTimeout > TimeSpan.Zero)
                {
                    existsTimeout.CancelAfter(_cleanup.BlobExistenceTimeout);
                }

                _testCoordination?.AwaitBlobExistenceCheck(existsTimeout.Token);
                if (!await _blobStorage.ExistsAsync(request.Cv.StorageKey, existsTimeout.Token))
                {
                    return await AcceptanceFlow.RollbackKnownAsync<CareerApplicationAcceptanceRecord>(
                        session,
                        transaction,
                        SubmissionException.DependencyUnavailable(),
                        leases,
                        insertCt);
                }
            }

            request.Application.OpportunityId = opportunityId.Value;
            var receipt = request.RebuildReceipt(request.Application);
            session.Context.Set<CareerApplication>().Add(request.Application);
            session.Context.Set<CvFile>().Add(request.Cv);
            session.Context.Set<NotificationOutbox>().Add(receipt);
            await session.Context.SaveChangesAsync(insertCt);
            await transaction.CommitAsync(insertCt);
            return AcceptanceAttempt<CareerApplicationAcceptanceRecord>.Committed(
                new CareerApplicationAcceptanceRecord
                {
                    Application = request.Application,
                    Cv = request.Cv,
                },
                leases);
        }
        catch (DbUpdateException exception)
            when (AcceptanceFlow.IsUniqueViolation(exception, "ix_career_applications_idempotency_key"))
        {
            return await AcceptanceFlow.RollbackKnownAsync<CareerApplicationAcceptanceRecord>(
                session,
                transaction,
                new DuplicateSubmissionKeyException(),
                leases,
                insertCt);
        }
        catch (DbUpdateException exception)
            when (AcceptanceFlow.IsUniqueViolation(exception, "ix_career_applications_reference_code")
                && attempt < MaxReferenceRetries - 1)
        {
            return await AcceptanceFlow.RollbackForRetryAsync<CareerApplicationAcceptanceRecord>(
                session,
                transaction,
                leases,
                insertCt);
        }
        catch (SubmissionException exception)
        {
            return await AcceptanceFlow.RollbackKnownAsync<CareerApplicationAcceptanceRecord>(
                session,
                transaction,
                exception,
                leases,
                insertCt);
        }
        catch (OperationCanceledException)
        {
            return await AcceptanceFlow.RollbackKnownAsync<CareerApplicationAcceptanceRecord>(
                session,
                transaction,
                SubmissionException.DependencyUnavailable(),
                leases,
                CancellationToken.None);
        }
        catch (Exception exception)
        {
            // The transaction is deliberately left alone: rolling back over a connection whose state
            // is unknown is exactly the call that can block forever.
            ambiguous = true;
            return AcceptanceAttempt<CareerApplicationAcceptanceRecord>.Ambiguous(exception, leases);
        }
        finally
        {
            if (transaction is not null && !ambiguous)
            {
                await AcceptanceFlow.DisposeQuietlyAsync(session, transaction);
            }
        }
    }

    private Task ReleaseLeasesAsync(IReadOnlyList<IQuarantineBlobLease> leases) =>
        QuarantineBlobLeaseAcquisition.ReleaseQuietlyAsync(leases, _cleanup.BlobLeaseReleaseTimeout);

    private async Task<Guid?> LockApplicableOpportunityAsync(
        AcceptanceDbSession session,
        string slug,
        CancellationToken cancellationToken)
    {
        var utcNow = _timeProvider.GetUtcNow();
        var connection = session.Context.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = session.Context.Database.CurrentTransaction?.GetDbTransaction();
        command.CommandTimeout = session.CommandTimeoutSeconds;
        command.CommandText =
            """
            SELECT o.id
            FROM career_opportunities AS o
            INNER JOIN departments AS d ON d.id = o.department_id
            WHERE o.slug = @slug
              AND o.status = @status
              AND o.published_at IS NOT NULL
              AND o.published_at <= @utcNow
              AND (o.deadline IS NULL OR o.deadline >= @utcNow)
              AND d.is_published = TRUE
            FOR UPDATE OF o
            """;
        AcceptanceFlow.AddParameter(command, "@slug", slug);
        AcceptanceFlow.AddParameter(command, "@status", CareerOpportunityStatuses.Open);
        AcceptanceFlow.AddParameter(command, "@utcNow", utcNow);

        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is Guid id ? id : null;
    }
}
