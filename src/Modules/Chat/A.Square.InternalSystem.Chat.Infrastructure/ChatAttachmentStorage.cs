using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.FileStorage.Persistence.Configuration;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;

namespace A.Square.InternalSystem.Chat.Infrastructure;

public sealed class ChatAttachmentOptions
{
    public string? RootPath { get; set; }

    public long MaxBytes { get; set; } = 25 * 1024 * 1024;

    public int StagedFileMaxAgeSeconds { get; set; } = 3600;

    public int ReconciliationIntervalSeconds { get; set; } = 300;

    public int MaxReconciliationRowsPerCycle { get; set; } = 100;

    internal bool IsUsable => !string.IsNullOrWhiteSpace(RootPath)
        && Path.IsPathFullyQualified(RootPath)
        && MaxBytes > 0
        && MaxBytes <= 100 * 1024 * 1024;
}

/// <summary>
/// Private, quarantine-first attachment provider. Production can replace the same
/// application ports with blob storage without changing the chat API contract.
/// </summary>
internal sealed class FileSystemChatAttachmentStorage(
    IInternalSystemDbSession db,
    IStoredFileObjectLifecycle storedFiles,
    IOptions<ChatAttachmentOptions> options,
    TimeProvider timeProvider,
    ILogger<FileSystemChatAttachmentStorage> logger)
    : IChatAttachmentService, IChatAttachmentReferenceResolver, IChatAttachmentScanResultSink
{
    private ChatAttachmentOptions Settings => options.Value;

    public async Task<ChatOperationResult<ChatAttachmentReference>> UploadAsync(
        ChatActor actor,
        Guid conversationId,
        ChatAttachmentUpload upload,
        CancellationToken cancellationToken = default)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty || upload.Content is null)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-INVALID-ATTACHMENT");
        }

        if (!Settings.IsUsable)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
        }

        var membership = await db.Set<ChatConversationMemberEntity>()
            .AsNoTracking()
            .AnyAsync(member => member.ConversationId == conversationId
                && member.EmployeeId == actor.EmployeeId
                && member.LeftAt == null
                && member.Conversation.ArchivedAt == null, cancellationToken);
        if (!membership)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.NotFound, "ASQ-CHAT-NOT-FOUND");
        }

        var originalName = SafeFileName(upload.FileName);
        var contentType = SafeContentType(upload.ContentType);
        if (originalName is null || contentType is null)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-INVALID-ATTACHMENT");
        }

        if (upload.Length is <= 0 or > 100 * 1024 * 1024 || upload.Length > Settings.MaxBytes)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-ATTACHMENT-TOO-LARGE");
        }

        var root = Path.GetFullPath(Settings.RootPath!);
        Directory.CreateDirectory(root);
        var storedFileObjectId = Guid.NewGuid();
        var finalPath = StoragePath(root, storedFileObjectId);
        var tempPath = finalPath + ".upload-" + Guid.NewGuid().ToString("N");
        long size = 0;
        var committed = false;
        try
        {
            await using (var output = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                options: FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var buffer = new byte[64 * 1024];
                int read;
                while ((read = await upload.Content.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    size += read;
                    if (size > Settings.MaxBytes)
                    {
                        return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-ATTACHMENT-TOO-LARGE");
                    }

                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }

                await output.FlushAsync(cancellationToken);
            }

            if (size == 0)
            {
                return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-INVALID-ATTACHMENT");
            }

            File.Move(tempPath, finalPath);
            var now = timeProvider.GetUtcNow();
            await using var hashStream = new FileStream(finalPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            var sha256Hash = Convert.ToHexString(await SHA256.HashDataAsync(hashStream, cancellationToken)).ToLowerInvariant();
            var entity = new ChatAttachmentEntity
            {
                Id = Guid.NewGuid(),
                ConversationId = conversationId,
                MessageId = null,
                UploadedByEmployeeId = actor.EmployeeId,
                StoredFileObjectId = storedFileObjectId,
                OriginalNameSnapshot = originalName,
                ValidatedContentType = contentType,
                SizeBytes = size,
                ScanState = "PendingScan",
                CreatedAt = now,
            };
            storedFiles.Stage(new NewStoredFileObject(
                storedFileObjectId,
                "chat-local",
                Path.GetFileName(finalPath),
                contentType,
                size,
                sha256Hash,
                now));
            db.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            committed = true;
            return ChatOperationResult<ChatAttachmentReference>.Success(ToReference(entity));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DbUpdateException)
        {
            logger.LogWarning("Chat attachment upload failed with {ExceptionType}.", exception.GetType().Name);
            return Failure<ChatAttachmentReference>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
        }
        finally
        {
            TryDelete(tempPath);
            if (!committed) TryDelete(finalPath);
        }
    }

    public async Task<ChatOperationResult<ChatAttachmentDownload>> DownloadAsync(
        ChatActor actor,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        if (!ValidActor(actor) || conversationId == Guid.Empty || attachmentId == Guid.Empty)
        {
            return Failure<ChatAttachmentDownload>(ChatOperationStatus.Validation, "ASQ-CHAT-INVALID-ATTACHMENT");
        }

        if (!Settings.IsUsable)
        {
            return Failure<ChatAttachmentDownload>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
        }

        var member = await db.Set<ChatConversationMemberEntity>().AsNoTracking()
            .AnyAsync(candidate => candidate.ConversationId == conversationId
                && candidate.EmployeeId == actor.EmployeeId
                && candidate.LeftAt == null
                && candidate.Conversation.ArchivedAt == null, cancellationToken);
        if (!member)
        {
            return Failure<ChatAttachmentDownload>(ChatOperationStatus.NotFound, "ASQ-CHAT-NOT-FOUND");
        }

        var entity = await db.Set<ChatAttachmentEntity>().AsNoTracking()
            .Include(attachment => attachment.StoredFileObject)
            .SingleOrDefaultAsync(attachment => attachment.Id == attachmentId
                && attachment.ConversationId == conversationId
                && attachment.MessageId != null
                && attachment.DeletedAt == null
                && attachment.ScanState == ChatAttachmentRules.CleanScanState
                && attachment.StoredFileObject.ScanStatus == "Clean", cancellationToken);
        if (entity is null)
        {
            return Failure<ChatAttachmentDownload>(ChatOperationStatus.NotFound, "ASQ-CHAT-ATTACHMENT-NOT-READY");
        }

        var path = StoragePath(Path.GetFullPath(Settings.RootPath!), entity.StoredFileObjectId);
        try
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
            return ChatOperationResult<ChatAttachmentDownload>.Success(
                new ChatAttachmentDownload(stream, entity.ValidatedContentType, entity.OriginalNameSnapshot, entity.SizeBytes));
        }
        catch (FileNotFoundException)
        {
            return Failure<ChatAttachmentDownload>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENT-MISSING");
        }
        catch (UnauthorizedAccessException)
        {
            return Failure<ChatAttachmentDownload>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
        }
    }

    public async Task<ChatOperationResult<bool>> ApplyAsync(
        Guid attachmentId,
        ChatAttachmentScanDisposition disposition,
        CancellationToken cancellationToken = default)
    {
        if (attachmentId == Guid.Empty || !Enum.IsDefined(disposition))
        {
            return Failure<bool>(ChatOperationStatus.Validation, "ASQ-CHAT-INVALID-ATTACHMENT");
        }

        if (!Settings.IsUsable)
        {
            return Failure<bool>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
        }

        var entity = await db.Set<ChatAttachmentEntity>()
            .Include(attachment => attachment.StoredFileObject)
            .SingleOrDefaultAsync(attachment => attachment.Id == attachmentId, cancellationToken);
        if (entity is null)
        {
            return Failure<bool>(ChatOperationStatus.NotFound, "ASQ-CHAT-ATTACHMENT-NOT-FOUND");
        }

        var targetState = disposition switch
        {
            ChatAttachmentScanDisposition.Clean => "Clean",
            ChatAttachmentScanDisposition.SecurityRejected => "SecurityRejected",
            ChatAttachmentScanDisposition.ScanFailed => "ScanFailed",
            _ => throw new ArgumentOutOfRangeException(nameof(disposition), disposition, null),
        };
        if (string.Equals(entity.ScanState, targetState, StringComparison.Ordinal))
        {
            return ChatOperationResult<bool>.Success(true);
        }

        if (!string.Equals(entity.ScanState, "PendingScan", StringComparison.Ordinal))
        {
            return Failure<bool>(ChatOperationStatus.Conflict, "ASQ-CHAT-ATTACHMENT-SCAN-ORDER");
        }

        entity.ScanState = targetState;
        var storageScanStatus = disposition switch
        {
            ChatAttachmentScanDisposition.Clean => "Clean",
            ChatAttachmentScanDisposition.SecurityRejected => "Infected",
            ChatAttachmentScanDisposition.ScanFailed => "Failed",
            _ => throw new ArgumentOutOfRangeException(nameof(disposition), disposition, null),
        };
        var scannedAt = timeProvider.GetUtcNow();
        await storedFiles.SetScanResultAsync(entity.StoredFileObjectId, storageScanStatus, scannedAt, cancellationToken);
        if (disposition is ChatAttachmentScanDisposition.SecurityRejected or ChatAttachmentScanDisposition.ScanFailed)
        {
            entity.DeletedAt = timeProvider.GetUtcNow();
        }

        await db.SaveChangesAsync(cancellationToken);
        if (entity.DeletedAt is not null)
        {
            TryDelete(StoragePath(Path.GetFullPath(Settings.RootPath!), entity.StoredFileObjectId));
        }

        return ChatOperationResult<bool>.Success(true);
    }

    public async ValueTask<IReadOnlyList<ChatAttachmentReference>?> ResolveUsableAsync(
        ChatActor actor,
        Guid conversationId,
        IReadOnlyList<Guid> attachmentIds,
        CancellationToken cancellationToken = default)
    {
        if (!Settings.IsUsable || !ValidActor(actor) || conversationId == Guid.Empty || attachmentIds.Count == 0)
        {
            return null;
        }

        var requested = attachmentIds.Distinct().ToArray();
        if (requested.Length != attachmentIds.Count || requested.Any(id => id == Guid.Empty))
        {
            return null;
        }

        var entities = await db.Set<ChatAttachmentEntity>().AsNoTracking()
            .Where(attachment => requested.Contains(attachment.Id)
                && attachment.ConversationId == conversationId
                && attachment.MessageId == null
                && attachment.UploadedByEmployeeId == actor.EmployeeId
                && attachment.DeletedAt == null
                && attachment.ScanState == ChatAttachmentRules.CleanScanState
                && attachment.StoredFileObject.ScanStatus == "Clean")
            .ToListAsync(cancellationToken);
        return entities.Count == requested.Length
            ? entities.Select(ToReference).ToArray()
            : null;
    }

    private static ChatAttachmentReference ToReference(ChatAttachmentEntity entity) =>
        new(entity.Id, entity.StoredFileObjectId, entity.OriginalNameSnapshot, entity.ValidatedContentType, entity.SizeBytes, entity.ScanState);

    private static string? SafeFileName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 255 || value.Any(char.IsControl)) return null;
        var name = Path.GetFileName(value.Trim());
        return string.IsNullOrWhiteSpace(name) || name is "." or ".." ? null : name;
    }

    private static string? SafeContentType(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= 128 && !value.Any(char.IsControl)
            ? value.Trim().ToLowerInvariant()
            : null;

    private static string StoragePath(string root, Guid storedFileObjectId) =>
        Path.Combine(root, storedFileObjectId.ToString("N") + ".bin");

    internal static string GetStoragePath(string root, Guid storedFileObjectId) =>
        StoragePath(root, storedFileObjectId);

    private static bool ValidActor(ChatActor actor) =>
        actor.EmployeeId != Guid.Empty;

    private static ChatOperationResult<T> Failure<T>(ChatOperationStatus status, string code) =>
        ChatOperationResult<T>.Failure(status, code);

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path)) File.Delete(path);
        }
        catch (IOException)
        {
            // A later orphan cleanup pass can remove failed-upload files.
        }
        catch (UnauthorizedAccessException)
        {
            // A later orphan cleanup pass can remove failed-upload files.
        }
    }
}
