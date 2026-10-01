using System.Security.Claims;
using System.Text.Json.Serialization;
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

/// <summary>
/// The read-only seam the Projects module's Chat tab uses to answer "is a Group conversation linked to this
/// project" (<c>chat_conversations.project_id</c>, at most one per project per D-040) without depending on the
/// internal <c>ChatConversationEntity</c> mapping, which is private to Chat.Persistence.
/// </summary>
public interface IChatProjectConversationDirectory
{
    Task<Guid?> GetGroupConversationIdAsync(Guid projectId, CancellationToken cancellationToken = default);
}

public sealed class UnavailableChatProjectConversationDirectory : IChatProjectConversationDirectory
{
    public Task<Guid?> GetGroupConversationIdAsync(Guid projectId, CancellationToken cancellationToken = default) =>
        Task.FromResult<Guid?>(null);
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

/// <summary>
/// Who may see whose presence: the employees who share at least one active conversation with the given employee.
/// Presence is never shown to anyone else.
/// </summary>
public interface IChatPresencePeers
{
    Task<IReadOnlyList<Guid>> ListPeerEmployeeIdsAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default);
}

public sealed class UnavailableChatPresencePeers : IChatPresencePeers
{
    public Task<IReadOnlyList<Guid>> ListPeerEmployeeIdsAsync(
        Guid employeeId,
        CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
}

/// <summary>Ephemeral hub push (<c>chatPresence</c>): never stored; sent to the people who share a chat with the employee.</summary>
public sealed record ChatPresenceEvent(Guid EmployeeId, bool IsOnline, DateTimeOffset OccurredAt);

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
    IReadOnlyList<ChatParticipant> InitialMembers,
    string? Description = null);

/// <summary>Group name and optional description (blank clears the description).</summary>
public sealed record UpdateChatGroupDetailsCommand(string Title, string? Description);

/// <summary>A nickname for a member; blank or null clears it.</summary>
public sealed record SetChatNicknameCommand(string? Nickname);

public sealed record MarkChatDeliveredCommand(long Sequence);

public sealed record ChatNotificationPreferenceDto(bool DesktopNotificationsEnabled, Guid? RowVersion);

/// <summary>rowVersion is null only while creating the caller's first preference row.</summary>
public sealed record UpdateChatNotificationPreferenceCommand(bool? DesktopNotificationsEnabled, Guid? RowVersion);

/// <summary>
/// <c>ReplyToMessageId</c> optionally quotes an earlier message of the SAME conversation (validated on send; the quote
/// is resolved when messages are read, never stored).
/// </summary>
public sealed record SendChatMessageCommand(
    Guid ClientMessageId,
    string? Body,
    IReadOnlyList<Guid> AttachmentIds,
    Guid? ReplyToMessageId = null,
    /// <summary>@mentions: must each be an active member of the conversation. Never includes the sender.</summary>
    IReadOnlyList<Guid>? MentionedEmployeeIds = null);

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
    long LastReadSequence = 0,
    long LastDeliveredSequence = 0,
    string? Nickname = null,
    bool IsDeactivated = false);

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

/// <summary>
/// <c>UnreadCount</c> stays the real number of unread messages. <c>IsMarkedUnread</c> is the member's own "mark as unread"
/// flag, and <c>IsUnread</c> is what a badge should show: <c>UnreadCount &gt; 0 || IsMarkedUnread</c>.
/// </summary>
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
    bool IsArchived,
    bool IsMarkedUnread = false,
    bool IsUnread = false,
    string? Description = null,
    DateTimeOffset? PictureUpdatedAt = null,
    bool IsMuted = false);

/// <summary>A group the caller and the other person of a direct chat both belong to.</summary>
public sealed record ChatMutualGroupDto(Guid Id, string? Title, DateTimeOffset? PictureUpdatedAt, int MemberCount);

/// <summary>A group picture as stored: the validated image bytes and when they last changed.</summary>
public sealed record ChatPictureDto(string ContentType, byte[] Content, DateTimeOffset UpdatedAt);

