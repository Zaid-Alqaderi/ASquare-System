using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddChatMemberArchive : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The pair index no longer excludes archived conversations, so a pair may only have
        // one direct conversation. Abort with a clear message instead of a bare unique-violation.
        migrationBuilder.Sql(
            """
            DO $$
            BEGIN
                IF EXISTS (
                    SELECT 1
                    FROM internal.chat_conversations
                    WHERE conversation_type = 'Direct'
                    GROUP BY direct_first_employee_id, direct_second_employee_id
                    HAVING count(*) > 1) THEN
                    RAISE EXCEPTION 'AddChatMemberArchive aborted: duplicate direct conversations exist for the same employee pair (one archived, one active). Merge or resolve them, then re-run.';
                END IF;
            END $$;
            """);

        migrationBuilder.DropIndex(
            name: "ux_chat_conversations_active_direct_pair",
            schema: "internal",
            table: "chat_conversations");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "archived_at",
            schema: "internal",
            table: "chat_conversation_members",
            type: "timestamp with time zone",
            nullable: true);

        // Expand step (D4): carry the legacy conversation-level archive onto every active
        // member. conversation.archived_at is left in place, unused, until a contract migration.
        migrationBuilder.Sql(
            """
            UPDATE internal.chat_conversation_members AS member
            SET archived_at = conversation.archived_at
            FROM internal.chat_conversations AS conversation
            WHERE member.conversation_id = conversation.id
                AND conversation.archived_at IS NOT NULL
                AND member.left_at IS NULL;
            """);

        migrationBuilder.CreateIndex(
            name: "ux_chat_conversations_direct_pair",
            schema: "internal",
            table: "chat_conversations",
            columns: new[] { "direct_first_employee_id", "direct_second_employee_id" },
            unique: true,
            filter: "\"conversation_type\" = 'Direct'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_chat_conversations_direct_pair",
            schema: "internal",
            table: "chat_conversations");

        migrationBuilder.DropColumn(
            name: "archived_at",
            schema: "internal",
            table: "chat_conversation_members");

        migrationBuilder.CreateIndex(
            name: "ux_chat_conversations_active_direct_pair",
            schema: "internal",
            table: "chat_conversations",
            columns: new[] { "direct_first_employee_id", "direct_second_employee_id" },
            unique: true,
            filter: "\"archived_at\" IS NULL AND \"conversation_type\" = 'Direct'");
    }
}
