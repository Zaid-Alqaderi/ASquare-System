using A.Square.PublicApi.Modules.Submissions.Domain;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class AcceptCareerApplication : IAcceptCareerApplication
{
    private readonly IApplicableOpportunityLookup _opportunityLookup;
    private readonly ICareerApplicationAcceptanceStore _store;
    private readonly ICareerAcceptanceOutcomeResolver _outcomeResolver;
    private readonly IQuarantineBlobStorage _blobStorage;
    private readonly ISubmissionReferenceCodeGenerator _referenceCodes;
    private readonly ISubmissionReadiness _readiness;
    private readonly ISubmissionCleanupSettings _cleanup;
    private readonly TimeProvider _timeProvider;
    private readonly ISubmissionAcceptanceTestCoordination? _testCoordination;

    public AcceptCareerApplication(
        IApplicableOpportunityLookup opportunityLookup,
        ICareerApplicationAcceptanceStore store,
        ICareerAcceptanceOutcomeResolver outcomeResolver,
        IQuarantineBlobStorage blobStorage,
        ISubmissionReferenceCodeGenerator referenceCodes,
        ISubmissionReadiness readiness,
        ISubmissionCleanupSettings cleanup,
        TimeProvider timeProvider,
        ISubmissionAcceptanceTestCoordination? testCoordination = null)
    {
        _opportunityLookup = opportunityLookup;
        _store = store;
        _outcomeResolver = outcomeResolver;
        _blobStorage = blobStorage;
        _referenceCodes = referenceCodes;
        _readiness = readiness;
        _cleanup = cleanup;
        _timeProvider = timeProvider;
        _testCoordination = testCoordination;
    }

    public async Task<SubmissionAcceptedDto> ExecuteAsync(
        CareerApplicationAcceptanceCommand command,
        CancellationToken cancellationToken)
    {
        var existing = await _store.FindByIdempotencyKeyAsync(command.IdempotencyKey, cancellationToken);
        var opportunity = await _opportunityLookup.FindAsync(command.OpportunitySlug, cancellationToken);

        var normalized = CareerApplicationValidator.Normalize(
            command.OpportunitySlug,
            command.ScalarFields,
            _readiness.PublicPrivacyPolicyVersion);
        var fingerprint = CanonicalFingerprint.CareerApplication(
            command.OpportunitySlug,
            normalized.FullName,
            normalized.Email,
            normalized.CoverNote,
            normalized.PrivacyConsent,
            normalized.PrivacyPolicyVersion,
            command.Cv);

        if (existing is not null)
        {
            return ReplayOrConflict(existing, fingerprint);
        }

        if (opportunity is null)
        {
            throw SubmissionException.OpportunityClosed();
        }

        StagedBlob? staged = null;
        var persistence = PersistenceAttempt.NotStarted;
        try
        {
            await using var fileStream = File.OpenRead(command.Cv.LocalPath);
            using var stageTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            stageTimeout.CancelAfter(_cleanup.BlobStageTimeout);
            staged = await _blobStorage.StageAsync(
                fileStream,
                command.Cv.DetectedContentType,
                command.Cv.Sha256Hex,
                "cv",
                command.CorrelationId,
                stageTimeout.Token);

            cancellationToken.ThrowIfCancellationRequested();

            var submittedAt = _timeProvider.GetUtcNow();
            var application = CreateApplication(
                command,
                opportunity.Id,
                normalized,
                fingerprint,
                submittedAt);
            var cv = CreateCv(application.Id, command.Cv, staged, submittedAt);

            persistence = PersistenceAttempt.InFlight;
            try
            {
                _testCoordination?.AwaitBeforeDatabaseInsert(cancellationToken);
                using var insertTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                insertTimeout.CancelAfter(_cleanup.DatabaseAcceptanceTimeout);
                var stored = await _store.InsertAsync(
                    new CareerApplicationAcceptanceInsertRequest
                    {
                        Application = application,
                        Cv = cv,
                        Receipt = CreateReceipt(application, command.CorrelationId),
                        OpportunitySlug = command.OpportunitySlug,
                        RebuildReceipt = rebuilt => CreateReceipt(rebuilt, command.CorrelationId),
                    },
                    insertTimeout.Token);
                persistence = PersistenceAttempt.Committed;
                return ToAccepted(stored.Application);
            }
            catch (DuplicateSubmissionKeyException)
            {
                persistence = PersistenceAttempt.DefiniteFailure;
                await CompensateAsync(staged);
                staged = null;
                var raced = await ResolveAcceptedAsync(command.IdempotencyKey, fingerprint);
                if (raced is null)
                {
                    throw SubmissionException.DependencyUnavailable();
                }

                return raced;
            }
            catch (SubmissionException)
            {
                persistence = PersistenceAttempt.DefiniteFailure;
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                persistence = PersistenceAttempt.Ambiguous;
                throw;
            }
            catch (Exception)
            {
                persistence = PersistenceAttempt.Ambiguous;
                var resolved = await ResolveAcceptedAsync(command.IdempotencyKey, fingerprint);
                if (resolved is not null)
                {
                    persistence = PersistenceAttempt.Committed;
                    staged = null;
                    return resolved;
                }

                if (await ConfirmAbsentAsync(command.IdempotencyKey))
                {
                    persistence = PersistenceAttempt.DefiniteFailure;
                    throw SubmissionException.DependencyUnavailable();
                }

                staged = null;
                throw SubmissionException.DependencyUnavailable();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (staged is not null && persistence != PersistenceAttempt.Committed)
            {
                var resolved = await ResolveAcceptedAsync(command.IdempotencyKey, fingerprint);
                if (resolved is not null)
                {
                    return resolved;
                }

                if (persistence is PersistenceAttempt.NotStarted or PersistenceAttempt.DefiniteFailure
                    || await ConfirmAbsentAsync(command.IdempotencyKey))
                {
                    await CompensateAsync(staged);
                }
            }

            throw;
        }
        catch (SubmissionException)
        {
            if (staged is not null && persistence != PersistenceAttempt.Committed)
            {
                if (persistence == PersistenceAttempt.Ambiguous)
                {
                    var resolved = await ResolveAcceptedAsync(command.IdempotencyKey, fingerprint);
                    if (resolved is not null)
                    {
                        return resolved;
                    }

                    if (!await ConfirmAbsentAsync(command.IdempotencyKey))
                    {
                        throw;
                    }
                }

                await CompensateAsync(staged);
            }

            throw;
        }
        catch (Exception)
        {
            if (staged is not null && persistence != PersistenceAttempt.Committed)
            {
                if (persistence == PersistenceAttempt.Ambiguous
                    && !await ConfirmAbsentAsync(command.IdempotencyKey))
                {
                    throw SubmissionException.DependencyUnavailable();
                }

                await CompensateAsync(staged);
            }

            throw SubmissionException.DependencyUnavailable();
        }
    }

    private async Task CompensateAsync(StagedBlob staged)
    {
        try
        {
            using var cleanup = SubmissionCleanupTokens.CreateIndependent(_cleanup.BlobCompensationDeleteTimeout);
            await _blobStorage.DeleteIdempotentAsync(staged.StorageKey, cleanup.Token);
        }
        catch (OperationCanceledException)
        {
            throw SubmissionException.DependencyUnavailable();
        }
        catch (Exception)
        {
            throw SubmissionException.DependencyUnavailable();
        }
    }

    private async Task<SubmissionAcceptedDto?> ResolveAcceptedAsync(Guid idempotencyKey, string fingerprint)
    {
        try
        {
            using var resolution = SubmissionCleanupTokens.CreateIndependent(
                _cleanup.AmbiguousOutcomeResolutionTimeout);
            var existing = await _outcomeResolver.FindFreshAsync(idempotencyKey, resolution.Token);
            if (existing is null)
            {
                return null;
            }

            if (!string.Equals(existing.Application.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                throw SubmissionException.IdempotencyConflict();
            }

            if (string.IsNullOrWhiteSpace(existing.Cv.StorageKey))
            {
                throw SubmissionException.DependencyUnavailable();
            }

            return ToAccepted(existing.Application);
        }
        catch (SubmissionException)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private async Task<bool> ConfirmAbsentAsync(Guid idempotencyKey)
    {
        try
        {
            using var resolution = SubmissionCleanupTokens.CreateIndependent(
                _cleanup.AmbiguousOutcomeResolutionTimeout);
            var existing = await _outcomeResolver.FindFreshAsync(idempotencyKey, resolution.Token);
            return existing is null;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private CareerApplication CreateApplication(
        CareerApplicationAcceptanceCommand command,
        Guid opportunityId,
        NormalizedCareerApplication normalized,
        string fingerprint,
        DateTimeOffset submittedAt)
    {
        return new CareerApplication
        {
            Id = Guid.NewGuid(),
            ReferenceCode = _referenceCodes.Generate(),
            IdempotencyKey = command.IdempotencyKey,
            RequestFingerprint = fingerprint,
            OpportunityId = opportunityId,
            ApplicantName = normalized.FullName,
            Email = normalized.Email,
            CoverNote = normalized.CoverNote,
            SecurityStatus = SubmissionSecurityStatuses.PendingScan,
            BusinessStatus = null,
            PrivacyConsentAt = submittedAt,
            PrivacyPolicyVersion = normalized.PrivacyPolicyVersion,
            CreatedAt = submittedAt,
        };
    }

    private static CvFile CreateCv(
        Guid applicationId,
        InspectedUpload upload,
        StagedBlob staged,
        DateTimeOffset submittedAt)
    {
        return new CvFile
        {
            Id = Guid.NewGuid(),
            ApplicationId = applicationId,
            OriginalFilename = upload.SanitizedFileName,
            StorageKey = staged.StorageKey,
            ContentType = upload.DetectedContentType,
            SizeBytes = upload.SizeBytes,
            Checksum = upload.Sha256Hex,
            ScanStatus = FileScanStatuses.Pending,
            UploadedAt = submittedAt,
        };
    }

    private static NotificationOutbox CreateReceipt(
        CareerApplication application,
        string correlationId)
    {
        _ = correlationId;
        return new NotificationOutbox
        {
            Id = Guid.NewGuid(),
            NotificationType = NotificationTypes.CareerApplicationReceipt,
            Recipient = application.Email,
            AggregateType = NotificationAggregateTypes.CareerApplication,
            AggregateId = application.Id,
            PayloadJson = NotificationPayloadJson.Create(
                NotificationTypes.CareerApplicationReceipt,
                application.ReferenceCode,
                application.CreatedAt),
            Status = NotificationOutboxStatuses.Pending,
            AttemptCount = 0,
            NextAttemptAt = application.CreatedAt,
            CreatedAt = application.CreatedAt,
        };
    }

    private static SubmissionAcceptedDto ReplayOrConflict(
        CareerApplicationAcceptanceRecord existing,
        string fingerprint)
    {
        if (!string.Equals(existing.Application.RequestFingerprint, fingerprint, StringComparison.Ordinal))
        {
            throw SubmissionException.IdempotencyConflict();
        }

        return ToAccepted(existing.Application);
    }

    private static SubmissionAcceptedDto ToAccepted(CareerApplication application) =>
        new(application.ReferenceCode, application.CreatedAt, SubmissionReceipts.Message);

    private enum PersistenceAttempt
    {
        NotStarted,
        InFlight,
        Committed,
        DefiniteFailure,
        Ambiguous,
    }
}
