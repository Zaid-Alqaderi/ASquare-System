using A.Square.InternalApi.Modules.Chat.Domain;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

internal sealed class ChatConversationEntity
{
    public Guid Id { get; set; }

    public ChatConversationType ConversationType { get; set; }

    public string? Title { get; set; }

    public Guid CreatedByTenantId { get; set; }

    public Guid CreatedByObjectId { get; set; }

    public Guid? OwnerTenantId { get; set; }

    public Guid? OwnerObjectId { get; set; }

    public Guid? DirectFirstTenantId { get; set; }

    public Guid? DirectFirstObjectId { get; set; }

    public Guid? DirectSecondTenantId { get; set; }

    public Guid? DirectSecondObjectId { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public long RowVersion { get; set; }

    public ICollection<ChatConversationMemberEntity> Members { get; set; } = [];

    public ICollection<ChatMessageEntity> Messages { get; set; } = [];

    public ICollection<ChatMessageEventEntity> Events { get; set; } = [];
}

internal sealed class ChatConversationMemberEntity
{
    public Guid ConversationId { get; set; }

    public Guid TenantId { get; set; }

    public Guid ObjectId { get; set; }

    public string DisplayNameSnapshot { get; set; } = string.Empty;

    public ChatMembershipRole MembershipRole { get; set; }

    public DateTimeOffset JoinedAt { get; set; }

    public DateTimeOffset? LeftAt { get; set; }

    public bool IsActive { get; set; } = true;

    public long LastReadSequence { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;
}

internal sealed class ChatMessageEntity
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public long Sequence { get; set; }

    public Guid SenderTenantId { get; set; }

    public Guid SenderObjectId { get; set; }

    public string SenderDisplayNameSnapshot { get; set; } = string.Empty;

    public Guid ClientMessageId { get; set; }

    public string? Body { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? EditedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public long RowVersion { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;

    public ICollection<ChatAttachmentEntity> Attachments { get; set; } = [];
}

internal sealed class ChatMessageEventEntity
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public Guid? MessageId { get; set; }

    public string EventType { get; set; } = string.Empty;

    public long Sequence { get; set; }

    public Guid ActorTenantId { get; set; }

    public Guid ActorObjectId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;
}

internal sealed class ChatAttachmentEntity
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    /// <summary>Null while the upload is staged and awaiting message commit.</summary>
    public Guid? MessageId { get; set; }

    public Guid UploadedByTenantId { get; set; }

    public Guid UploadedByObjectId { get; set; }

    public Guid StoredFileObjectId { get; set; }

    public string OriginalNameSnapshot { get; set; } = string.Empty;

    public string ValidatedContentType { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public string ScanState { get; set; } = "PendingScan";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? DeletedAt { get; set; }

    public ChatMessageEntity? Message { get; set; }

    public ChatConversationEntity Conversation { get; set; } = null!;
}