/// <summary>
/// Group/channel picture uploads: a hard, compile-time ceiling on the raw request bytes accepted before
/// decoding (enforced by the API layer, e.g. <c>RequestSizeLimit</c>, ahead of any image-specific work).
/// The accepted formats, dimensions and final stored size are enforced by <see cref="IChatAvatarImageProcessor"/>,
/// which decodes the upload from its actual content, crops it to a centered square, resizes it down to a
/// configured maximum (never upscaling) and re-encodes it as WebP.
/// </summary>
public static class ChatPicturePolicy
{
    public const int MaxBytes = 8 * 1024 * 1024;
}

/// <summary>A group/channel picture (avatar) after it has been standardized: always re-encoded, never the raw upload.</summary>
public sealed record ChatAvatarProcessedImage(string ContentType, byte[] Content);

/// <summary>Why an avatar/group-picture upload was rejected before it could be stored.</summary>
public enum ChatAvatarProcessingError
{
    /// <summary>The upload was empty or exceeded the configured upload limit.</summary>
    TooLarge = 0,

    /// <summary>The content is not one of the supported avatar formats (PNG, JPEG or WebP).</summary>
    UnsupportedFormat = 1,

    /// <summary>The content claims a supported format but could not be decoded as a valid image.</summary>
    Corrupt = 2,

    /// <summary>Avatar processing is not configured to run (see <see cref="UnavailableChatAvatarImageProcessor"/>).</summary>
    Unavailable = 3,
}

/// <summary>The outcome of processing an avatar/group-picture upload.</summary>
public sealed record ChatAvatarProcessingResult(ChatAvatarProcessedImage? Output, ChatAvatarProcessingError? Error)
{
    public bool Succeeded => Output is not null;

    public static ChatAvatarProcessingResult Success(ChatAvatarProcessedImage output) => new(output, null);

    public static ChatAvatarProcessingResult Failure(ChatAvatarProcessingError error) => new(null, error);
}

/// <summary>
/// Decodes, validates and standardizes a group/channel picture upload: crops it to a centered square when
/// it isn't already one, resizes it down to a configured maximum (never upscaling a smaller image), and
/// re-encodes it as WebP. The raw bytes are always treated as untrusted, regardless of any client-declared
/// content type, file extension or dimensions - only the actually decoded pixel data is ever stored.
/// </summary>
public interface IChatAvatarImageProcessor
{
    Task<ChatAvatarProcessingResult> ProcessAsync(byte[] rawContent, CancellationToken cancellationToken = default);
}

/// <summary>Used while <c>Chat:AvatarProcessing</c> is misconfigured, so a bad config fails closed, not silently.</summary>
public sealed class UnavailableChatAvatarImageProcessor : IChatAvatarImageProcessor
{
    public Task<ChatAvatarProcessingResult> ProcessAsync(byte[] rawContent, CancellationToken cancellationToken = default) =>
        Task.FromResult(ChatAvatarProcessingResult.Failure(ChatAvatarProcessingError.Unavailable));
}

/// <summary>How many people reacted with <c>Reaction</c> to a message, and who (so a client can highlight its own).</summary>
public sealed record ChatReactionSummaryDto(string Reaction, int Count, IReadOnlyList<Guid> EmployeeIds);

/// <summary>
/// The quoted message of a reply, resolved when the reply is read. A deleted original has <c>IsDeleted</c> and no body.
/// If the reader joined after the original was sent, they get a redacted stub instead: <c>IsRedacted</c>, and no sender,
/// name, body or attachment information.
/// </summary>
public sealed record ChatReplyToDto(
    Guid MessageId,
    ChatParticipant? Sender,
    string? SenderDisplayName,
    string? BodyPreview,
    bool HasAttachments,
    bool IsDeleted,
    bool IsRedacted = false);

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
    IReadOnlyList<ChatAttachmentSummaryDto>? Attachments = null,
    IReadOnlyList<ChatReactionSummaryDto>? Reactions = null,
    ChatReplyToDto? ReplyTo = null,
    DateTimeOffset? PinnedAt = null,
    Guid? PinnedByEmployeeId = null,
    IReadOnlyList<Guid>? MentionedEmployeeIds = null);

