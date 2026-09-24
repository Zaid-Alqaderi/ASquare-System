using A.Square.InternalSystem.Chat.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace A.Square.InternalSystem.Chat.Persistence.Configuration;

public sealed class ChatEntityModelContributor : IInternalModelConfigurationContributor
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
                    AND "direct_first_employee_id" IS NOT NULL
                    AND "direct_second_employee_id" IS NOT NULL
                    AND "direct_first_employee_id" <> "direct_second_employee_id"
                    AND "direct_first_employee_id" < "direct_second_employee_id"
                  )
                  OR
                  (
                    "conversation_type" = 'Group'
                    AND "title" IS NOT NULL
                    AND btrim("title") <> ''
                    AND "direct_first_employee_id" IS NULL
                    AND "direct_second_employee_id" IS NULL
                  )
                )
                """));

        builder.HasKey(entity => entity.Id).HasName("pk_chat_conversations");
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.ConversationType)
            .HasColumnName("conversation_type")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(entity => entity.Title).HasColumnName("title").HasMaxLength(ChatConversationRules.MaxTitleLength);
        builder.Property(entity => entity.CreatedByEmployeeId).HasColumnName("created_by_employee_id").IsRequired();
        builder.Property(entity => entity.DirectFirstEmployeeId).HasColumnName("direct_first_employee_id");
        builder.Property(entity => entity.DirectSecondEmployeeId).HasColumnName("direct_second_employee_id");
        builder.Property(entity => entity.ArchivedAt).HasColumnName("archived_at");
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.RowVersion).HasColumnName("row_version").HasDefaultValue(0L).IsConcurrencyToken().IsRequired();

        builder.HasIndex(entity => new { entity.DirectFirstEmployeeId, entity.DirectSecondEmployeeId })
            .HasDatabaseName("ux_chat_conversations_direct_pair")
            .HasFilter("\"conversation_type\" = 'Direct'")
            .IsUnique();

        builder.HasOne<Employee>().WithMany().HasForeignKey(entity => entity.CreatedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_conversations_created_by_employee");
        builder.HasOne<Employee>().WithMany().HasForeignKey(entity => entity.DirectFirstEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_conversations_direct_first_employee");
        builder.HasOne<Employee>().WithMany().HasForeignKey(entity => entity.DirectSecondEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_conversations_direct_second_employee");

        builder.HasMany(entity => entity.Members)
            .WithOne(member => member.Conversation)
            .HasForeignKey(member => member.ConversationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_chat_conversation_members_conversation");
        builder.HasMany(entity => entity.Messages)
            .WithOne(message => message.Conversation)
            .HasForeignKey(message => message.ConversationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_chat_messages_conversation");
        builder.HasMany(entity => entity.Events)
            .WithOne(eventEntity => eventEntity.Conversation)
            .HasForeignKey(eventEntity => eventEntity.ConversationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_chat_message_events_conversation");
        builder.HasMany(entity => entity.Attachments)
            .WithOne(attachment => attachment.Conversation)
            .HasForeignKey(attachment => attachment.ConversationId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_chat_attachments_conversation");
    }

    private static void ConfigureMembers(EntityTypeBuilder<ChatConversationMemberEntity> builder)
    {
        builder.ToTable(
            "chat_conversation_members",
            table => table.HasCheckConstraint(
                "ck_chat_conversation_members_shape",
                "\"visible_from_sequence\" >= 0 AND \"last_read_sequence\" >= 0 AND (\"left_at\" IS NULL OR \"left_at\" >= \"joined_at\")"));

        builder.HasKey(entity => entity.Id).HasName("pk_chat_conversation_members");
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.ConversationId).HasColumnName("conversation_id").IsRequired();
        builder.Property(entity => entity.EmployeeId).HasColumnName("employee_id").IsRequired();
        builder.Property(entity => entity.DisplayNameSnapshot)
            .HasColumnName("display_name_snapshot")
            .HasMaxLength(200)
            .IsRequired();
        builder.Property(entity => entity.MembershipRole)
            .HasColumnName("member_role")
            .HasConversion<string>()
            .HasMaxLength(16)
            .IsRequired();
        builder.Property(entity => entity.AddedByEmployeeId).HasColumnName("added_by_employee_id").IsRequired();
        builder.Property(entity => entity.JoinedAt).HasColumnName("joined_at").IsRequired();
        builder.Property(entity => entity.LeftAt).HasColumnName("left_at");
        builder.Property(entity => entity.ArchivedAt).HasColumnName("archived_at");
        builder.Property(entity => entity.VisibleFromSequence).HasColumnName("visible_from_sequence").HasDefaultValue(0L).IsRequired();
        builder.Property(entity => entity.VisibleFromEventPosition).HasColumnName("visible_from_event_position").HasDefaultValue(0L).IsRequired();
        builder.Property(entity => entity.LastReadSequence).HasColumnName("last_read_sequence").HasDefaultValue(0L).IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();

        builder.HasIndex(entity => new { entity.ConversationId, entity.EmployeeId })
            .HasDatabaseName("ux_chat_conversation_members_active_employee")
            .HasFilter("\"left_at\" IS NULL")
            .IsUnique();
        builder.HasIndex(entity => new { entity.EmployeeId, entity.LeftAt })
            .HasDatabaseName("ix_chat_conversation_members_employee_membership");
        builder.HasOne<Employee>().WithMany().HasForeignKey(entity => entity.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_conversation_members_employee");
        builder.HasOne<Employee>().WithMany().HasForeignKey(entity => entity.AddedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_conversation_members_added_by_employee");
    }

    private static void ConfigureMessages(EntityTypeBuilder<ChatMessageEntity> builder)
    {
        builder.ToTable(
            "chat_messages",
            table =>
            {
                table.HasCheckConstraint("ck_chat_messages_body", "\"body\" IS NULL OR btrim(\"body\") <> ''");
                table.HasCheckConstraint("ck_chat_messages_client_id", "\"client_message_id\" <> '00000000-0000-0000-0000-000000000000'");
            });

        builder.HasKey(entity => entity.Id).HasName("pk_chat_messages");
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.ConversationId).HasColumnName("conversation_id").IsRequired();
        builder.Property(entity => entity.Sequence).HasColumnName("sequence").IsRequired();
        builder.Property(entity => entity.SenderEmployeeId).HasColumnName("sender_employee_id").IsRequired();
        builder.Property(entity => entity.SenderDisplayNameSnapshot).HasColumnName("sender_display_name_snapshot").HasMaxLength(200).IsRequired();
        builder.Property(entity => entity.ClientMessageId).HasColumnName("client_message_id").IsRequired();
        builder.Property(entity => entity.Body).HasColumnName("body").HasMaxLength(ChatMessageRules.MaxBodyLength);
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.EditedAt).HasColumnName("edited_at");
        builder.Property(entity => entity.DeletedAt).HasColumnName("deleted_at");
        builder.Property(entity => entity.RowVersion).HasColumnName("row_version").HasDefaultValue(0L).IsConcurrencyToken().IsRequired();
        builder.HasIndex(entity => new { entity.ConversationId, entity.Sequence }).HasDatabaseName("ux_chat_messages_conversation_sequence").IsUnique();
        builder.HasIndex(entity => new { entity.ConversationId, entity.SenderEmployeeId, entity.ClientMessageId }).HasDatabaseName("ux_chat_messages_client_id").IsUnique();
        builder.HasOne<Employee>().WithMany().HasForeignKey(entity => entity.SenderEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_messages_sender_employee");
        builder.HasMany(entity => entity.Attachments)
            .WithOne(attachment => attachment.Message)
            .HasForeignKey(attachment => attachment.MessageId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_chat_attachments_message");
    }

    private static void ConfigureEvents(EntityTypeBuilder<ChatMessageEventEntity> builder)
    {
        builder.ToTable(
            "chat_message_events",
            table => table.HasCheckConstraint(
                "ck_chat_message_events_type",
                "\"event_type\" IN ('message.created', 'message.updated', 'message.deleted', 'read.updated', 'conversation.membershipChanged')"));
        builder.HasKey(entity => entity.Id).HasName("pk_chat_message_events");
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.Position).HasColumnName("position").ValueGeneratedOnAdd().IsRequired();
        builder.Property(entity => entity.ConversationId).HasColumnName("conversation_id").IsRequired();
        builder.Property(entity => entity.MessageId).HasColumnName("message_id");
        builder.Property(entity => entity.EventType).HasColumnName("event_type").HasMaxLength(64).IsRequired();
        builder.Property(entity => entity.Sequence).HasColumnName("sequence").IsRequired();
        builder.Property(entity => entity.ActorEmployeeId).HasColumnName("actor_employee_id").IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.HasIndex(entity => new { entity.ConversationId, entity.Sequence }).HasDatabaseName("ix_chat_message_events_conversation_sequence");
        builder.HasIndex(entity => new { entity.ConversationId, entity.Position })
            .HasDatabaseName("ux_chat_message_events_conversation_position")
            .IsUnique();
        builder.HasOne<Employee>().WithMany().HasForeignKey(entity => entity.ActorEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_message_events_actor_employee");
        builder.HasOne(entity => entity.Message).WithMany().HasForeignKey(entity => entity.MessageId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_message_events_message");
    }

    private static void ConfigureAttachments(EntityTypeBuilder<ChatAttachmentEntity> builder)
    {
        builder.ToTable(
            "chat_attachments",
            table => table.HasCheckConstraint(
                "ck_chat_attachments_scan_state",
                "\"size_bytes\" > 0 AND \"scan_state\" IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')"));
        builder.HasKey(entity => entity.Id).HasName("pk_chat_attachments");
        builder.Property(entity => entity.Id).HasColumnName("id");
        builder.Property(entity => entity.ConversationId).HasColumnName("conversation_id").IsRequired();
        builder.Property(entity => entity.MessageId).HasColumnName("message_id");
        builder.Property(entity => entity.StoredFileObjectId).HasColumnName("stored_file_object_id").IsRequired();
        builder.Property(entity => entity.UploadedByEmployeeId).HasColumnName("uploaded_by_employee_id").IsRequired();
        builder.Property(entity => entity.OriginalNameSnapshot).HasColumnName("original_file_name").HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.ValidatedContentType).HasColumnName("validated_content_type").HasMaxLength(128).IsRequired();
        builder.Property(entity => entity.SizeBytes).HasColumnName("size_bytes").IsRequired();
        builder.Property(entity => entity.ScanState).HasColumnName("scan_state").HasMaxLength(32).IsRequired();
        builder.Property(entity => entity.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(entity => entity.DeletedAt).HasColumnName("deleted_at");
        builder.Property(entity => entity.StorageRemovedAt).HasColumnName("storage_removed_at");
        builder.Property(entity => entity.RowVersion).HasColumnName("row_version").HasDefaultValue(0L).IsConcurrencyToken().IsRequired();
        builder.HasIndex(entity => new { entity.ConversationId, entity.MessageId }).HasDatabaseName("ix_chat_attachments_conversation_message");
        builder.HasIndex(entity => new { entity.ConversationId, entity.UploadedByEmployeeId, entity.MessageId })
            .HasDatabaseName("ix_chat_attachments_staged_owner");
        builder.HasIndex(entity => entity.StoredFileObjectId).HasDatabaseName("ux_chat_attachments_stored_file_object").IsUnique();
        builder.HasOne<Employee>().WithMany().HasForeignKey(entity => entity.UploadedByEmployeeId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_attachments_uploaded_by_employee");
        builder.HasOne(entity => entity.StoredFileObject).WithMany().HasForeignKey(entity => entity.StoredFileObjectId)
            .OnDelete(DeleteBehavior.Restrict).HasConstraintName("fk_chat_attachments_stored_file_object");
    }

}
