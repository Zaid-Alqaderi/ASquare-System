using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Workers;

internal sealed class AttachmentScanBackgroundService(
    IServiceScopeFactory scopeFactory,
    IOptions<SubmissionsWorkerOptions> workerOptions,
    TimeProvider timeProvider,
    ILogger<AttachmentScanBackgroundService> logger) : BackgroundService
{
    private const string ScanCleanReason = "system-scan-clean";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!workerOptions.Value.Enabled)
        {
            logger.LogInformation("Attachment scan worker is disabled by configuration.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Attachment scan worker iteration failed.");
            }

            var delay = TimeSpan.FromSeconds(Math.Max(1, workerOptions.Value.PollIntervalSeconds));
            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    internal async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IInternalSystemDbSession>();
        var objectStore = scope.ServiceProvider.GetRequiredService<IFileObjectStore>();
        var scanner = scope.ServiceProvider.GetRequiredService<IFileScanner>();
        var options = workerOptions.Value;
        var batchSize = Math.Max(1, options.BatchSize);

        await ProcessServiceRequestAttachmentsAsync(db, objectStore, scanner, batchSize, cancellationToken);
        await ProcessCvFilesAsync(db, objectStore, scanner, batchSize, cancellationToken);
    }

    private async Task ProcessServiceRequestAttachmentsAsync(
        IInternalSystemDbSession db,
        IFileObjectStore objectStore,
        IFileScanner scanner,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var pending = await db.Set<ServiceRequestAttachment>()
            .Where(attachment => attachment.ScanStatus == FileScanStatuses.Pending)
            .OrderBy(attachment => attachment.UploadedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var touchedParents = new HashSet<Guid>();

        foreach (var attachment in pending)
        {
            try
            {
                await using var stream = await objectStore.OpenReadAsync(
                    SubmissionFileStorage.Container,
                    attachment.StorageKey,
                    cancellationToken);
                var verdict = await scanner.ScanAsync(
                    stream,
                    attachment.OriginalFilename,
                    cancellationToken);
                attachment.ScanStatus = verdict switch
                {
                    FileScanVerdict.Clean => FileScanStatuses.Clean,
                    FileScanVerdict.Malicious => FileScanStatuses.Malicious,
                    _ => FileScanStatuses.Failed,
                };
                attachment.ScannedAt = now;
                touchedParents.Add(attachment.ServiceRequestId);
            }
            catch (Exception ex)
            {
                attachment.ScanStatus = FileScanStatuses.Failed;
                attachment.ScannedAt = now;
                touchedParents.Add(attachment.ServiceRequestId);
                logger.LogWarning(
                    ex,
                    "Failed scanning attachment {AttachmentId} via StorageKey.",
                    attachment.Id);
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var parentId in touchedParents)
        {
            await TryRollupServiceRequestAsync(db, parentId, cancellationToken);
        }
    }

    private async Task ProcessCvFilesAsync(
        IInternalSystemDbSession db,
        IFileObjectStore objectStore,
        IFileScanner scanner,
        int batchSize,
        CancellationToken cancellationToken)
    {
        var pending = await db.Set<CvFile>()
            .Where(cv => cv.ScanStatus == FileScanStatuses.Pending)
            .OrderBy(cv => cv.UploadedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        var touchedParents = new HashSet<Guid>();

        foreach (var cv in pending)
        {
            try
            {
                await using var stream = await objectStore.OpenReadAsync(SubmissionFileStorage.Container, cv.StorageKey, cancellationToken);
                var verdict = await scanner.ScanAsync(stream, cv.OriginalFilename, cancellationToken);
                cv.ScanStatus = verdict switch
                {
                    FileScanVerdict.Clean => FileScanStatuses.Clean,
                    FileScanVerdict.Malicious => FileScanStatuses.Malicious,
                    _ => FileScanStatuses.Failed,
                };
                cv.ScannedAt = now;
                touchedParents.Add(cv.ApplicationId);
            }
            catch (Exception ex)
            {
                cv.ScanStatus = FileScanStatuses.Failed;
                cv.ScannedAt = now;
                touchedParents.Add(cv.ApplicationId);
                logger.LogWarning(
                    ex,
                    "Failed scanning CV {CvFileId} via StorageKey.",
                    cv.Id);
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        foreach (var parentId in touchedParents)
        {
            await TryRollupCareerApplicationAsync(db, parentId, cancellationToken);
        }
    }

    private async Task TryRollupServiceRequestAsync(
        IInternalSystemDbSession db,
        Guid serviceRequestId,
        CancellationToken cancellationToken)
    {
        var parent = await db.Set<ServiceRequest>()
            .SingleOrDefaultAsync(row => row.Id == serviceRequestId, cancellationToken);
        if (parent is null)
        {
            return;
        }

        // Only transition from the initial post-upload security gate.
        if (parent.SecurityStatus != SubmissionSecurityStatuses.PendingScan
            || parent.BusinessStatus is not null)
        {
            return;
        }

        var attachments = await db.Set<ServiceRequestAttachment>()
            .Where(row => row.ServiceRequestId == serviceRequestId)
            .ToListAsync(cancellationToken);

        if (attachments.Count == 0
            || attachments.Any(row => row.ScanStatus == FileScanStatuses.Pending))
        {
            return;
        }

        if (attachments.Any(row => row.ScanStatus == FileScanStatuses.Malicious))
        {
            if (parent.SecurityStatus == SubmissionSecurityStatuses.PendingScan
                && parent.BusinessStatus is null)
            {
                parent.SecurityStatus = SubmissionSecurityStatuses.SecurityRejected;
                parent.BusinessStatus = null;
                await db.SaveChangesAsync(cancellationToken);
            }

            return;
        }

        if (attachments.Any(row => row.ScanStatus == FileScanStatuses.Failed))
        {
            if (parent.SecurityStatus == SubmissionSecurityStatuses.PendingScan
                && parent.BusinessStatus is null)
            {
                parent.SecurityStatus = SubmissionSecurityStatuses.ScanFailed;
                parent.BusinessStatus = null;
                await db.SaveChangesAsync(cancellationToken);
            }

            return;
        }

        if (!attachments.All(row => row.ScanStatus == FileScanStatuses.Clean))
        {
            return;
        }

        // Re-check gate immediately before mutating — do not overwrite later states.
        if (parent.SecurityStatus != SubmissionSecurityStatuses.PendingScan
            || parent.BusinessStatus is not null)
        {
            return;
        }

        var previousBusiness = parent.BusinessStatus;
        parent.SecurityStatus = SubmissionSecurityStatuses.Clean;
        parent.BusinessStatus = ServiceRequestBusinessStatuses.Submitted;

        db.Set<ServiceRequestStatusHistory>().Add(new ServiceRequestStatusHistory
        {
            Id = Guid.NewGuid(),
            ServiceRequestId = parent.Id,
            PreviousBusinessStatus = previousBusiness,
            NewBusinessStatus = ServiceRequestBusinessStatuses.Submitted,
            ChangedAt = timeProvider.GetUtcNow(),
            ReviewerSubject = SystemActors.ReviewerSubject,
            ReviewerDisplaySnapshot = null,
            Reason = ScanCleanReason,
            CorrelationId = null,
        });

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task TryRollupCareerApplicationAsync(
        IInternalSystemDbSession db,
        Guid applicationId,
        CancellationToken cancellationToken)
    {
        var parent = await db.Set<CareerApplication>()
            .SingleOrDefaultAsync(row => row.Id == applicationId, cancellationToken);
        if (parent is null)
        {
            return;
        }

        if (parent.SecurityStatus != SubmissionSecurityStatuses.PendingScan
            || parent.BusinessStatus is not null)
        {
            return;
        }

        var cv = await db.Set<CvFile>()
            .SingleOrDefaultAsync(row => row.ApplicationId == applicationId, cancellationToken);
        if (cv is null || cv.ScanStatus == FileScanStatuses.Pending)
        {
            return;
        }

        if (cv.ScanStatus == FileScanStatuses.Malicious)
        {
            parent.SecurityStatus = SubmissionSecurityStatuses.SecurityRejected;
            parent.BusinessStatus = null;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (cv.ScanStatus == FileScanStatuses.Failed)
        {
            parent.SecurityStatus = SubmissionSecurityStatuses.ScanFailed;
            parent.BusinessStatus = null;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        if (cv.ScanStatus != FileScanStatuses.Clean)
        {
            return;
        }

        if (parent.SecurityStatus != SubmissionSecurityStatuses.PendingScan
            || parent.BusinessStatus is not null)
        {
            return;
        }

        var previousBusiness = parent.BusinessStatus;
        parent.SecurityStatus = SubmissionSecurityStatuses.Clean;
        parent.BusinessStatus = CareerApplicationBusinessStatuses.Submitted;

        db.Set<CareerApplicationStatusHistory>().Add(new CareerApplicationStatusHistory
        {
            Id = Guid.NewGuid(),
            CareerApplicationId = parent.Id,
            PreviousBusinessStatus = previousBusiness,
            NewBusinessStatus = CareerApplicationBusinessStatuses.Submitted,
            ChangedAt = timeProvider.GetUtcNow(),
            ReviewerSubject = SystemActors.ReviewerSubject,
            ReviewerDisplaySnapshot = null,
            Reason = ScanCleanReason,
            CorrelationId = null,
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