/// <summary>Search over the caller's own visible messages, across one conversation or all of them.</summary>
public sealed record SearchChatMessagesQuery(
    string Text,
    Guid? ConversationId = null,
    Guid? SenderEmployeeId = null,
    DateTimeOffset? SentFrom = null,
    DateTimeOffset? SentTo = null,
    bool? HasAttachment = null,
    int Page = 1,
    int PageSize = 25);

/// <summary>Enough about a hit's conversation to show and open it, without the rest of <see cref="ChatConversationDto"/>.</summary>
public sealed record ChatSearchConversationDto(
    Guid Id,
    ChatConversationType Type,
    string? Title,
    IReadOnlyList<ChatConversationParticipantDto> Participants);

public sealed record ChatMessageSearchHitDto(ChatSearchConversationDto Conversation, ChatMessageDto Message);

public sealed record ChatMessageSearchResultDto(
    IReadOnlyList<ChatMessageSearchHitDto> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages);

public sealed record SetChatReactionCommand(string Reaction);

/// <summary>
/// Hub push <c>chatReaction</c>: the full, current reaction summary of one message (so a missed push cannot drift).
/// Not persisted: REST returns the same summary with every message.
/// </summary>
public sealed record ChatReactionsChanged(
    Guid ConversationId,
    Guid MessageId,
    long MessageSequence,
    IReadOnlyList<ChatReactionSummaryDto> Reactions,
    Guid ActorEmployeeId,
    DateTimeOffset OccurredAt);

public interface IChatReactionService
{
    Task<ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>> SetAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        string reaction,
        CancellationToken cancellationToken);

    Task<ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>> RemoveAsync(
        ChatActor actor,
        Guid conversationId,
        Guid messageId,
        CancellationToken cancellationToken);
}

