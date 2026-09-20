using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.FileStorage;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Chat.Infrastructure;

/// <summary>
/// Replaceable infrastructure scanner adapter. Implementations must fail closed:
/// only a definitive clean verdict may return <see cref="ChatAttachmentScanDisposition.Clean"/>.
/// </summary>
public interface IChatAttachmentScanner
{
    Task<ChatAttachmentScanDisposition> ScanAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default);
}

internal sealed class DevelopmentFailClosedChatAttachmentScanner : IChatAttachmentScanner
{
    public Task<ChatAttachmentScanDisposition> ScanAsync(
        Stream content,
        string fileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        _ = (content, fileName, contentType, cancellationToken);
        return Task.FromResult(ChatAttachmentScanDisposition.ScanFailed);
    }
}

internal sealed class ChatAttachmentScanHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<ChatAttachmentOptions> options,
    ILogger<ChatAttachmentScanHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromSeconds(Math.Max(1, options.Value.ScannerPollIntervalSeconds)));
        await ProcessBatchAsync(stoppingToken);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await ProcessBatchAsync(stoppingToken);
        }
    }

    internal async Task ProcessBatchAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IInternalSystemDbSession>();
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
            var scanner = scope.ServiceProvider.GetRequiredService<IChatAttachmentScanner>();
            var sink = scope.ServiceProvider.GetRequiredService<IChatAttachmentScanResultSink>();
            var batchSize = Math.Max(1, options.Value.ScannerBatchSize);
            var pending = await db.Set<ChatAttachmentEntity>()
                .AsNoTracking()
                .Include(attachment => attachment.StoredFileObject)
                .Where(attachment => attachment.ScanState == "PendingScan"
                    && attachment.DeletedAt == null)
                .OrderBy(attachment => attachment.CreatedAt)
                .Take(batchSize)
                .Select(attachment => new PendingAttachment(
                    attachment.Id,
                    attachment.StoredFileObject.BlobKey,
                    attachment.OriginalNameSnapshot,
                    attachment.ValidatedContentType))
                .ToListAsync(cancellationToken);

            foreach (var attachment in pending)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var disposition = ChatAttachmentScanDisposition.ScanFailed;
                try
                {
                    await using var content = await storage.OpenReadAsync(
                        attachment.StorageKey,
                        cancellationToken);
                    disposition = await scanner.ScanAsync(
                        content,
                        attachment.FileName,
                        attachment.ContentType,
                        cancellationToken);
                    if (!Enum.IsDefined(disposition))
                    {
                        disposition = ChatAttachmentScanDisposition.ScanFailed;
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    logger.LogWarning(
                        "Chat attachment scan failed with {FailureType}.",
                        exception.GetType().Name);
                }

                var result = await sink.ApplyAsync(
                    attachment.AttachmentId,
                    disposition,
                    cancellationToken);
                if (!result.Succeeded)
                {
                    logger.LogWarning(
                        "Chat attachment scan result was not applied: {ErrorCode}.",
                        result.ErrorCode);
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            logger.LogWarning(
                "Chat attachment scan batch failed with {FailureType}; the next cycle will retry.",
                exception.GetType().Name);
        }
    }

    private sealed record PendingAttachment(
        Guid AttachmentId,
        string StorageKey,
        string FileName,
        string ContentType);
}
