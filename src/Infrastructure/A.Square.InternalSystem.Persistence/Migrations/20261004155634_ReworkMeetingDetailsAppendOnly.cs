using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class ReworkMeetingDetailsAppendOnly : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_meeting_details_recorded_by_employee",
            schema: "internal",
            table: "meeting_details");

        migrationBuilder.DropCheckConstraint(
            name: "ck_meeting_details_additional_notes_canonical",
            schema: "internal",
            table: "meeting_details");

        migrationBuilder.DropCheckConstraint(
            name: "ck_meeting_details_summary_canonical",
            schema: "internal",
            table: "meeting_details");

        migrationBuilder.DropColumn(
            name: "additional_notes",
            schema: "internal",
            table: "meeting_details");

        migrationBuilder.DropColumn(
            name: "recorded_by_employee_id",
            schema: "internal",
            table: "meeting_details");

        migrationBuilder.DropColumn(
            name: "summary",
            schema: "internal",
            table: "meeting_details");

        migrationBuilder.AddColumn<Guid>(
            name: "author_employee_id",
            schema: "internal",
            table: "meeting_discussion_points",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<Guid>(
            name: "author_employee_id",
            schema: "internal",
            table: "meeting_decisions",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<Guid>(
            name: "author_employee_id",
            schema: "internal",
            table: "meeting_action_items",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.CreateTable(
            name: "meeting_notes",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                meeting_details_id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                author_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_meeting_notes", x => x.id);
                table.CheckConstraint("ck_meeting_notes_content_canonical", "content = btrim(content, E' \\t\\n\\r')\nAND char_length(content) BETWEEN 1 AND 4000");
                table.CheckConstraint("ck_meeting_notes_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_meeting_notes_removed_at_order", "removed_at IS NULL OR removed_at >= created_at");
                table.ForeignKey(
                    name: "fk_meeting_notes_author_employee",
                    column: x => x.author_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_meeting_notes_meeting_details",
                    column: x => x.meeting_details_id,
                    principalSchema: "internal",
                    principalTable: "meeting_details",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ux_meeting_notes_active_order",
            schema: "internal",
            table: "meeting_notes",
            columns: new[] { "meeting_details_id", "display_order" },
            unique: true,
            filter: "removed_at IS NULL");

        migrationBuilder.AddForeignKey(
            name: "fk_meeting_action_items_author_employee",
            schema: "internal",
            table: "meeting_action_items",
            column: "author_employee_id",
            principalSchema: "internal",
            principalTable: "employees",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_meeting_decisions_author_employee",
            schema: "internal",
            table: "meeting_decisions",
            column: "author_employee_id",
            principalSchema: "internal",
            principalTable: "employees",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_meeting_discussion_points_author_employee",
            schema: "internal",
            table: "meeting_discussion_points",
            column: "author_employee_id",
            principalSchema: "internal",
            principalTable: "employees",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_meeting_action_items_author_employee",
            schema: "internal",
            table: "meeting_action_items");

        migrationBuilder.DropForeignKey(
            name: "fk_meeting_decisions_author_employee",
            schema: "internal",
            table: "meeting_decisions");

        migrationBuilder.DropForeignKey(
            name: "fk_meeting_discussion_points_author_employee",
            schema: "internal",
            table: "meeting_discussion_points");

        migrationBuilder.DropTable(
            name: "meeting_notes",
            schema: "internal");

        migrationBuilder.DropColumn(
            name: "author_employee_id",
            schema: "internal",
            table: "meeting_discussion_points");

        migrationBuilder.DropColumn(
            name: "author_employee_id",
            schema: "internal",
            table: "meeting_decisions");

        migrationBuilder.DropColumn(
            name: "author_employee_id",
            schema: "internal",
            table: "meeting_action_items");

        migrationBuilder.AddColumn<string>(
            name: "additional_notes",
            schema: "internal",
            table: "meeting_details",
            type: "character varying(4000)",
            maxLength: 4000,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "recorded_by_employee_id",
            schema: "internal",
            table: "meeting_details",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

        migrationBuilder.AddColumn<string>(
            name: "summary",
            schema: "internal",
            table: "meeting_details",
            type: "character varying(4000)",
            maxLength: 4000,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_meeting_details_additional_notes_canonical",
            schema: "internal",
            table: "meeting_details",
            sql: "additional_notes IS NULL\nOR (\n  additional_notes = btrim(additional_notes, E' \\t\\n\\r')\n  AND char_length(additional_notes) BETWEEN 1 AND 4000\n)");

        migrationBuilder.AddCheckConstraint(
            name: "ck_meeting_details_summary_canonical",
            schema: "internal",
            table: "meeting_details",
            sql: "summary IS NULL\nOR (\n  summary = btrim(summary, E' \\t\\n\\r')\n  AND char_length(summary) BETWEEN 1 AND 4000\n)");

        migrationBuilder.AddForeignKey(
            name: "fk_meeting_details_recorded_by_employee",
            schema: "internal",
            table: "meeting_details",
            column: "recorded_by_employee_id",
            principalSchema: "internal",
            principalTable: "employees",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }
}
