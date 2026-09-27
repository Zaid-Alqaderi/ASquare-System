using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;
/// <inheritdoc />
public partial class AddChatMentions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "chat_message_mentions",
            schema: "internal",
            columns: table => new
            {
                message_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_chat_message_mentions", x => new { x.message_id, x.employee_id });
                table.ForeignKey(
                    name: "fk_chat_message_mentions_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_chat_message_mentions_message",
                    column: x => x.message_id,
                    principalSchema: "internal",
                    principalTable: "chat_messages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_chat_message_mentions_employee",
            schema: "internal",
            table: "chat_message_mentions",
            column: "employee_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "chat_message_mentions",
            schema: "internal");
    }
}
