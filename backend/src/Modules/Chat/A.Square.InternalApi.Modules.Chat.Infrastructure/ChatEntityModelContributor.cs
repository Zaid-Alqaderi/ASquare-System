using A.Square.InternalApi.Persistence;
using A.Square.InternalApi.Modules.Chat.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalApi.Modules.Chat.Infrastructure;

public sealed class ChatEntityModelContributor : IInternalModelContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        ConfigureConversations(modelBuilder.Entity<ChatConversationEntity>());
        ConfigureMembers(modelBuilder.Entity<ChatConversationMemberEntity>());
        ConfigureMessages(modelBuilder.Entity<ChatMessageEntity>());
        ConfigureEvents(modelBuilder.Entity<ChatMessageEventEntity>());
        ConfigureAttachments(modelBuilder.Entity<ChatAttachmentEntity>());
    }

    private static void ConfigureConversations(EntityTypeBuilder<ChatConversationEntity> builder)
    {
        builder.ToTable(
            "chat_conversations",
            table => table.HasCheckConstraint(
                "ck_chat_conversations_shape",
                """
                "conversation_type" IN ('Direct', 'Group')
                AND (
                  (
                    "conversation_type" = 'Direct'
                    AND "title" IS NULL
                    AND "owner_tenant_id" IS NULL
                    AND "owner_object_id" IS NULL
                    AND "direct_first_tenant_id" IS NOT NULL
                    AND "direct_first_object_id" IS NOT NULL
                    AND "direct_second_tenant_id" IS NOT NULL
                    AND "direct_second_object_id" IS NOT NULL
                    AND (
                      "direct_first_object_id" < "direct_second_object_id"
                      OR (
                        "direct_first_object_id" = "direct_second_object_id"
                        AND "direct_first_tenant_id" < "direct_second_tenant_id"
                      )
                    )
                  )
                  OR
                  (
                    "conversation_type" = 'Group'
                    AND "title" IS NOT NULL
                    AND btrim("title") <> ''
                    AND "owner_tenant_id" IS NOT NULL
                    AND "owner_object_id" IS NOT NULL
                    AND "direct_first_tenant_id" IS NULL
                    AND "direct_first_object_id" IS NULL
                    AND "direct_second_tenant_id" IS NULL
                    AND "direct_second_object_id" IS NULL
                  )
                )
                """));

        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.ConversationType)
            .HasColumnName("conversation_type")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(entity => entity.Title).HasColumnName("title").HasMaxLength(ChatConversationRules.MaxTitleLength);
        builder.Property(entity => entity.CreatedByTenantId).HasColumnName("created_by_tenant_id").IsRequired();
        builder.Property(entity => entity.CreatedByObjectId).HasColumnName("created_by_object_id").IsRequired();
        builder.Property(entity => entity.OwnerTenantId).HasColumnName("owner_tenant_id");
        builder.Property(entity => entity.OwnerObjectId).HasColumnName("owner_object_id");
        builder.Property(entity => entity.DirectFirstTenantId).HasColumnName("direct_first_tenant_id");
        builder.Property(entity => entity.DirectFirstObjectId).HasColumnName("direct_first_object_id");
        builder.Property(entity => entity.DirectSecondTenantId).HasColumnName("direct_second_tenant_id");
        builder.Property(entity => entity.DirectSecondObjectId).HasColumnName("direct_second_object_id");
        builder.Property(entity => entity.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.RowVersion).HasColumnName("row_version").HasDefaultValue(0L).IsConcurrencyToken().IsRequired();

        builder.HasIndex(entity => new
        {
            entity.DirectFirstTenantId,
            entity.DirectFirstObjectId,
            entity.DirectSecondTenantId,
            entity.DirectSecondObjectId,
        })
        .HasDatabaseName("ux_chat_conversations_active_direct_pair")
        .HasFilter("\"is_active\" = TRUE AND \"conversation_type\" = 'Direct'")
        .IsUnique();

        builder.HasMany(entity => entity.Members)
            .WithOne(member => member.Conversation)
            .HasForeignKey(member => member.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(entity => entity.Messages)
            .WithOne(message => message.Conversation)
            .HasForeignKey(message => message.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(entity => entity.Events)
            .WithOne(eventEntity => eventEntity.Conversation)
            .HasForeignKey(eventEntity => eventEntity.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureMembers(EntityTypeBuilder<ChatConversationMemberEntity> builder)
    {
        builder.ToTable(
            "chat_conversation_members",
            table => table.HasCheckConstraint(
                "ck_chat_conversation_members_role",
                "\"membership_role\" IN ('Owner', 'Admin', 'Member')"));

        builder.HasKey(entity => new { entity.ConversationId, entity.TenantId, entity.ObjectId });
        builder.Property(entity => entity.ConversationId).HasColumnName("conversation_id");
        builder.Property(entity => entity.TenantId).HasColumnName("tenant_id");
        builder.Property(entity => entity.ObjectId).HasColumnName("object_id");
        builder.Property(entity => entity.DisplayNameSnapshot)
            .HasColumnName("display_name_snapshot")
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(entity => entity.MembershipRole)
            .HasColumnName("membership_role")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(entity => entity.JoinedAt).HasColumnName("joined_at").IsRequired();
        builder.Property(entity => entity.LeftAt).HasColumnName("left_at");
        builder.Property(entity => entity.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();
        builder.Property(entity => entity.LastReadSequence).HasColumnName("last_read_sequence").HasDefaultValue(0L).IsRequired();

        builder.HasIndex(entity => new { entity.TenantId, entity.ObjectId, entity.IsActive })
            .HasDatabaseName("ix_chat_conversation_members_actor_active");
    }

    private static void ConfigureMessages(EntityTypeBuilder<ChatMessageEntity> builder)
    {
        builder.ToTable(
            "chat_messages",
            table =>
            {
                table.HasCheckConstraint(
                    "ck_chat_messages_body",
                    "\"body\" IS NULL OR btrim(\"body\") <> ''");
                table.HasCheckConstraint(
                    "ck_chat_messages_client_id",
                    "\"client_message_id\" <> '00000000-0000-0000-0000-000000000000'");
            });

        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.ConversationId).HasColumnName("conversation_id").IsRequired();
        builder.Property(entity => entity.Sequence).HasColumnName("sequence").IsRequired();
        builder.Property(entity => entity.SenderTenantId).HasColumnName("sender_tenant_id").IsRequired();
        builder.Property(entity => entity.SenderObjectId).HasColumnName("sender_object_id").IsRequired();
        builder.Property(entity => entity.SenderDisplayNameSnapshot)
            .HasColumnName("sender_display_name_snapshot")
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(entity => entity.ClientMessageId).HasColumnName("client_message_id").IsRequired();
        builder.Property(entity => entity.Body).HasColumnName("body").HasMaxLength(ChatMessageRules.MaxBodyLength);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.EditedAt).HasColumnName("edited_at");
        builder.Property(entity => entity.DeletedAt).HasColumnName("deleted_at");
        builder.Property(entity => entity.RowVersion).HasColumnName("row_version").HasDefaultValue(0L).IsConcurrencyToken().IsRequired();

        builder.HasIndex(entity => new { entity.ConversationId, entity.Sequence })
            .HasDatabaseName("ux_chat_messages_conversation_sequence")
            .IsUnique();
        builder.HasIndex(entity => new
        {
            entity.ConversationId,
            entity.SenderTenantId,
            entity.SenderObjectId,
            entity.ClientMessageId,
        })
        .HasDatabaseName("ux_chat_messages_client_id")
        .IsUnique();

        builder.HasMany(entity => entity.Attachments)
            .WithOne(attachment => attachment.Message)
            .HasForeignKey(attachment => attachment.MessageId)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureEvents(EntityTypeBuilder<ChatMessageEventEntity> builder)
    {
        builder.ToTable(
            "chat_message_events",
            table => table.HasCheckConstraint(
                "ck_chat_message_events_type",
                "\"event_type\" IN ('message.created', 'message.updated', 'message.deleted', 'read.updated', 'conversation.membershipChanged')"));

        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.ConversationId).HasColumnName("conversation_id").IsRequired();
        builder.Property(entity => entity.MessageId).HasColumnName("message_id");
        builder.Property(entity => entity.EventType).HasColumnName("event_type").HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.Sequence).HasColumnName("sequence").IsRequired();
        builder.Property(entity => entity.ActorTenantId).HasColumnName("actor_tenant_id").IsRequired();
        builder.Property(entity => entity.ActorObjectId).HasColumnName("actor_object_id").IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(entity => new { entity.ConversationId, entity.Sequence })
            .HasDatabaseName("ix_chat_message_events_conversation_sequence");
    }

    private static void ConfigureAttachments(EntityTypeBuilder<ChatAttachmentEntity> builder)
    {
        builder.ToTable(
            "chat_attachments",
            table => table.HasCheckConstraint(
                "ck_chat_attachments_scan_state",
                "\"scan_state\" IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed') AND \"size_bytes\" > 0"));

        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.ConversationId).HasColumnName("conversation_id").IsRequired();
        builder.Property(entity => entity.MessageId).HasColumnName("message_id");
        builder.Property(entity => entity.UploadedByTenantId).HasColumnName("uploaded_by_tenant_id").IsRequired();
        builder.Property(entity => entity.UploadedByObjectId).HasColumnName("uploaded_by_object_id").IsRequired();
        builder.Property(entity => entity.StoredFileObjectId).HasColumnName("stored_file_object_id").IsRequired();
        builder.Property(entity => entity.OriginalNameSnapshot).HasColumnName("original_name_snapshot").HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.ValidatedContentType).HasColumnName("validated_content_type").HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.SizeBytes).HasColumnName("size_bytes").IsRequired();
        builder.Property(entity => entity.ScanState).HasColumnName("scan_state").HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.DeletedAt).HasColumnName("deleted_at");
        builder.HasIndex(entity => new { entity.ConversationId, entity.MessageId })
            .HasDatabaseName("ix_chat_attachments_conversation_message");
        builder.HasIndex(entity => new
        {
            entity.ConversationId,
            entity.UploadedByTenantId,
            entity.UploadedByObjectId,
            entity.MessageId,
        })
        .HasDatabaseName("ix_chat_attachments_staged_owner");
        builder.HasOne(entity => entity.Conversation)
            .WithMany()
            .HasForeignKey(entity => entity.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(entity => entity.StoredFileObjectId)
            .HasDatabaseName("ux_chat_attachments_stored_file_object")
            .IsUnique();
    }
}
