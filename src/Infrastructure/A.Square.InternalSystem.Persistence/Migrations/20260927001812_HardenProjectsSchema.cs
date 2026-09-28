using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class HardenProjectsSchema : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "removed_at",
            schema: "internal",
            table: "project_members",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_project_members_active",
            schema: "internal",
            table: "project_members",
            columns: new[] { "project_id", "employee_id" },
            filter: "removed_at IS NULL");

        migrationBuilder.AddCheckConstraint(
            name: "ck_chat_conversations_project_group_only",
            schema: "internal",
            table: "chat_conversations",
            sql: "\"project_id\" IS NULL OR \"conversation_type\" = 'Group'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_project_members_active",
            schema: "internal",
            table: "project_members");

        migrationBuilder.DropCheckConstraint(
            name: "ck_chat_conversations_project_group_only",
            schema: "internal",
            table: "chat_conversations");

        migrationBuilder.DropColumn(
            name: "removed_at",
            schema: "internal",
            table: "project_members");
    }
}
