using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.FileStorage.Domain;

namespace A.Square.InternalSystem.Chat.Persistence;

internal sealed class ChatConversationEntity : IOptimisticallyConcurrent
{
    public Guid Id { get; set; }

    public ChatConversationType ConversationType { get; set; }

    public string? Title { get; set; }

    public Guid CreatedByEmployeeId { get; set; }

    public Guid? DirectFirstEmployeeId { get; set; }

    public Guid? DirectSecondEmployeeId { get; set; }

    /// <summary>Deprecated (D4): superseded by the per-member <c>archived_at</c>; no code reads or writes it. Dropped by a later contract migration.</summary>
    public DateTimeOffset? ArchivedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid RowVersion { get; set; }

    public ICollection<ChatConversationMemberEntity> Members { get; set; } = [];

    public ICollection<ChatMessageEntity> Messages { get; set; } = [];

    public ICollection<ChatMessageEventEntity> Events { get; set; } = [];

    public ICollection<ChatAttachmentEntity> Attachments { get; set; } = [];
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

    public long VisibleFromSequence { get; set; }

    public long VisibleFromEventPosition { get; set; }

    public long LastReadSequence { get; set; }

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

    public string? Body { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? EditedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public Guid RowVersion { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;

    public ICollection<ChatAttachmentEntity> Attachments { get; set; } = [];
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
