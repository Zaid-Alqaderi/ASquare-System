using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.FileStorage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Chat.Infrastructure;

internal interface IChatAttachmentReconciler
{
    Task<int> ReconcileAsync(CancellationToken cancellationToken);
}

internal sealed class UnavailableChatAttachmentReconciler : IChatAttachmentReconciler
{
    public Task<int> ReconcileAsync(CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        return Task.FromResult(0);
    }
}

internal sealed class FileSystemChatAttachmentReconciler(
    IInternalSystemDbSession db,
    IFileStorage fileStorage,
    IOptions<ChatAttachmentOptions> options,
    TimeProvider timeProvider,
    ILogger<FileSystemChatAttachmentReconciler> logger) : IChatAttachmentReconciler
{
    public async Task<int> ReconcileAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!settings.IsUsable || settings.StagedFileMaxAgeSeconds <= 0 || settings.MaxReconciliationRowsPerCycle <= 0)
        {
            return 0;
        }

        var cutoff = timeProvider.GetUtcNow().Subtract(TimeSpan.FromSeconds(settings.StagedFileMaxAgeSeconds));
        var candidates = await db.Set<ChatAttachmentEntity>()
            .Include(attachment => attachment.StoredFileObject)
            .Where(attachment => attachment.StorageRemovedAt == null
                && (attachment.DeletedAt != null
                    || (attachment.MessageId == null && attachment.CreatedAt <= cutoff)))
            .OrderBy(attachment => attachment.CreatedAt)
            .Take(settings.MaxReconciliationRowsPerCycle)
            .ToListAsync(cancellationToken);

        var now = timeProvider.GetUtcNow();
        foreach (var attachment in candidates)
        {
            if (attachment.DeletedAt is null)
            {
                attachment.DeletedAt = now;
                attachment.RowVersion++;
            }
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        // Bytes are removed only after the deleted state is committed. Each row is then marked
        // once its bytes are gone, so finished rows leave the bounded cleanup window and a failed
        // delete is simply retried on the next cycle.
        var deleted = 0;
        foreach (var attachment in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await fileStorage.DeleteAsync(attachment.StoredFileObject.BlobKey, cancellationToken);
            }
            catch (FileNotFoundException)
            {
                // Already gone: nothing left to remove.
            }
            catch (IOException)
            {
                logger.LogWarning("Unable to remove an abandoned chat attachment during reconciliation.");
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                logger.LogWarning("Unable to remove an abandoned chat attachment during reconciliation.");
                continue;
            }

            attachment.StorageRemovedAt = timeProvider.GetUtcNow();
            deleted++;
        }

        if (db.ChangeTracker.HasChanges())
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return deleted;
    }
}

internal sealed class ChatAttachmentReconciliationHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<ChatAttachmentOptions> options,
    ILogger<ChatAttachmentReconciliationHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(5, options.Value.ReconciliationIntervalSeconds));
        using var timer = new PeriodicTimer(interval);
        await RunOnceAsync(stoppingToken);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunOnceAsync(stoppingToken);
        }
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var reconciler = scope.ServiceProvider.GetRequiredService<IChatAttachmentReconciler>();
            var deleted = await reconciler.ReconcileAsync(cancellationToken);
            if (deleted > 0)
            {
                logger.LogInformation("Reconciled {DeletedCount} abandoned chat attachments.", deleted);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Chat attachment reconciliation failed with {FailureType}; the next bounded cycle will retry.",
                exception.GetType().Name);
        }
    }
}
