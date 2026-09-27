using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;
/// <inheritdoc />
public partial class AddChatConversationSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "description",
            schema: "internal",
            table: "chat_conversations",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "picture_updated_at",
            schema: "internal",
            table: "chat_conversations",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "group_nickname",
            schema: "internal",
            table: "chat_conversation_members",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "last_delivered_sequence",
            schema: "internal",
            table: "chat_conversation_members",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "muted_at",
            schema: "internal",
            table: "chat_conversation_members",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "partner_nickname",
            schema: "internal",
            table: "chat_conversation_members",
            type: "character varying(60)",
            maxLength: 60,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "chat_conversation_pictures",
            schema: "internal",
            columns: table => new
            {
                conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                content_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                content = table.Column<byte[]>(type: "bytea", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_chat_conversation_pictures", x => x.conversation_id);
                table.ForeignKey(
                    name: "fk_chat_conversation_pictures_conversation",
                    column: x => x.conversation_id,
                    principalSchema: "internal",
                    principalTable: "chat_conversations",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_chat_conversation_pictures_employee",
                    column: x => x.updated_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_chat_conversation_pictures_updated_by_employee_id",
            schema: "internal",
            table: "chat_conversation_pictures",
            column: "updated_by_employee_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "chat_conversation_pictures",
            schema: "internal");

        migrationBuilder.DropColumn(
            name: "description",
            schema: "internal",
            table: "chat_conversations");

        migrationBuilder.DropColumn(
            name: "picture_updated_at",
            schema: "internal",
            table: "chat_conversations");

        migrationBuilder.DropColumn(
            name: "group_nickname",
            schema: "internal",
            table: "chat_conversation_members");

        migrationBuilder.DropColumn(
            name: "last_delivered_sequence",
            schema: "internal",
            table: "chat_conversation_members");

        migrationBuilder.DropColumn(
            name: "muted_at",
            schema: "internal",
            table: "chat_conversation_members");

        migrationBuilder.DropColumn(
            name: "partner_nickname",
            schema: "internal",
            table: "chat_conversation_members");
    }
}
