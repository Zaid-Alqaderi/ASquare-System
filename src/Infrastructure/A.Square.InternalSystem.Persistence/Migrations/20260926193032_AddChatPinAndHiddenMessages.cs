using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;
/// <inheritdoc />
public partial class AddChatPinAndHiddenMessages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "pinned_at",
            schema: "internal",
            table: "chat_messages",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "pinned_by_employee_id",
            schema: "internal",
            table: "chat_messages",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "chat_message_hidden",
            schema: "internal",
            columns: table => new
            {
                message_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                hidden_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_chat_message_hidden", x => new { x.message_id, x.employee_id });
                table.ForeignKey(
                    name: "fk_chat_message_hidden_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_chat_message_hidden_message",
                    column: x => x.message_id,
                    principalSchema: "internal",
                    principalTable: "chat_messages",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_chat_message_hidden_employee",
            schema: "internal",
            table: "chat_message_hidden",
            column: "employee_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "chat_message_hidden",
            schema: "internal");

        migrationBuilder.DropColumn(
            name: "pinned_at",
            schema: "internal",
            table: "chat_messages");

        migrationBuilder.DropColumn(
            name: "pinned_by_employee_id",
            schema: "internal",
            table: "chat_messages");
    }
}
