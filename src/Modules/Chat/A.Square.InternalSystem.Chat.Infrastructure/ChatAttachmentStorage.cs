using A.Square.InternalSystem.Chat.Application;
using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Chat.Persistence.Configuration;
using A.Square.InternalSystem.FileStorage;
using A.Square.InternalSystem.FileStorage.Persistence.Configuration;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;

namespace A.Square.InternalSystem.Chat.Infrastructure;

public sealed class ChatAttachmentOptions
{
    public long MaxBytes { get; set; } = 25 * 1024 * 1024;

    public int StagedFileMaxAgeSeconds { get; set; } = 3600;

    public int ReconciliationIntervalSeconds { get; set; } = 300;

    public int MaxReconciliationRowsPerCycle { get; set; } = 100;

    public ChatAttachmentScannerOptions Scanner { get; set; } = new();

    internal bool IsUsable => MaxBytes > 0
        && MaxBytes <= 100 * 1024 * 1024;
}

/// <summary>
/// Private, quarantine-first attachment provider. Production can replace the same
/// application ports with blob storage without changing the chat API contract.
/// </summary>
internal sealed class FileSystemChatAttachmentStorage(
    IInternalSystemDbSession db,
    IStoredFileObjectLifecycle storedFiles,
    IFileStorage fileStorage,
    IOptions<ChatAttachmentOptions> options,
    IChatAttachmentScanner scanner,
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
                && member.LeftAt == null, cancellationToken);
        if (!membership)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.NotFound, "ASQ-CHAT-NOT-FOUND");
        }

        var originalName = SafeFileName(upload.FileName);
        var contentType = ChatAttachmentContentPolicy.NormalizeAllowedContentType(upload.ContentType);
        if (originalName is null || contentType is null)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-INVALID-ATTACHMENT");
        }

        if (upload.Length is <= 0 or > 100 * 1024 * 1024 || upload.Length > Settings.MaxBytes)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-ATTACHMENT-TOO-LARGE");
        }

        StoredFile? storedFile = null;
        var committed = false;
        try
        {
            var prefix = await ReadPrefixAsync(upload.Content, 4096, cancellationToken);
            if (!ChatAttachmentContentPolicy.MatchesContent(contentType, prefix))
            {
                return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-ATTACHMENT-CONTENT-MISMATCH");
            }

            await using var validatedContent = new ValidatedUploadStream(
                prefix,
                upload.Content,
                Settings.MaxBytes);
            storedFile = await fileStorage.SaveAsync(
                validatedContent,
                originalName,
                "chat",
                cancellationToken);
            var now = timeProvider.GetUtcNow();
            var entity = new ChatAttachmentEntity
            {
                Id = Guid.NewGuid(),
                ConversationId = conversationId,
                MessageId = null,
                UploadedByEmployeeId = actor.EmployeeId,
                StoredFileObjectId = storedFile.Id,
                OriginalNameSnapshot = originalName,
                ValidatedContentType = contentType,
                SizeBytes = storedFile.Size,
                ScanState = "PendingScan",
                CreatedAt = now,
                RowVersion = 0,
            };
            storedFiles.Stage(new NewStoredFileObject(
                storedFile.Id,
                "local",
                storedFile.RelativePath,
                contentType,
                storedFile.Size,
                validatedContent.Sha256Hash,
                now));
            db.Add(entity);
            await db.SaveChangesAsync(cancellationToken);
            committed = true;
            return await ScanInlineAsync(entity, storedFile.RelativePath, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (ChatAttachmentTooLargeException)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-ATTACHMENT-TOO-LARGE");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or DbUpdateException)
        {
            logger.LogWarning("Chat attachment upload failed with {ExceptionType}.", exception.GetType().Name);
            return Failure<ChatAttachmentReference>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE");
        }
        finally
        {
            if (!committed && storedFile is not null)
            {
                await TryDeleteAsync(storedFile.RelativePath, CancellationToken.None);
            }
        }
    }

    /// <summary>
    /// Scans the just-stored upload before the request returns. Only a definitive Clean verdict leaves
    /// the attachment usable; a rejection or any scanner failure marks it unusable, removes the bytes
    /// and fails the upload, so nothing is ever left Clean by accident.
    /// </summary>
    private async Task<ChatOperationResult<ChatAttachmentReference>> ScanInlineAsync(
        ChatAttachmentEntity entity,
        string storageKey,
        CancellationToken cancellationToken)
    {
        var disposition = ChatAttachmentScanDisposition.ScanFailed;
        try
        {
            await using var stored = await fileStorage.OpenReadAsync(storageKey, cancellationToken);
            disposition = await scanner.ScanAsync(
                stored,
                entity.OriginalNameSnapshot,
                entity.ValidatedContentType,
                cancellationToken);
            if (!Enum.IsDefined(disposition))
            {
                disposition = ChatAttachmentScanDisposition.ScanFailed;
            }
        }
        catch (OperationCanceledException)
        {
            // The caller went away mid-scan: never leave the row pending with bytes on disk.
            await ApplyAsync(entity.Id, ChatAttachmentScanDisposition.ScanFailed, CancellationToken.None);
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning("Chat attachment scan could not run: {ExceptionType}.", exception.GetType().Name);
            disposition = ChatAttachmentScanDisposition.ScanFailed;
        }

        var applied = await ApplyAsync(entity.Id, disposition, cancellationToken);
        if (!applied.Succeeded)
        {
            return Failure<ChatAttachmentReference>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENT-SCAN-UNAVAILABLE");
        }

        return disposition switch
        {
            ChatAttachmentScanDisposition.Clean => ChatOperationResult<ChatAttachmentReference>.Success(ToReference(entity)),
            ChatAttachmentScanDisposition.SecurityRejected => Failure<ChatAttachmentReference>(ChatOperationStatus.Validation, "ASQ-CHAT-ATTACHMENT-REJECTED"),
            _ => Failure<ChatAttachmentReference>(ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-ATTACHMENT-SCAN-UNAVAILABLE"),
        };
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
            .SingleOrDefaultAsync(candidate => candidate.ConversationId == conversationId
                && candidate.EmployeeId == actor.EmployeeId
                && candidate.LeftAt == null, cancellationToken);
        if (member is null)
        {
            return Failure<ChatAttachmentDownload>(ChatOperationStatus.NotFound, "ASQ-CHAT-NOT-FOUND");
        }

        var entity = await db.Set<ChatAttachmentEntity>().AsNoTracking()
            .Include(attachment => attachment.StoredFileObject)
            .SingleOrDefaultAsync(attachment => attachment.Id == attachmentId
                && attachment.ConversationId == conversationId
                && attachment.MessageId != null
                && attachment.Message!.Sequence >= member.VisibleFromSequence
                && attachment.Message.DeletedAt == null
                && attachment.DeletedAt == null
                && attachment.ScanState == ChatAttachmentRules.CleanScanState
                && attachment.StoredFileObject.ScanStatus == "Clean", cancellationToken);
        if (entity is null)
        {
            return Failure<ChatAttachmentDownload>(ChatOperationStatus.NotFound, "ASQ-CHAT-ATTACHMENT-NOT-READY");
        }

        try
        {
            var stream = await fileStorage.OpenReadAsync(entity.StoredFileObject.BlobKey, cancellationToken);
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
        var storageScanStatus = disposition switch
        {
            ChatAttachmentScanDisposition.Clean => "Clean",
            ChatAttachmentScanDisposition.SecurityRejected => "Infected",
            ChatAttachmentScanDisposition.ScanFailed => "Failed",
            _ => throw new ArgumentOutOfRangeException(nameof(disposition), disposition, null),
        };
        if (string.Equals(entity.ScanState, targetState, StringComparison.Ordinal)
            && string.Equals(entity.StoredFileObject.ScanStatus, storageScanStatus, StringComparison.Ordinal))
        {
            return ChatOperationResult<bool>.Success(true);
        }

        if (!string.Equals(entity.ScanState, "PendingScan", StringComparison.Ordinal)
            && !string.Equals(entity.ScanState, targetState, StringComparison.Ordinal))
        {
            return Failure<bool>(ChatOperationStatus.Conflict, "ASQ-CHAT-ATTACHMENT-SCAN-ORDER");
        }

        entity.ScanState = targetState;
        entity.RowVersion++;
        var scannedAt = timeProvider.GetUtcNow();
        await storedFiles.SetScanResultAsync(entity.StoredFileObjectId, storageScanStatus, scannedAt, cancellationToken);
        if (disposition is ChatAttachmentScanDisposition.SecurityRejected or ChatAttachmentScanDisposition.ScanFailed)
        {
            entity.DeletedAt = timeProvider.GetUtcNow();
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Failure<bool>(ChatOperationStatus.Conflict, "ASQ-CHAT-ATTACHMENT-RACE");
        }

        if (entity.DeletedAt is not null)
        {
            await TryDeleteAsync(entity.StoredFileObject.BlobKey, CancellationToken.None);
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

    private static bool ValidActor(ChatActor actor) =>
        actor.EmployeeId != Guid.Empty;

    private static ChatOperationResult<T> Failure<T>(ChatOperationStatus status, string code) =>
        ChatOperationResult<T>.Failure(status, code);

    private async Task TryDeleteAsync(string storageKey, CancellationToken cancellationToken)
    {
        try
        {
            await fileStorage.DeleteAsync(storageKey, cancellationToken);
        }
        catch (FileNotFoundException)
        {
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

    private static async Task<byte[]> ReadPrefixAsync(
        Stream source,
        int maximumBytes,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[maximumBytes];
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await source.ReadAsync(buffer.AsMemory(total), cancellationToken);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return buffer[..total];
    }
}

internal sealed class ChatAttachmentTooLargeException : IOException;

internal sealed class ValidatedUploadStream : Stream
{
    private readonly ReadOnlyMemory<byte> _prefix;
    private readonly Stream _source;
    private readonly long _maximumBytes;
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private int _prefixPosition;
    private long _totalRead;
    private bool _completed;
    private string? _sha256Hash;

    public ValidatedUploadStream(byte[] prefix, Stream source, long maximumBytes)
    {
        _prefix = prefix;
        _source = source;
        _maximumBytes = maximumBytes;
    }

    public string Sha256Hash => _completed && _sha256Hash is not null
        ? _sha256Hash
        : throw new InvalidOperationException("The upload stream has not been read to completion.");

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position
    {
        get => _totalRead;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();

    public override async ValueTask<int> ReadAsync(
        Memory<byte> buffer,
        CancellationToken cancellationToken = default)
    {
        if (_completed)
        {
            return 0;
        }

        var allowed = _maximumBytes - _totalRead;
        if (allowed < 0)
        {
            throw new ChatAttachmentTooLargeException();
        }

        var requested = (int)Math.Min(buffer.Length, allowed + 1);
        int read;
        if (_prefixPosition < _prefix.Length)
        {
            read = Math.Min(requested, _prefix.Length - _prefixPosition);
            _prefix.Span.Slice(_prefixPosition, read).CopyTo(buffer.Span);
            _prefixPosition += read;
        }
        else
        {
            read = await _source.ReadAsync(buffer[..requested], cancellationToken);
        }

        if (read == 0)
        {
            _sha256Hash = Convert.ToHexString(_hash.GetHashAndReset()).ToLowerInvariant();
            _completed = true;
            return 0;
        }

        if (_totalRead + read > _maximumBytes)
        {
            throw new ChatAttachmentTooLargeException();
        }

        _hash.AppendData(buffer.Span[..read]);
        _totalRead += read;
        return read;
    }

    public override Task<int> ReadAsync(
        byte[] buffer,
        int offset,
        int count,
        CancellationToken cancellationToken) =>
        ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hash.Dispose();
        }

        base.Dispose(disposing);
    }

    public override void Flush() => throw new NotSupportedException();
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
