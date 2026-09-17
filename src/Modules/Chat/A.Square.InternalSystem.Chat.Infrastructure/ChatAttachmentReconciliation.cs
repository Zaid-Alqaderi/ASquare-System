using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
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

        var root = Path.GetFullPath(settings.RootPath!);
        var cutoff = timeProvider.GetUtcNow().Subtract(TimeSpan.FromSeconds(settings.StagedFileMaxAgeSeconds));
        var candidates = await db.Set<ChatAttachmentEntity>()
            .Where(attachment => attachment.DeletedAt != null
                || (attachment.MessageId == null && attachment.CreatedAt <= cutoff))
            .OrderBy(attachment => attachment.CreatedAt)
            .Take(settings.MaxReconciliationRowsPerCycle)
            .ToListAsync(cancellationToken);

        var deleted = 0;
        var now = timeProvider.GetUtcNow();
        foreach (var attachment in candidates)
        {
            var path = ChatAttachmentStoragePath(root, attachment.StoredFileObjectId);
            if (!TryDelete(path))
            {
                logger.LogWarning("Unable to remove an abandoned chat attachment during reconciliation.");
                continue;
            }

            attachment.DeletedAt = now;
            deleted++;
        }

        if (deleted > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        // Failed uploads leave temporary files only when the process is interrupted between the
        // final write and cleanup. Sweep a bounded, age-qualified set without inspecting contents.
        var temporaryFiles = Directory.Exists(root)
            ? Directory.EnumerateFiles(root, "*.upload-*", SearchOption.TopDirectoryOnly)
                .Take(settings.MaxReconciliationRowsPerCycle)
                .ToArray()
            : [];
        foreach (var temporaryFile in temporaryFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (File.GetLastWriteTimeUtc(temporaryFile) <= cutoff.UtcDateTime)
                {
                    File.Delete(temporaryFile);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        return deleted;
    }

    private static string ChatAttachmentStoragePath(string root, Guid id) =>
        FileSystemChatAttachmentStorage.GetStoragePath(root, id);

    private static bool TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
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