public sealed class UnavailableChatReactionService : IChatReactionService
{
    public Task<ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>> SetAsync(
        ChatActor actor, Guid conversationId, Guid messageId, string reaction, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>.Failure(
            ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>> RemoveAsync(
        ChatActor actor, Guid conversationId, Guid messageId, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<IReadOnlyList<ChatReactionSummaryDto>>.Failure(
            ChatOperationStatus.DependencyUnavailable, "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));
}

/// <summary>
/// Ephemeral hub push (<c>chatTyping</c>): never persisted, never replayed, sent only to the other active members.
/// </summary>
public sealed record ChatTypingEvent(
    Guid ConversationId,
    Guid EmployeeId,
    string DisplayName,
    bool IsTyping,
    DateTimeOffset OccurredAt);

/// <summary>
/// One event payload goes to every member, but a reply's quote depends on each reader's visibility. When a reply quotes a
/// message that some recipients cannot see, the publisher sends them <c>Message</c> replaced by <c>RedactedMessage</c>.
/// </summary>
public sealed record ChatReplyRedaction(long TargetSequence, ChatMessageDto RedactedMessage);

public sealed record ChatRealtimeEvent(
    Guid ConversationId,
    string EventType,
    long Sequence,
    ChatMessageDto? Message,
    Guid ActorEmployeeId,
    DateTimeOffset OccurredAt,
    Guid? AlsoIncludeEmployeeId = null,
    [property: JsonIgnore] ChatReplyRedaction? ReplyRedaction = null);

/// <summary>
/// Hub push <c>chatUnread</c>, sent only to the actor's own <c>user:{id}</c> group so their other devices stay in sync.
/// Not persisted: REST (<c>isMarkedUnread</c> on the conversation) is the source of truth.
/// </summary>
public sealed record ChatUnreadChanged(
    Guid ConversationId,
    Guid EmployeeId,
    bool IsMarkedUnread,
    DateTimeOffset OccurredAt);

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

    /// <summary>Live push of a message's reactions. Default: nothing (publishers that only record events ignore it).</summary>
    ValueTask PublishReactionsAsync(ChatReactionsChanged change, CancellationToken cancellationToken = default) =>
        ValueTask.CompletedTask;

    /// <summary>Live push of a "mark as unread" change to the actor's own devices only. Default: nothing.</summary>
    ValueTask PublishUnreadChangedAsync(ChatUnreadChanged change, CancellationToken cancellationToken = default) =>
        ValueTask.CompletedTask;
}

public sealed class NoopChatEventPublisher : IChatEventPublisher
{
    public ValueTask PublishAsync(ChatRealtimeEvent realtimeEvent, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
}

public interface IChatRepository
{
    Task<ChatOperationResult<ChatNotificationPreferenceDto>> GetNotificationPreferenceAsync(
        ChatActor actor,
        CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatNotificationPreferenceDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    Task<ChatOperationResult<ChatNotificationPreferenceDto>> UpdateNotificationPreferenceAsync(
        ChatActor actor,
        UpdateChatNotificationPreferenceCommand command,
        CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatNotificationPreferenceDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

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

    /// <summary>Pins or unpins a message for everyone in the conversation. Idempotent; a deleted message cannot be pinned.</summary>
    Task<ChatOperationResult<ChatMessageDto>> SetMessagePinnedAsync(ChatActor actor, Guid conversationId, Guid messageId, bool pinned, CancellationToken cancellationToken);

    /// <summary>Every currently pinned message of the conversation that this member can see, newest pin first.</summary>
    Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListPinnedMessagesAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken);

    /// <summary>Renames a group and sets or clears its description. Groups only; Owner or Administrator.</summary>
    Task<ChatOperationResult<bool>> UpdateGroupDetailsAsync(ChatActor actor, Guid conversationId, UpdateChatGroupDetailsCommand command, CancellationToken cancellationToken);

    /// <summary>Sets or replaces the group picture (the bytes are validated here). Groups only; Owner or Administrator.</summary>
    Task<ChatOperationResult<bool>> SetGroupPictureAsync(ChatActor actor, Guid conversationId, byte[] content, CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> RemoveGroupPictureAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken);

    /// <summary>The group's picture for any active member; NotFound when there is none.</summary>
    Task<ChatOperationResult<ChatPictureDto>> OpenGroupPictureAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken);

    /// <summary>
    /// Direct chats: the caller's private nickname for the other person. Groups: the target's group-wide nickname, set by
    /// the target themself or by an Owner or Administrator.
    /// </summary>
    Task<ChatOperationResult<bool>> SetNicknameAsync(ChatActor actor, Guid conversationId, Guid targetEmployeeId, SetChatNicknameCommand command, CancellationToken cancellationToken);

    /// <summary>The caller's own mute flag for a conversation. Idempotent.</summary>
    Task<ChatOperationResult<bool>> SetMutedAsync(ChatActor actor, Guid conversationId, bool muted, CancellationToken cancellationToken);

    /// <summary>Records that the caller's client has received messages up to <c>Sequence</c> (monotonic). Drives "Delivered".</summary>
    Task<ChatOperationResult<bool>> MarkDeliveredAsync(ChatActor actor, Guid conversationId, MarkChatDeliveredCommand command, CancellationToken cancellationToken);

    /// <summary>Direct chats: the groups the caller and the other person are both in.</summary>
    Task<ChatOperationResult<IReadOnlyList<ChatMutualGroupDto>>> ListMutualGroupsAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken);

    /// <summary>
    /// Text search over messages the caller can currently see: one conversation (must be an active member) or, when
    /// <see cref="SearchChatMessagesQuery.ConversationId"/> is null, every conversation the caller is an active
    /// member of. Never returns a message hidden-for-me, deleted, or from before the caller's visibility point.
    /// </summary>
    Task<ChatOperationResult<ChatMessageSearchResultDto>> SearchMessagesAsync(ChatActor actor, SearchChatMessagesQuery query, CancellationToken cancellationToken);

    /// <summary>"Delete for me": hides one message from this member only. Idempotent; nobody else is affected.</summary>
    Task<ChatOperationResult<bool>> HideMessageForMemberAsync(ChatActor actor, Guid conversationId, Guid messageId, CancellationToken cancellationToken);

    Task<ChatOperationResult<bool>> MarkReadAsync(ChatActor actor, Guid conversationId, MarkChatReadCommand command, CancellationToken cancellationToken);

    /// <summary>Sets the member's display-only "unread" flag. Idempotent; never moves the read cursor.</summary>
    Task<ChatOperationResult<bool>> MarkUnreadAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken);

    /// <summary>
    /// "Delete chat from me": hides the conversation and clears its history for this member, who stays a member.
    /// Idempotent. Leaving a group remains a separate operation.
    /// </summary>
    Task<ChatOperationResult<bool>> DeleteConversationForMemberAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken);
}

/// <summary>
/// Safe default until the Internal PostgreSQL migration stream is configured.
/// It prevents an accidentally enabled chat route from ever pretending that a
/// command succeeded.
/// </summary>
public sealed class UnavailableChatRepository : IChatRepository
{
    public Task<ChatOperationResult<ChatNotificationPreferenceDto>> GetNotificationPreferenceAsync(ChatActor actor, CancellationToken cancellationToken) =>
        Unavailable<ChatNotificationPreferenceDto>();

