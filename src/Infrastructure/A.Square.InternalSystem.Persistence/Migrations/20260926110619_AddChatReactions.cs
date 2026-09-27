using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;
/// <inheritdoc />
public partial class AddChatReactions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "chat_message_reactions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                message_id = table.Column<Guid>(type: "uuid", nullable: false),
                conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                reaction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_chat_message_reactions", x => x.id);
                table.CheckConstraint("ck_chat_message_reactions_reaction", "\"reaction\" IN ('like', 'love', 'haha', 'wow', 'sad', 'angry')");
                table.ForeignKey(
                    name: "fk_chat_message_reactions_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_chat_message_reactions_message",
                    column: x => x.message_id,
                    principalSchema: "internal",
                    principalTable: "chat_messages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_chat_message_reactions_conversation",
            schema: "internal",
            table: "chat_message_reactions",
            column: "conversation_id");

        migrationBuilder.CreateIndex(
            name: "ix_chat_message_reactions_employee_id",
            schema: "internal",
            table: "chat_message_reactions",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_chat_message_reactions_message_employee",
            schema: "internal",
            table: "chat_message_reactions",
            columns: new[] { "message_id", "employee_id" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "chat_message_reactions",
            schema: "internal");
    }
}
