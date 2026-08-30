using A.Square.PublicApi.Modules.Submissions.Domain;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class AcceptServiceRequest : IAcceptServiceRequest
{
    private readonly IPublishedDepartmentServiceLookup _selectionLookup;
    private readonly IServiceRequestAcceptanceStore _store;
    private readonly IServiceRequestAcceptanceOutcomeResolver _outcomeResolver;
    private readonly IQuarantineBlobStorage _blobStorage;
    private readonly ISubmissionReferenceCodeGenerator _referenceCodes;
    private readonly ISubmissionReadiness _readiness;
    private readonly ISubmissionCleanupSettings _cleanup;
    private readonly TimeProvider _timeProvider;
    private readonly ISubmissionAcceptanceTestCoordination? _testCoordination;

    public AcceptServiceRequest(
        IPublishedDepartmentServiceLookup selectionLookup,
        IServiceRequestAcceptanceStore store,
        IServiceRequestAcceptanceOutcomeResolver outcomeResolver,
        IQuarantineBlobStorage blobStorage,
        ISubmissionReferenceCodeGenerator referenceCodes,
        ISubmissionReadiness readiness,
        ISubmissionCleanupSettings cleanup,
        TimeProvider timeProvider,
        ISubmissionAcceptanceTestCoordination? testCoordination = null)
    {
        _selectionLookup = selectionLookup;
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
        ServiceRequestAcceptanceCommand command,
        CancellationToken cancellationToken)
    {
        var normalized = ServiceRequestValidator.Normalize(
            command.ScalarFields,
            _readiness.PublicPrivacyPolicyVersion);

        if (command.Attachments.Count > SubmissionLimits.MaxServiceAttachmentCount)
        {
            throw SubmissionException.FileTooLarge();
        }

        var totalBytes = command.Attachments.Sum(item => item.SizeBytes);
        if (totalBytes > SubmissionLimits.MaxServiceAttachmentTotalBytes)
        {
            throw SubmissionException.FileTooLarge();
        }

        var existing = await _store.FindByIdempotencyKeyAsync(command.IdempotencyKey, cancellationToken);
        var fingerprint = CanonicalFingerprint.ServiceRequest(
            normalized.DepartmentSlug,
            normalized.ServiceSlug,
            normalized.RequesterName,
            normalized.Email,
            normalized.Organization,
            normalized.RequestTitle,
            normalized.DetailedDescription,
            normalized.PreferredTimeline,
            normalized.PrivacyConsent,
            normalized.PrivacyPolicyVersion,
            command.Attachments);

        if (existing is not null)
        {
            return ReplayOrConflict(existing, fingerprint);
        }

        var selection = await _selectionLookup.FindAsync(
            normalized.DepartmentSlug,
            normalized.ServiceSlug,
            cancellationToken);
        if (selection is null)
        {
            throw SubmissionException.SelectionStale();
        }

        var staged = new List<StagedBlob>();
        var persistence = PersistenceAttempt.NotStarted;
        try
        {
            foreach (var attachment in command.Attachments)
            {
                await using var fileStream = File.OpenRead(attachment.LocalPath);
                using var stageTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                stageTimeout.CancelAfter(_cleanup.BlobStageTimeout);
                staged.Add(
                    await _blobStorage.StageAsync(
                        fileStream,
                        attachment.DetectedContentType,
                        attachment.Sha256Hex,
                        "attachment",
                        command.CorrelationId,
                        stageTimeout.Token));
            }

            cancellationToken.ThrowIfCancellationRequested();

            var submittedAt = _timeProvider.GetUtcNow();
            var hasFiles = command.Attachments.Count > 0;
            var request = CreateRequest(command, selection, normalized, fingerprint, submittedAt, hasFiles);
            var attachments = CreateAttachments(request.Id, command.Attachments, staged, submittedAt);
            var history = hasFiles ? null : CreateInitialHistory(request, command.CorrelationId);

            persistence = PersistenceAttempt.InFlight;
            try
            {
                _testCoordination?.AwaitBeforeDatabaseInsert(cancellationToken);
                using var insertTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                insertTimeout.CancelAfter(_cleanup.DatabaseAcceptanceTimeout);
                var stored = await _store.InsertAsync(
                    new ServiceRequestAcceptanceInsertRequest
                    {
                        Request = request,
                        Attachments = attachments,
                        InitialHistory = history,
                        OutboxRows = CreateOutbox(request, hasFiles, _readiness.StaffNotificationRecipient),
                        DepartmentSlug = normalized.DepartmentSlug,
                        ServiceSlug = normalized.ServiceSlug,
                        RebuildOutbox = rebuilt => CreateOutbox(
                            rebuilt,
                            hasFiles,
                            _readiness.StaffNotificationRecipient),
                    },
                    insertTimeout.Token);
                persistence = PersistenceAttempt.Committed;
                return ToAccepted(stored.Request);
            }
            catch (DuplicateSubmissionKeyException)
            {
                persistence = PersistenceAttempt.DefiniteFailure;
                await CompensateAsync(staged);
                staged.Clear();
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
                    staged.Clear();
                    return resolved;
                }

                if (await ConfirmAbsentAsync(command.IdempotencyKey))
                {
                    persistence = PersistenceAttempt.DefiniteFailure;
                    throw SubmissionException.DependencyUnavailable();
                }

                staged.Clear();
                throw SubmissionException.DependencyUnavailable();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (staged.Count > 0 && persistence != PersistenceAttempt.Committed)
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
            if (staged.Count > 0 && persistence != PersistenceAttempt.Committed)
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
            if (staged.Count > 0 && persistence != PersistenceAttempt.Committed)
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

    private async Task CompensateAsync(IReadOnlyList<StagedBlob> staged)
    {
        if (staged.Count == 0)
        {
            return;
        }

        Exception? firstFailure = null;
        foreach (var blob in staged)
        {
            try
            {
                using var cleanup = SubmissionCleanupTokens.CreateIndependent(
                    _cleanup.BlobCompensationDeleteTimeout);
                await _blobStorage.DeleteIdempotentAsync(blob.StorageKey, cleanup.Token);
            }
            catch (Exception exception)
            {
                firstFailure ??= exception;
            }
        }

        if (firstFailure is not null)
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

            if (!string.Equals(existing.Request.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                throw SubmissionException.IdempotencyConflict();
            }

            return ToAccepted(existing.Request);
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

    private ServiceRequest CreateRequest(
        ServiceRequestAcceptanceCommand command,
        PublishedDepartmentSelection selection,
        NormalizedServiceRequest normalized,
        string fingerprint,
        DateTimeOffset submittedAt,
        bool hasFiles)
    {
        return new ServiceRequest
        {
            Id = Guid.NewGuid(),
            ReferenceCode = _referenceCodes.Generate(),
            IdempotencyKey = command.IdempotencyKey,
            RequestFingerprint = fingerprint,
            DepartmentId = selection.DepartmentId,
            ServiceId = selection.ServiceId,
            RequesterName = normalized.RequesterName,
            Email = normalized.Email,
            Organization = normalized.Organization,
            RequestTitle = normalized.RequestTitle,
            DetailedDescription = normalized.DetailedDescription,
            PreferredTimeline = normalized.PreferredTimeline,
            SecurityStatus = hasFiles
                ? SubmissionSecurityStatuses.PendingScan
                : SubmissionSecurityStatuses.Clean,
            BusinessStatus = hasFiles ? null : ServiceRequestBusinessStatuses.Submitted,
            PrivacyConsentAt = submittedAt,
            PrivacyPolicyVersion = normalized.PrivacyPolicyVersion,
            CreatedAt = submittedAt,
        };
    }

    private static IReadOnlyList<ServiceRequestAttachment> CreateAttachments(
        Guid requestId,
        IReadOnlyList<InspectedUpload> uploads,
        IReadOnlyList<StagedBlob> staged,
        DateTimeOffset submittedAt)
    {
        if (uploads.Count == 0)
        {
            return [];
        }

        var attachments = new List<ServiceRequestAttachment>(uploads.Count);
        for (var index = 0; index < uploads.Count; index++)
        {
            attachments.Add(
                new ServiceRequestAttachment
                {
                    Id = Guid.NewGuid(),
                    ServiceRequestId = requestId,
                    OriginalFilename = uploads[index].SanitizedFileName,
                    StorageKey = staged[index].StorageKey,
                    ContentType = uploads[index].DetectedContentType,
                    SizeBytes = uploads[index].SizeBytes,
                    Checksum = uploads[index].Sha256Hex,
                    ScanStatus = FileScanStatuses.Pending,
                    UploadedAt = submittedAt,
                });
        }

        return attachments;
    }

    private static ServiceRequestStatusHistory CreateInitialHistory(
        ServiceRequest request,
        string correlationId)
    {
        return new ServiceRequestStatusHistory
        {
            Id = Guid.NewGuid(),
            ServiceRequestId = request.Id,
            PreviousBusinessStatus = null,
            NewBusinessStatus = ServiceRequestBusinessStatuses.Submitted,
            ChangedAt = request.CreatedAt,
            ReviewerSubject = SystemActors.ReviewerSubject,
            Reason = SystemActors.AcceptanceReason,
            CorrelationId = TruncateCorrelation(correlationId),
        };
    }

    private static IReadOnlyList<NotificationOutbox> CreateOutbox(
        ServiceRequest request,
        bool hasFiles,
        string? staffRecipient)
    {
        var rows = new List<NotificationOutbox>
        {
            new()
            {
                Id = Guid.NewGuid(),
                NotificationType = NotificationTypes.ServiceRequestReceipt,
                Recipient = request.Email,
                AggregateType = NotificationAggregateTypes.ServiceRequest,
                AggregateId = request.Id,
                PayloadJson = NotificationPayloadJson.Create(
                    NotificationTypes.ServiceRequestReceipt,
                    request.ReferenceCode,
                    request.CreatedAt),
                Status = NotificationOutboxStatuses.Pending,
                AttemptCount = 0,
                NextAttemptAt = request.CreatedAt,
                CreatedAt = request.CreatedAt,
            },
        };

        if (!hasFiles)
        {
            if (string.IsNullOrWhiteSpace(staffRecipient))
            {
                throw SubmissionException.DependencyUnavailable();
            }

            rows.Add(
                new NotificationOutbox
                {
                    Id = Guid.NewGuid(),
                    NotificationType = NotificationTypes.ServiceRequestStaff,
                    Recipient = staffRecipient,
                    AggregateType = NotificationAggregateTypes.ServiceRequest,
                    AggregateId = request.Id,
                    PayloadJson = NotificationPayloadJson.Create(
                        NotificationTypes.ServiceRequestStaff,
                        request.ReferenceCode,
                        request.CreatedAt),
                    Status = NotificationOutboxStatuses.Pending,
                    AttemptCount = 0,
                    NextAttemptAt = request.CreatedAt,
                    CreatedAt = request.CreatedAt,
                });
        }

        return rows;
    }

    private static string? TruncateCorrelation(string correlationId)
    {
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            return null;
        }

        return correlationId.Length <= 100 ? correlationId : correlationId[..100];
    }

    private static SubmissionAcceptedDto ReplayOrConflict(
        ServiceRequestAcceptanceRecord existing,
        string fingerprint)
    {
        if (!string.Equals(existing.Request.RequestFingerprint, fingerprint, StringComparison.Ordinal))
        {
            throw SubmissionException.IdempotencyConflict();
        }

        return ToAccepted(existing.Request);
    }

    private static SubmissionAcceptedDto ToAccepted(ServiceRequest request) =>
        new(request.ReferenceCode, request.CreatedAt, SubmissionReceipts.Message);

    private enum PersistenceAttempt
    {
        NotStarted,
        InFlight,
        Committed,
        DefiniteFailure,
        Ambiguous,
    }
}