    public Task<ChatOperationResult<ChatNotificationPreferenceDto>> UpdateNotificationPreferenceAsync(ChatActor actor, UpdateChatNotificationPreferenceCommand command, CancellationToken cancellationToken) =>
        Unavailable<ChatNotificationPreferenceDto>();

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

    public Task<ChatOperationResult<ChatMessageDto>> SetMessagePinnedAsync(ChatActor actor, Guid conversationId, Guid messageId, bool pinned, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<ChatMessageDto>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<IReadOnlyList<ChatMessageDto>>> ListPinnedMessagesAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<IReadOnlyList<ChatMessageDto>>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> UpdateGroupDetailsAsync(ChatActor actor, Guid conversationId, UpdateChatGroupDetailsCommand command, CancellationToken cancellationToken) => Unavailable<bool>();

    public Task<ChatOperationResult<bool>> SetGroupPictureAsync(ChatActor actor, Guid conversationId, byte[] content, CancellationToken cancellationToken) => Unavailable<bool>();

    public Task<ChatOperationResult<bool>> RemoveGroupPictureAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => Unavailable<bool>();

    public Task<ChatOperationResult<ChatPictureDto>> OpenGroupPictureAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => Unavailable<ChatPictureDto>();

    public Task<ChatOperationResult<bool>> SetNicknameAsync(ChatActor actor, Guid conversationId, Guid targetEmployeeId, SetChatNicknameCommand command, CancellationToken cancellationToken) => Unavailable<bool>();

    public Task<ChatOperationResult<bool>> SetMutedAsync(ChatActor actor, Guid conversationId, bool muted, CancellationToken cancellationToken) => Unavailable<bool>();

    public Task<ChatOperationResult<bool>> MarkDeliveredAsync(ChatActor actor, Guid conversationId, MarkChatDeliveredCommand command, CancellationToken cancellationToken) => Unavailable<bool>();

    public Task<ChatOperationResult<IReadOnlyList<ChatMutualGroupDto>>> ListMutualGroupsAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) => Unavailable<IReadOnlyList<ChatMutualGroupDto>>();

    public Task<ChatOperationResult<ChatMessageSearchResultDto>> SearchMessagesAsync(ChatActor actor, SearchChatMessagesQuery query, CancellationToken cancellationToken) => Unavailable<ChatMessageSearchResultDto>();

    private static Task<ChatOperationResult<T>> Unavailable<T>() =>
        Task.FromResult(ChatOperationResult<T>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> HideMessageForMemberAsync(ChatActor actor, Guid conversationId, Guid messageId, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> MarkReadAsync(ChatActor actor, Guid conversationId, MarkChatReadCommand command, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> MarkUnreadAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));

    public Task<ChatOperationResult<bool>> DeleteConversationForMemberAsync(ChatActor actor, Guid conversationId, CancellationToken cancellationToken) =>
        Task.FromResult(ChatOperationResult<bool>.Failure(
            ChatOperationStatus.DependencyUnavailable,
            "ASQ-CHAT-PERSISTENCE-UNAVAILABLE"));
}
