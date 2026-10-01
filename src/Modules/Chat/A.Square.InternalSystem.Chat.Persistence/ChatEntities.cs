using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.FileStorage.Domain;

namespace A.Square.InternalSystem.Chat.Persistence;

internal sealed class ChatNotificationPreferenceEntity : IOptimisticallyConcurrent
{
    public Guid EmployeeId { get; set; }
    public bool DesktopNotificationsEnabled { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Guid RowVersion { get; set; }
}

internal sealed class ChatConversationEntity : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public ChatConversationType ConversationType { get; set; }

    public string? Title { get; set; }

    /// <summary>Optional group description (groups only).</summary>
    public string? Description { get; set; }

    /// <summary>Set while the group has a custom picture; changes whenever the picture changes (a cache key for clients).</summary>
    public DateTimeOffset? PictureUpdatedAt { get; set; }

    public Guid CreatedByEmployeeId { get; set; }

    public Guid? DirectFirstEmployeeId { get; set; }

    public Guid? DirectSecondEmployeeId { get; set; }

    /// <summary>Deprecated (D4): superseded by the per-member <c>archived_at</c>; no code reads or writes it. Dropped by a later contract migration.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>The project this group belongs to (<c>projects.id</c>); at most one conversation per project.</summary>
    public Guid? ProjectId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid RowVersion { get; set; }

    public ICollection<ChatConversationMemberEntity> Members { get; set; } = [];

    public ICollection<ChatMessageEntity> Messages { get; set; } = [];

    public ICollection<ChatMessageEventEntity> Events { get; set; } = [];

    public ICollection<ChatAttachmentEntity> Attachments { get; set; } = [];
}

/// <summary>The custom picture of a group, kept apart from the conversation row so listing conversations never loads the bytes.</summary>
internal sealed class ChatConversationPictureEntity
{
    public Guid ConversationId { get; set; }

    public string ContentType { get; set; } = string.Empty;

    public byte[] Content { get; set; } = [];

    public DateTimeOffset UpdatedAt { get; set; }

    public Guid UpdatedByEmployeeId { get; set; }

    /// <summary>Set when the picture is removed: the row is kept (business records are never hard-deleted) with its bytes cleared.</summary>
    public DateTimeOffset? RemovedAt { get; set; }
}

/// <summary>One person's reaction to one message (a person has at most one per message).</summary>
internal sealed class ChatMessageReactionEntity
{
    public Guid Id { get; set; }

    public Guid MessageId { get; set; }

    public Guid ConversationId { get; set; }

    public Guid EmployeeId { get; set; }

    public string Reaction { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Set when the person clears their reaction (records are never hard-deleted); null while it is active.</summary>
    public DateTimeOffset? RemovedAt { get; set; }

    public ChatMessageEntity Message { get; set; } = null!;
}

internal sealed class ChatConversationMemberEntity
{
    public Guid ConversationId { get; set; }

    public Guid Id { get; set; }

    public Guid EmployeeId { get; set; }

    public string DisplayNameSnapshot { get; set; } = string.Empty;

    public ChatMembershipRole MembershipRole { get; set; }

    public Guid AddedByEmployeeId { get; set; }

    public DateTimeOffset JoinedAt { get; set; }

    public DateTimeOffset? LeftAt { get; set; }

    /// <summary>Per-member archive flag (D4). Null means the conversation is in this member's inbox.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    /// <summary>
    /// Display-only "mark as unread" flag for this member. It is NOT a cursor rewind: <c>LastReadSequence</c> is untouched,
    /// because that cursor is also the read receipt other members see. Cleared when the read cursor next advances.
    /// </summary>
    public DateTimeOffset? MarkedUnreadAt { get; set; }

    /// <summary>
    /// "Delete chat from me": hides the conversation from this member's list and clears their history (via the
    /// <c>VisibleFrom*</c> gates) while they stay a member. Cleared by a new message or by re-opening a direct chat.
    /// </summary>
    public DateTimeOffset? DeletedAt { get; set; }

    public long VisibleFromSequence { get; set; }

    public long VisibleFromEventPosition { get; set; }

    public long LastReadSequence { get; set; }

    /// <summary>Highest message sequence this member's client has received (drives "Delivered"). Reading also counts as delivered.</summary>
    public long LastDeliveredSequence { get; set; }

    /// <summary>Groups: how this member is displayed in the group, shared with everyone in it. Never changes the account name.</summary>
    public string? GroupNickname { get; set; }

    /// <summary>Direct chats: the nickname THIS member gave the other person. Only this member ever sees it.</summary>
    public string? PartnerNickname { get; set; }

    /// <summary>Personal mute flag: this member gets no notifications for the conversation while set.</summary>
    public DateTimeOffset? MutedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;

}

internal sealed class ChatMessageEntity : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public long Sequence { get; set; }

    public Guid SenderEmployeeId { get; set; }

    public string SenderDisplayNameSnapshot { get; set; } = string.Empty;

    public Guid ClientMessageId { get; set; }

    /// <summary>Structural reply reference (same conversation, enforced on send). The quote itself is resolved at read time, never stored.</summary>
    public Guid? ReplyToMessageId { get; set; }

    public string? Body { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? EditedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>Set while the message is pinned. A pin is shared by everyone in the conversation.</summary>
    public DateTimeOffset? PinnedAt { get; set; }

    public Guid? PinnedByEmployeeId { get; set; }

    public Guid RowVersion { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;

    public ICollection<ChatAttachmentEntity> Attachments { get; set; } = [];

    public ICollection<ChatMessageReactionEntity> Reactions { get; set; } = [];

    public ICollection<ChatMessageMentionEntity> Mentions { get; set; } = [];
}

/// <summary>An @mention of one employee in one message; a structural reference validated against active membership at send time.</summary>
internal sealed class ChatMessageMentionEntity
{
    public Guid MessageId { get; set; }

    public Guid EmployeeId { get; set; }

    public ChatMessageEntity Message { get; set; } = null!;
}

/// <summary>"Delete for me": the message stays for everyone else and is only hidden from this member.</summary>
internal sealed class ChatMessageHiddenEntity
{
    public Guid MessageId { get; set; }

    public Guid EmployeeId { get; set; }

    public DateTimeOffset HiddenAt { get; set; }
}

internal sealed class ChatMessageEventEntity
{
    public Guid Id { get; set; }

    public long Position { get; set; }

    public Guid ConversationId { get; set; }

    public Guid? MessageId { get; set; }

    public string EventType { get; set; } = string.Empty;

    public long Sequence { get; set; }

    public Guid ActorEmployeeId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;

    public ChatMessageEntity? Message { get; set; }
}

internal sealed class ChatAttachmentEntity : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    /// <summary>Null while the upload is staged and awaiting message commit.</summary>
    public Guid? MessageId { get; set; }

    public Guid StoredFileObjectId { get; set; }

    /// <summary>Required to prevent another member from claiming a staged upload.</summary>
    public Guid UploadedByEmployeeId { get; set; }

    public string OriginalNameSnapshot { get; set; } = string.Empty;

    public string ValidatedContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public string ScanState { get; set; } = "PendingScan";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    /// <summary>Set once the stored bytes are confirmed removed; keeps finished rows out of the cleanup window.</summary>
    public DateTimeOffset? StorageRemovedAt { get; set; }

    public Guid RowVersion { get; set; }

    public ChatMessageEntity? Message { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;

    public StoredFileObject StoredFileObject { get; set; } = null!;
}
