using System.Data;
using System.Runtime.ExceptionServices;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class EfServiceRequestAcceptanceStore : IServiceRequestAcceptanceStore
{
    private const int MaxReferenceRetries = 5;
    private const string DiagnosticCategory = "service-request-acceptance";

    private readonly PublicWebsiteDbContext _readContext;
    private readonly IAcceptanceDbSessionFactory _sessions;
    private readonly ISubmissionCleanupSupervisor _supervisor;
    private readonly ISubmissionReferenceCodeGenerator _referenceCodes;
    private readonly IQuarantineBlobStorage _blobStorage;
    private readonly ISubmissionCleanupSettings _cleanup;
    private readonly TimeProvider _timeProvider;
    private readonly ISubmissionAcceptanceTestCoordination? _testCoordination;

    public EfServiceRequestAcceptanceStore(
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

    public async Task<ServiceRequestAcceptanceRecord?> FindByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken)
    {
        var request = await _readContext.Set<ServiceRequest>()
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.IdempotencyKey == idempotencyKey, cancellationToken);
        if (request is null)
        {
            return null;
        }

        var attachments = await _readContext.Set<ServiceRequestAttachment>()
            .AsNoTracking()
            .Where(item => item.ServiceRequestId == request.Id)
            .ToListAsync(cancellationToken);
        return new ServiceRequestAcceptanceRecord
        {
            Request = request,
            Attachments = attachments,
        };
    }

    /// <summary>
    /// Reserves supervisor capacity, then runs the insert on a session this method owns outright.
    /// Proven outcomes close the database side before any blob lease is released; an unproven outcome
    /// abandons its leases and hands the connection to the supervisor for out-of-band termination.
    /// </summary>
    public async Task<ServiceRequestAcceptanceRecord> InsertAsync(
        ServiceRequestAcceptanceInsertRequest request,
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
                        request.Request.ReferenceCode = _referenceCodes.Generate();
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

    private async Task<AcceptanceAttempt<ServiceRequestAcceptanceRecord>> RunAttemptAsync(
        AcceptanceDbSession session,
        ServiceRequestAcceptanceInsertRequest request,
        int attempt,
        CancellationToken insertCt)
    {
        IReadOnlyList<IQuarantineBlobLease> leases = [];
        IDbContextTransaction? transaction = null;
        var ambiguous = false;
        try
        {
            var storageKeys = request.Attachments
                .Select(attachment => attachment.StorageKey)
                .ToArray();
            transaction = await session.BeginOwnedTransactionAsync(
                IsolationLevel.ReadCommitted,
                insertCt);
            await session.ApplyTransactionGuardsAsync(insertCt);
            _testCoordination?.MaybeThrowAmbiguousFailure();
            await PostgreSqlAdvisoryLocks.AcquireSortedAsync(
                session.Context,
                StorageKeyAdvisoryLocks.DeriveSorted(storageKeys),
                insertCt,
                _testCoordination);

            var selection = await LockPublishedSelectionAsync(
                session,
                request.DepartmentSlug,
                request.ServiceSlug,
                insertCt);
            if (selection is null)
            {
                return await AcceptanceFlow.RollbackKnownAsync<ServiceRequestAcceptanceRecord>(
                    session,
                    transaction,
                    SubmissionException.SelectionStale(),
                    leases,
                    insertCt);
            }

            _testCoordination?.NotifyAfterApplicabilityLock(insertCt);

            leases = await QuarantineBlobLeaseAcquisition.AcquireSortedAsync(
                _blobStorage,
                storageKeys,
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
                foreach (var storageKey in storageKeys)
                {
                    if (!await _blobStorage.ExistsAsync(storageKey, existsTimeout.Token))
                    {
                        return await AcceptanceFlow.RollbackKnownAsync<ServiceRequestAcceptanceRecord>(
                            session,
                            transaction,
                            SubmissionException.DependencyUnavailable(),
                            leases,
                            insertCt);
                    }
                }
            }

            request.Request.DepartmentId = selection.Value.DepartmentId;
            request.Request.ServiceId = selection.Value.ServiceId;

            var outbox = request.RebuildOutbox(request.Request);
            session.Context.Set<ServiceRequest>().Add(request.Request);
            session.Context.Set<ServiceRequestAttachment>().AddRange(request.Attachments);
            if (request.InitialHistory is not null)
            {
                session.Context.Set<ServiceRequestStatusHistory>().Add(request.InitialHistory);
            }

            session.Context.Set<NotificationOutbox>().AddRange(outbox);
            await session.Context.SaveChangesAsync(insertCt);
            await transaction.CommitAsync(insertCt);
            return AcceptanceAttempt<ServiceRequestAcceptanceRecord>.Committed(
                new ServiceRequestAcceptanceRecord
                {
                    Request = request.Request,
                    Attachments = request.Attachments,
                },
                leases);
        }
        catch (DbUpdateException exception)
            when (AcceptanceFlow.IsUniqueViolation(exception, "ix_service_requests_idempotency_key"))
        {
            return await AcceptanceFlow.RollbackKnownAsync<ServiceRequestAcceptanceRecord>(
                session,
                transaction,
                new DuplicateSubmissionKeyException(),
                leases,
                insertCt);
        }
        catch (DbUpdateException exception)
            when (AcceptanceFlow.IsUniqueViolation(exception, "ix_service_requests_reference_code")
                && attempt < MaxReferenceRetries - 1)
        {
            return await AcceptanceFlow.RollbackForRetryAsync<ServiceRequestAcceptanceRecord>(
                session,
                transaction,
                leases,
                insertCt);
        }
        catch (SubmissionException exception)
        {
            return await AcceptanceFlow.RollbackKnownAsync<ServiceRequestAcceptanceRecord>(
                session,
                transaction,
                exception,
                leases,
                insertCt);
        }
        catch (OperationCanceledException)
        {
            return await AcceptanceFlow.RollbackKnownAsync<ServiceRequestAcceptanceRecord>(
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
            return AcceptanceAttempt<ServiceRequestAcceptanceRecord>.Ambiguous(exception, leases);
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

    private static async Task<(Guid DepartmentId, Guid? ServiceId)?> LockPublishedSelectionAsync(
        AcceptanceDbSession session,
        string departmentSlug,
        string? serviceSlug,
        CancellationToken cancellationToken)
    {
        var connection = session.Context.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var departmentCommand = connection.CreateCommand();
        departmentCommand.Transaction = session.Context.Database.CurrentTransaction?.GetDbTransaction();
        departmentCommand.CommandTimeout = session.CommandTimeoutSeconds;
        departmentCommand.CommandText =
            """
            SELECT id
            FROM departments
            WHERE slug = @slug AND is_published = TRUE
            FOR UPDATE
            """;
        AcceptanceFlow.AddParameter(departmentCommand, "@slug", departmentSlug);
        var departmentResult = await departmentCommand.ExecuteScalarAsync(cancellationToken);
        if (departmentResult is not Guid departmentId)
        {
            return null;
        }

        if (serviceSlug is null)
        {
            return (departmentId, null);
        }

        await using var serviceCommand = connection.CreateCommand();
        serviceCommand.Transaction = session.Context.Database.CurrentTransaction?.GetDbTransaction();
        serviceCommand.CommandTimeout = session.CommandTimeoutSeconds;
        serviceCommand.CommandText =
            """
            SELECT id
            FROM services
            WHERE slug = @slug
              AND department_id = @departmentId
              AND is_published = TRUE
            FOR UPDATE
            """;
        AcceptanceFlow.AddParameter(serviceCommand, "@slug", serviceSlug);
        AcceptanceFlow.AddParameter(serviceCommand, "@departmentId", departmentId);
        var serviceResult = await serviceCommand.ExecuteScalarAsync(cancellationToken);
        return serviceResult is Guid serviceId ? (departmentId, serviceId) : null;
    }
}
