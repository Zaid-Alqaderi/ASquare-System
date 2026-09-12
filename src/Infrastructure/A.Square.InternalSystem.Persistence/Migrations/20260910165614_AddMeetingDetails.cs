using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddMeetingDetails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "meeting_details",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                calendar_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                summary = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                additional_notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                recorded_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_meeting_details", x => x.id);
                table.CheckConstraint("ck_meeting_details_additional_notes_canonical", "additional_notes IS NULL\nOR (\n  additional_notes = btrim(additional_notes, E' \\t\\n\\r')\n  AND char_length(additional_notes) BETWEEN 1 AND 4000\n)");
                table.CheckConstraint("ck_meeting_details_summary_canonical", "summary IS NULL\nOR (\n  summary = btrim(summary, E' \\t\\n\\r')\n  AND char_length(summary) BETWEEN 1 AND 4000\n)");
                table.CheckConstraint("ck_meeting_details_updated_at_order", "updated_at >= created_at");
                table.ForeignKey(
                    name: "fk_meeting_details_calendar_entry",
                    column: x => x.calendar_entry_id,
                    principalSchema: "internal",
                    principalTable: "calendar_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_meeting_details_recorded_by_employee",
                    column: x => x.recorded_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "meeting_action_items",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                meeting_details_id = table.Column<Guid>(type: "uuid", nullable: false),
                description = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                owner_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                due_date = table.Column<DateOnly>(type: "date", nullable: true),
                display_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_meeting_action_items", x => x.id);
                table.CheckConstraint("ck_meeting_action_items_description_canonical", "description = btrim(description, E' \\t\\n\\r')\nAND char_length(description) BETWEEN 1 AND 2000");
                table.CheckConstraint("ck_meeting_action_items_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_meeting_action_items_removed_at_order", "removed_at IS NULL OR removed_at >= created_at");
                table.ForeignKey(
                    name: "fk_meeting_action_items_meeting_details",
                    column: x => x.meeting_details_id,
                    principalSchema: "internal",
                    principalTable: "meeting_details",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_meeting_action_items_owner_employee",
                    column: x => x.owner_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "meeting_decisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                meeting_details_id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_meeting_decisions", x => x.id);
                table.CheckConstraint("ck_meeting_decisions_content_canonical", "content = btrim(content, E' \\t\\n\\r')\nAND char_length(content) BETWEEN 1 AND 2000");
                table.CheckConstraint("ck_meeting_decisions_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_meeting_decisions_removed_at_order", "removed_at IS NULL OR removed_at >= created_at");
                table.ForeignKey(
                    name: "fk_meeting_decisions_meeting_details",
                    column: x => x.meeting_details_id,
                    principalSchema: "internal",
                    principalTable: "meeting_details",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "meeting_discussion_points",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                meeting_details_id = table.Column<Guid>(type: "uuid", nullable: false),
                content = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_meeting_discussion_points", x => x.id);
                table.CheckConstraint("ck_meeting_discussion_points_content_canonical", "content = btrim(content, E' \\t\\n\\r')\nAND char_length(content) BETWEEN 1 AND 2000");
                table.CheckConstraint("ck_meeting_discussion_points_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_meeting_discussion_points_removed_at_order", "removed_at IS NULL OR removed_at >= created_at");
                table.ForeignKey(
                    name: "fk_meeting_discussion_points_meeting_details",
                    column: x => x.meeting_details_id,
                    principalSchema: "internal",
                    principalTable: "meeting_details",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ux_meeting_action_items_active_order",
            schema: "internal",
            table: "meeting_action_items",
            columns: new[] { "meeting_details_id", "display_order" },
            unique: true,
            filter: "removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_meeting_decisions_active_order",
            schema: "internal",
            table: "meeting_decisions",
            columns: new[] { "meeting_details_id", "display_order" },
            unique: true,
            filter: "removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "uq_meeting_details_calendar_entry_id",
            schema: "internal",
            table: "meeting_details",
            column: "calendar_entry_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_meeting_discussion_points_active_order",
            schema: "internal",
            table: "meeting_discussion_points",
            columns: new[] { "meeting_details_id", "display_order" },
            unique: true,
            filter: "removed_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "meeting_action_items",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "meeting_decisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "meeting_discussion_points",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "meeting_details",
            schema: "internal");
    }
}
