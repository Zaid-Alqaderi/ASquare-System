using System.Security.Claims;
using A.Square.InternalSystem.Chat.Domain;

namespace A.Square.InternalSystem.Chat.Application;

public sealed record ChatActor(Guid EmployeeId, string DisplayName);

public interface IChatActorResolver
{
    ValueTask<ChatActor?> ResolveAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default);
}

public static class ChatUserIdentity
{
    public static string FromActor(ChatActor actor) => FromEmployeeId(actor.EmployeeId);

    public static string FromEmployeeId(Guid employeeId) => employeeId.ToString("D").ToLowerInvariant();
}

public sealed record ChatParticipantSnapshot(ChatParticipant Participant, string DisplayName);

public interface IChatParticipantDirectory
{
    ValueTask<ChatParticipantSnapshot?> FindActiveAsync(
        ChatParticipant participant,
        CancellationToken cancellationToken = default);
}

public sealed record StaffDirectorySearchQuery(string? Search, int Page, int PageSize);

public sealed record StaffDirectoryUserDto(
    Guid EmployeeId,
    string DisplayName);

public sealed record StaffDirectoryPageDto(
    IReadOnlyList<StaffDirectoryUserDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public interface IStaffDirectoryQuery
{
    Task<ChatOperationResult<StaffDirectoryPageDto>> SearchAsync(
        StaffDirectorySearchQuery query,
        CancellationToken cancellationToken = default);
}

public sealed class UnavailableStaffDirectoryQuery : IStaffDirectoryQuery
{
    public Task<ChatOperationResult<StaffDirectoryPageDto>> SearchAsync(
        StaffDirectorySearchQuery query,
        CancellationToken cancellationToken = default)
    {
        _ = (query, cancellationToken);
        return Task.FromResult(ChatOperationResult<StaffDirectoryPageDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-STAFF-DIRECTORY-UNAVAILABLE"));
    }
}

public sealed record ChatAttachmentReference(
    Guid AttachmentId,
    Guid StoredFileObjectId,
    string OriginalName,
    string ValidatedContentType,
    long SizeBytes,
    string ScanState);

public sealed record ChatAttachmentUpload(
    Stream Content,
    string? FileName,
    string? ContentType,
    long? Length);

public sealed record ChatAttachmentDownload(
    Stream Content,
    string ContentType,
    string DownloadName,
    long Length);

public interface IChatAttachmentService
{
    Task<ChatOperationResult<ChatAttachmentReference>> UploadAsync(
        ChatActor actor,
        Guid conversationId,
        ChatAttachmentUpload upload,
        CancellationToken cancellationToken = default);

    Task<ChatOperationResult<ChatAttachmentDownload>> DownloadAsync(
        ChatActor actor,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default);
}

public enum ChatAttachmentScanDisposition
{
    Clean = 0,
    SecurityRejected = 1,
    ScanFailed = 2,
}

/// <summary>
/// Internal sink for an approved malware scanner. This port is deliberately not exposed by
/// the public Chat controller; PendingScan remains the only state until this boundary is called.
/// </summary>
public interface IChatAttachmentScanResultSink
{
    Task<ChatOperationResult<bool>> ApplyAsync(
        Guid attachmentId,
        ChatAttachmentScanDisposition disposition,
        CancellationToken cancellationToken = default);
}

public sealed class UnavailableChatAttachmentService : IChatAttachmentService
{
    public Task<ChatOperationResult<ChatAttachmentReference>> UploadAsync(
        ChatActor actor,
        Guid conversationId,
        ChatAttachmentUpload upload,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ChatOperationResult<ChatAttachmentReference>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE"));

    public Task<ChatOperationResult<ChatAttachmentDownload>> DownloadAsync(
        ChatActor actor,
        Guid conversationId,
        Guid attachmentId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ChatOperationResult<ChatAttachmentDownload>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE"));
}

public sealed class UnavailableChatAttachmentScanResultSink : IChatAttachmentScanResultSink
{
    public Task<ChatOperationResult<bool>> ApplyAsync(
        Guid attachmentId,
        ChatAttachmentScanDisposition disposition,
        CancellationToken cancellationToken = default)
    {
        _ = (attachmentId, disposition, cancellationToken);
        return Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-ATTACHMENTS-UNAVAILABLE"));
    }
}

public interface IChatRealtimeMembership
{
    Task<bool> IsActiveMemberAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken = default);
}

public interface IChatRealtimeAudience
{
    Task<IReadOnlyList<string>> ListActiveUserIdsAsync(
        Guid conversationId,
        long? messageSequence = null,
        Guid? alsoIncludeEmployeeId = null,
        CancellationToken cancellationToken = default);
}

public sealed class UnavailableChatRealtimeAudience : IChatRealtimeAudience
{
    public Task<IReadOnlyList<string>> ListActiveUserIdsAsync(
        Guid conversationId,
        long? messageSequence = null,
        Guid? alsoIncludeEmployeeId = null,
        CancellationToken cancellationToken = default)
    {
        _ = (conversationId, messageSequence, alsoIncludeEmployeeId, cancellationToken);
        return Task.FromResult<IReadOnlyList<string>>([]);
    }
}

public sealed class UnavailableChatRealtimeMembership : IChatRealtimeMembership
{
    public Task<bool> IsActiveMemberAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken = default) => Task.FromResult(false);
}

public interface IChatAttachmentReferenceResolver
{
    ValueTask<IReadOnlyList<ChatAttachmentReference>?> ResolveUsableAsync(
        ChatActor actor,
        Guid conversationId,
        IReadOnlyList<Guid> attachmentIds,
        CancellationToken cancellationToken = default);
}

public sealed class UnavailableChatParticipantDirectory : IChatParticipantDirectory
{
    public ValueTask<ChatParticipantSnapshot?> FindActiveAsync(
        ChatParticipant participant,
        CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<ChatParticipantSnapshot?>(null);
}

public sealed class UnavailableChatAttachmentReferenceResolver : IChatAttachmentReferenceResolver
{
    public ValueTask<IReadOnlyList<ChatAttachmentReference>?> ResolveUsableAsync(
        ChatActor actor,
        Guid conversationId,
        IReadOnlyList<Guid> attachmentIds,
        CancellationToken cancellationToken = default) =>
        ValueTask.FromResult<IReadOnlyList<ChatAttachmentReference>?>(null);
}

public enum ChatOperationStatus
{
    Success = 0,
    NotFound = 1,
    Validation = 2,
    Conflict = 3,
    DependencyUnavailable = 4,
}

public sealed record ChatOperationResult<T>(
    T? Value,
    ChatOperationStatus Status,
    string? ErrorCode = null)
{
    public bool Succeeded => Status == ChatOperationStatus.Success;

    public static ChatOperationResult<T> Success(T value) =>
        new(value, ChatOperationStatus.Success);

    public static ChatOperationResult<T> Failure(
        ChatOperationStatus status,
        string errorCode) =>
        new(default, status, errorCode);
}

public sealed record CreateDirectConversationCommand(ChatParticipant OtherParticipant);

public sealed record CreateGroupConversationCommand(
    string Title,
    IReadOnlyList<ChatParticipant> InitialMembers);

public sealed record SendChatMessageCommand(
    Guid ClientMessageId,
    string? Body,
    IReadOnlyList<Guid> AttachmentIds);

public sealed record EditChatMessageCommand(string Body, Guid ExpectedVersion);

public sealed record MarkChatReadCommand(long Sequence);

public sealed record AddChatMemberCommand(ChatParticipant Member);

public sealed record ChangeChatMemberRoleCommand(ChatMembershipRole Role);

public sealed record TransferChatOwnershipCommand(ChatParticipant NewOwner);

/// <summary>
/// <c>LastReadSequence</c> is that member's own read cursor, so a client can show "seen by" without replaying
/// every <c>read.updated</c> event; live changes arrive as <c>read.updated</c>.
/// </summary>
public sealed record ChatConversationParticipantDto(
    Guid EmployeeId,
    string DisplayName,
    ChatMembershipRole MembershipRole,
    long LastReadSequence = 0);

/// <summary>
/// What a recipient needs to render an attachment (name, type, size) without downloading it first. Every attachment
/// on a message is Clean: only Clean uploads can be attached.
/// </summary>
public sealed record ChatAttachmentSummaryDto(
    Guid AttachmentId,
    string OriginalName,
    string ContentType,
    long SizeBytes);

public sealed record ChatConversationLastMessageDto(
    Guid Id,
    long Sequence,
    ChatParticipant Sender,
    string SenderDisplayName,
    string? Body,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    DateTimeOffset? DeletedAt,
    IReadOnlyList<Guid> AttachmentIds);

public sealed record ChatConversationDto(
    Guid Id,
    ChatConversationType Type,
    string? Title,
    ChatMembershipRole MembershipRole,
    long LastReadSequence,
    long LatestSequence,
    long UnreadCount,
    ChatConversationLastMessageDto? LastMessage,
    IReadOnlyList<ChatConversationParticipantDto> Participants,
    bool IsArchived);

public sealed record ChatMessageDto(
    Guid Id,
    Guid ConversationId,
    long Sequence,
    ChatParticipant Sender,
    string SenderDisplayName,
    string? Body,
    DateTimeOffset CreatedAt,
    DateTimeOffset? EditedAt,
    DateTimeOffset? DeletedAt,
    Guid RowVersion,
    IReadOnlyList<Guid> AttachmentIds,
    IReadOnlyList<ChatAttachmentSummaryDto>? Attachments = null);

/// <summary>
/// Ephemeral hub push (<c>chatTyping</c>): never persisted, never replayed, sent only to the other active members.
/// </summary>
public sealed record ChatTypingEvent(
    Guid ConversationId,
    Guid EmployeeId,
    string DisplayName,
    bool IsTyping,
    DateTimeOffset OccurredAt);

public sealed record ChatRealtimeEvent(
    Guid ConversationId,
    string EventType,
    long Sequence,
    ChatMessageDto? Message,
    Guid ActorEmployeeId,
    DateTimeOffset OccurredAt,
    Guid? AlsoIncludeEmployeeId = null);

public sealed record ChatEventDto(
    long Position,
    Guid EventId,
    Guid ConversationId,
    string EventType,
    long Sequence,
    ChatMessageDto? Message,
    Guid ActorEmployeeId,
    DateTimeOffset OccurredAt);

public sealed record ChatEventPageDto(
    IReadOnlyList<ChatEventDto> Events,
    long NextPosition);

public interface IChatEventPublisher
{
    ValueTask PublishAsync(ChatRealtimeEvent realtimeEvent, CancellationToken cancellationToken = default);
}

public sealed class NoopChatEventPublisher : IChatEventPublisher
{
    public ValueTask PublishAsync(ChatRealtimeEvent realtimeEvent, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
}

public interface IChatRepository
{
    Task<ChatOperationResult<ChatConversationDto>> FindDirectAsync(
        ChatParticipant first,
        ChatParticipant second,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<IReadOnlyList<ChatConversationDto>>> ListForMemberAsync(
        ChatActor actor,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> ArchiveAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> UnarchiveAsync(
        ChatActor actor,
        Guid conversationId,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<ChatConversationDto>> CreateDirectAsync(
        ChatActor actor,
        ChatParticipant other,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<ChatConversationDto>> CreateGroupAsync(
        ChatActor actor,
        CreateGroupConversationCommand command,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<ChatMessageDto>> SendAsync(
        ChatActor actor,
        Guid conversationId,
        SendChatMessageCommand command,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(
        ChatActor actor,
        Guid conversationId,
        long? beforeSequence,
        int limit,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(
        ChatActor actor,
        Guid conversationId,
        long? beforeSequence,
        long? afterSequence,
        int limit,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<ChatEventPageDto>> ListEventsAsync(
        ChatActor actor,
        Guid conversationId,
        long afterPosition,
        int limit,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> AddMemberAsync(ChatActor actor, Guid conversationId, AddChatMemberCommand command, CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> ChangeMemberRoleAsync(ChatActor actor, Guid conversationId, ChatParticipant member, ChangeChatMemberRoleCommand command, CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> RemoveMemberAsync(ChatActor actor, Guid conversationId, ChatParticipant member, CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> LeaveAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> TransferOwnershipAsync(ChatActor actor, Guid conversationId, TransferChatOwnershipCommand command, CancellationToken cancellationToken);

    Task<ChatOperationResult<ChatMessageDto>> EditAsync(ChatActor actor, Guid conversationId, Guid messageId, EditChatMessageCommand command, CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> DeleteAsync(ChatActor actor, Guid conversationId, Guid messageId, Guid expectedVersion, CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> MarkReadAsync(ChatActor actor, Guid conversationId, MarkChatReadCommand command, CancellationToken cancellationToken);
}

/// <summary>
/// Safe default until the Internal PostgreSQL migration stream is configured.
/// It prevents an accidentally enabled chat route from ever pretending that a
/// command succeeded.
/// </summary>
public sealed class UnavailableChatRepository : IChatRepository
{
    public Task<ChatOperationResult<ChatConversationDto>> FindDirectAsync(ChatParticipant first, ChatParticipant second, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatConversationDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<IReadOnlyList<ChatConversationDto>>> ListForMemberAsync(ChatActor actor, bool includeArchived, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<IReadOnlyList<ChatConversationDto>>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> ArchiveAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> UnarchiveAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<ChatConversationDto>> CreateDirectAsync(ChatActor actor, ChatParticipant other, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatConversationDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<ChatConversationDto>> CreateGroupAsync(ChatActor actor, CreateGroupConversationCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatConversationDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<ChatMessageDto>> SendAsync(ChatActor actor, Guid conversationId, SendChatMessageCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatMessageDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(ChatActor actor, Guid conversationId, long? beforeSequence, int limit, CancellationToken cancellationToken) =>
        ListMessagesAsync(actor, conversationId, beforeSequence, null, limit, cancellationToken);

    public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListMessagesAsync(ChatActor actor, Guid conversationId, long? beforeSequence, long? afterSequence, int limit, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<ChatEventPageDto>> ListEventsAsync(ChatActor actor, Guid conversationId, long afterPosition, int limit, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatEventPageDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> AddMemberAsync(ChatActor actor, Guid conversationId, AddChatMemberCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> ChangeMemberRoleAsync(ChatActor actor, Guid conversationId, ChatParticipant member, ChangeChatMemberRoleCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> RemoveMemberAsync(ChatActor actor, Guid conversationId, ChatParticipant member, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> LeaveAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> TransferOwnershipAsync(ChatActor actor, Guid conversationId, TransferChatOwnershipCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<ChatMessageDto>> EditAsync(ChatActor actor, Guid conversationId, Guid messageId, EditChatMessageCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatMessageDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> DeleteAsync(ChatActor actor, Guid conversationId, Guid messageId, Guid expectedVersion, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> MarkReadAsync(ChatActor actor, Guid conversationId, MarkChatReadCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));
}
