using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;
/// <inheritdoc />
public partial class AddChatPhase1Enhancements : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "reply_to_message_id",
            schema: "internal",
            table: "chat_messages",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            schema: "internal",
            table: "chat_conversation_members",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "marked_unread_at",
            schema: "internal",
            table: "chat_conversation_members",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_chat_messages_reply_to_message",
            schema: "internal",
            table: "chat_messages",
            column: "reply_to_message_id");

        migrationBuilder.AddForeignKey(
            name: "fk_chat_messages_reply_to_message",
            schema: "internal",
            table: "chat_messages",
            column: "reply_to_message_id",
            principalSchema: "internal",
            principalTable: "chat_messages",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        // One-off data fix for the delete-for-everyone attachment leak: earlier deletes soft-deleted the message but
        // left its attachments live, so the reconciler never purged their bytes. Retire them now so it does.
        // Idempotent (only rows still lacking deleted_at) and never touches attachments of non-deleted messages.
        migrationBuilder.Sql(
            """
            UPDATE internal.chat_attachments AS attachment
            SET deleted_at = message.deleted_at,
                row_version = gen_random_uuid()
            FROM internal.chat_messages AS message
            WHERE attachment.message_id = message.id
              AND message.deleted_at IS NOT NULL
              AND attachment.deleted_at IS NULL;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The attachment backfill in Up is intentionally not reversed: those attachments belong to deleted messages.
        migrationBuilder.DropForeignKey(
            name: "fk_chat_messages_reply_to_message",
            schema: "internal",
            table: "chat_messages");

        migrationBuilder.DropIndex(
            name: "ix_chat_messages_reply_to_message",
            schema: "internal",
            table: "chat_messages");

        migrationBuilder.DropColumn(
            name: "reply_to_message_id",
            schema: "internal",
            table: "chat_messages");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            schema: "internal",
            table: "chat_conversation_members");

        migrationBuilder.DropColumn(
            name: "marked_unread_at",
            schema: "internal",
            table: "chat_conversation_members");
    }
}
