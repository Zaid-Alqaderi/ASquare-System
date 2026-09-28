using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddProjectLinkToChatConversations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "project_id",
            schema: "internal",
            table: "chat_conversations",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ux_chat_conversations_project_id",
            schema: "internal",
            table: "chat_conversations",
            column: "project_id",
            unique: true,
            filter: "\"project_id\" IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "fk_chat_conversations_project",
            schema: "internal",
            table: "chat_conversations",
            column: "project_id",
            principalSchema: "internal",
            principalTable: "projects",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_chat_conversations_project",
            schema: "internal",
            table: "chat_conversations");

        migrationBuilder.DropIndex(
            name: "ux_chat_conversations_project_id",
            schema: "internal",
            table: "chat_conversations");

        migrationBuilder.DropColumn(
            name: "project_id",
            schema: "internal",
            table: "chat_conversations");
    }
}
