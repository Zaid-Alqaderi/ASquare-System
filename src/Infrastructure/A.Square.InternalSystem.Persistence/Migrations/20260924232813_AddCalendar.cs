using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddCalendar : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "calendar_entries",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                entry_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                project_scope = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                department_id = table.Column<Guid>(type: "uuid", nullable: true),
                client_name_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                is_all_day = table.Column<bool>(type: "boolean", nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: true),
                end_date = table.Column<DateOnly>(type: "date", nullable: true),
                starts_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                ends_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                time_zone_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                location_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                location_text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                online_meeting_url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                created_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                cancelled_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                archived_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_calendar_entries", x => x.id);
                table.CheckConstraint("ck_calendar_entries_all_day_xor_timed", "(\n  is_all_day IS NOT NULL\n  AND is_all_day = true\n  AND start_date IS NOT NULL\n  AND end_date IS NOT NULL\n  AND starts_at IS NULL\n  AND ends_at IS NULL\n  AND time_zone_id IS NULL\n)\nOR\n(\n  is_all_day IS NOT NULL\n  AND is_all_day = false\n  AND entry_type IS DISTINCT FROM 'Project'\n  AND start_date IS NULL\n  AND end_date IS NULL\n  AND starts_at IS NOT NULL\n  AND ends_at IS NOT NULL\n  AND time_zone_id IS NOT NULL\n  AND time_zone_id = btrim(time_zone_id, E' \\t\\n\\r')\n  AND char_length(time_zone_id) BETWEEN 1 AND 64\n)");
                table.CheckConstraint("ck_calendar_entries_archive_pair", "(\n  archived_by_employee_id IS NULL\n  AND archived_at IS NULL\n)\nOR\n(\n  archived_by_employee_id IS NOT NULL\n  AND archived_at IS NOT NULL\n)");
                table.CheckConstraint("ck_calendar_entries_cancel_pair", "(\n  cancelled_by_employee_id IS NULL\n  AND cancelled_at IS NULL\n)\nOR\n(\n  cancelled_by_employee_id IS NOT NULL\n  AND cancelled_at IS NOT NULL\n)");
                table.CheckConstraint("ck_calendar_entries_client_name_canonical", "client_name_snapshot IS NULL\nOR\n(\n  client_name_snapshot = btrim(client_name_snapshot, E' \\t\\n\\r')\n  AND char_length(client_name_snapshot) BETWEEN 1 AND 200\n)");
                table.CheckConstraint("ck_calendar_entries_client_snapshot", "(\n  entry_type = 'ClientMeeting'\n  AND client_name_snapshot IS NOT NULL\n  AND client_name_snapshot = btrim(client_name_snapshot, E' \\t\\n\\r')\n  AND char_length(client_name_snapshot) BETWEEN 1 AND 200\n)\nOR\n(\n  entry_type IS DISTINCT FROM 'ClientMeeting'\n  AND client_name_snapshot IS NULL\n)");
                table.CheckConstraint("ck_calendar_entries_date_order", "start_date IS NULL\nOR end_date IS NULL\nOR end_date >= start_date");
                table.CheckConstraint("ck_calendar_entries_department_rules", "(\n  entry_type = 'DepartmentMeeting'\n  AND department_id IS NOT NULL\n)\nOR\n(\n  entry_type = 'EventDate'\n  AND department_id IS NOT NULL\n  AND department_id = '10000000-0000-0000-0000-000000000003'::uuid\n)\nOR\n(\n  entry_type = 'Project'\n  AND project_scope = 'Department'\n  AND department_id IS NOT NULL\n)\nOR\n(\n  entry_type = 'Project'\n  AND project_scope = 'CompanyWide'\n  AND department_id IS NULL\n)\nOR\n(\n  entry_type = 'ClientMeeting'\n  AND department_id IS NULL\n)\nOR\n(\n  entry_type = 'OnSiteMeeting'\n  AND department_id IS NULL\n)");
                table.CheckConstraint("ck_calendar_entries_description_canonical", "description IS NULL\nOR\n(\n  description = btrim(description, E' \\t\\n\\r')\n  AND char_length(description) BETWEEN 1 AND 4000\n)");
                table.CheckConstraint("ck_calendar_entries_entry_type", "entry_type IS NOT NULL\nAND entry_type IN (\n  'DepartmentMeeting',\n  'EventDate',\n  'Project',\n  'ClientMeeting',\n  'OnSiteMeeting'\n)");
                table.CheckConstraint("ck_calendar_entries_location_fields", "(\n  location_type = 'Physical'\n  AND location_text IS NOT NULL\n  AND location_text = btrim(location_text, E' \\t\\n\\r')\n  AND char_length(location_text) BETWEEN 1 AND 500\n  AND online_meeting_url IS NULL\n)\nOR\n(\n  location_type = 'Online'\n  AND online_meeting_url IS NOT NULL\n  AND online_meeting_url = btrim(online_meeting_url, E' \\t\\n\\r')\n  AND char_length(online_meeting_url) BETWEEN 1 AND 2000\n  AND location_text IS NULL\n)\nOR\n(\n  location_type = 'Hybrid'\n  AND location_text IS NOT NULL\n  AND location_text = btrim(location_text, E' \\t\\n\\r')\n  AND char_length(location_text) BETWEEN 1 AND 500\n  AND online_meeting_url IS NOT NULL\n  AND online_meeting_url = btrim(online_meeting_url, E' \\t\\n\\r')\n  AND char_length(online_meeting_url) BETWEEN 1 AND 2000\n)\nOR\n(\n  location_type = 'Unspecified'\n  AND location_text IS NULL\n  AND online_meeting_url IS NULL\n)");
                table.CheckConstraint("ck_calendar_entries_location_text_canonical", "location_text IS NULL\nOR\n(\n  location_text = btrim(location_text, E' \\t\\n\\r')\n  AND char_length(location_text) BETWEEN 1 AND 500\n)");
                table.CheckConstraint("ck_calendar_entries_location_type", "location_type IS NOT NULL\nAND location_type IN ('Physical', 'Online', 'Hybrid', 'Unspecified')");
                table.CheckConstraint("ck_calendar_entries_online_url_canonical", "online_meeting_url IS NULL\nOR\n(\n  online_meeting_url = btrim(online_meeting_url, E' \\t\\n\\r')\n  AND char_length(online_meeting_url) BETWEEN 1 AND 2000\n)");
                table.CheckConstraint("ck_calendar_entries_project_forced_shape", "entry_type IS DISTINCT FROM 'Project'\nOR\n(\n  entry_type = 'Project'\n  AND is_all_day IS NOT NULL\n  AND is_all_day = true\n  AND start_date IS NOT NULL\n  AND end_date IS NOT NULL\n  AND starts_at IS NULL\n  AND ends_at IS NULL\n  AND time_zone_id IS NULL\n  AND location_type = 'Unspecified'\n  AND location_text IS NULL\n  AND online_meeting_url IS NULL\n  AND client_name_snapshot IS NULL\n)");
                table.CheckConstraint("ck_calendar_entries_project_scope", "(\n  entry_type = 'Project'\n  AND project_scope IS NOT NULL\n  AND project_scope IN ('Department', 'CompanyWide')\n)\nOR\n(\n  entry_type IS DISTINCT FROM 'Project'\n  AND project_scope IS NULL\n)");
                table.CheckConstraint("ck_calendar_entries_status", "status IS NOT NULL\nAND status IN ('Scheduled', 'Cancelled', 'Archived')");
                table.CheckConstraint("ck_calendar_entries_status_attribution", "(\n  status = 'Scheduled'\n  AND cancelled_by_employee_id IS NULL\n  AND cancelled_at IS NULL\n  AND archived_by_employee_id IS NULL\n  AND archived_at IS NULL\n)\nOR\n(\n  status = 'Cancelled'\n  AND cancelled_by_employee_id IS NOT NULL\n  AND cancelled_at IS NOT NULL\n  AND archived_by_employee_id IS NULL\n  AND archived_at IS NULL\n)\nOR\n(\n  status = 'Archived'\n  AND archived_by_employee_id IS NOT NULL\n  AND archived_at IS NOT NULL\n  AND (\n    (\n      cancelled_by_employee_id IS NULL\n      AND cancelled_at IS NULL\n    )\n    OR\n    (\n      cancelled_by_employee_id IS NOT NULL\n      AND cancelled_at IS NOT NULL\n    )\n  )\n)");
                table.CheckConstraint("ck_calendar_entries_time_order", "starts_at IS NULL\nOR ends_at IS NULL\nOR ends_at > starts_at");
                table.CheckConstraint("ck_calendar_entries_time_zone_canonical", "time_zone_id IS NULL\nOR\n(\n  time_zone_id = btrim(time_zone_id, E' \\t\\n\\r')\n  AND char_length(time_zone_id) BETWEEN 1 AND 64\n)");
                table.CheckConstraint("ck_calendar_entries_timestamp_chronology", "created_at IS NOT NULL\nAND updated_at IS NOT NULL\nAND updated_at >= created_at\nAND (\n  cancelled_at IS NULL\n  OR cancelled_at >= created_at\n)\nAND (\n  archived_at IS NULL\n  OR archived_at >= created_at\n)\nAND (\n  cancelled_at IS NULL\n  OR archived_at IS NULL\n  OR archived_at >= cancelled_at\n)\nAND (\n  cancelled_at IS NULL\n  OR updated_at >= cancelled_at\n)\nAND (\n  archived_at IS NULL\n  OR updated_at >= archived_at\n)");
                table.CheckConstraint("ck_calendar_entries_title_canonical", "title IS NOT NULL\nAND title = btrim(title, E' \\t\\n\\r')\nAND char_length(title) BETWEEN 1 AND 200");
                table.ForeignKey(
                    name: "fk_calendar_entries_archived_by",
                    column: x => x.archived_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_calendar_entries_cancelled_by",
                    column: x => x.cancelled_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_calendar_entries_created_by",
                    column: x => x.created_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_calendar_entries_department",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "calendar_entry_participants",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                calendar_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                participant_role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                added_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                added_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_calendar_entry_participants", x => x.id);
                table.CheckConstraint("ck_calendar_entry_participants_removal_chronology", "removed_at IS NULL\nOR\n(\n  removed_at IS NOT NULL\n  AND added_at IS NOT NULL\n  AND removed_at >= added_at\n)");
                table.CheckConstraint("ck_calendar_entry_participants_role", "participant_role IS NOT NULL\nAND participant_role IN ('Organizer', 'Attendee')");
                table.ForeignKey(
                    name: "fk_calendar_entry_participants_added_by",
                    column: x => x.added_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_calendar_entry_participants_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_calendar_entry_participants_entry",
                    column: x => x.calendar_entry_id,
                    principalSchema: "internal",
                    principalTable: "calendar_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "calendar_external_participants",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                calendar_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                organization_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_calendar_external_participants", x => x.id);
                table.CheckConstraint("ck_calendar_external_participants_display_name_canonical", "display_name IS NOT NULL\nAND display_name = btrim(display_name, E' \\t\\n\\r')\nAND char_length(display_name) BETWEEN 1 AND 200");
                table.CheckConstraint("ck_calendar_external_participants_email_canonical", "email IS NULL\nOR\n(\n  email = btrim(email, E' \\t\\n\\r')\n  AND char_length(email) BETWEEN 1 AND 320\n  AND email = lower(email)\n)");
                table.CheckConstraint("ck_calendar_external_participants_organization_canonical", "organization_name IS NULL\nOR\n(\n  organization_name = btrim(organization_name, E' \\t\\n\\r')\n  AND char_length(organization_name) BETWEEN 1 AND 200\n)");
                table.CheckConstraint("ck_calendar_external_participants_removal_chronology", "removed_at IS NULL\nOR\n(\n  removed_at IS NOT NULL\n  AND created_at IS NOT NULL\n  AND removed_at >= created_at\n)");
                table.ForeignKey(
                    name: "fk_calendar_external_participants_entry",
                    column: x => x.calendar_entry_id,
                    principalSchema: "internal",
                    principalTable: "calendar_entries",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_calendar_entries_all_day_range",
            schema: "internal",
            table: "calendar_entries",
            columns: new[] { "start_date", "end_date" },
            filter: "is_all_day = true");

        migrationBuilder.CreateIndex(
            name: "ix_calendar_entries_creator_client",
            schema: "internal",
            table: "calendar_entries",
            column: "created_by_employee_id",
            filter: "entry_type = 'ClientMeeting'");

        migrationBuilder.CreateIndex(
            name: "ix_calendar_entries_department_all_day",
            schema: "internal",
            table: "calendar_entries",
            columns: new[] { "department_id", "start_date", "end_date" },
            filter: "department_id IS NOT NULL AND is_all_day = true");

        migrationBuilder.CreateIndex(
            name: "ix_calendar_entries_department_timed",
            schema: "internal",
            table: "calendar_entries",
            columns: new[] { "department_id", "starts_at", "ends_at" },
            filter: "department_id IS NOT NULL AND is_all_day = false");

        migrationBuilder.CreateIndex(
            name: "ix_calendar_entries_project_scope",
            schema: "internal",
            table: "calendar_entries",
            columns: new[] { "project_scope", "department_id", "status" },
            filter: "entry_type = 'Project'");

        migrationBuilder.CreateIndex(
            name: "ix_calendar_entries_timed_range",
            schema: "internal",
            table: "calendar_entries",
            columns: new[] { "starts_at", "ends_at" },
            filter: "is_all_day = false");

        migrationBuilder.CreateIndex(
            name: "ix_calendar_entries_visibility_type_status",
            schema: "internal",
            table: "calendar_entries",
            columns: new[] { "entry_type", "status", "id" });

        migrationBuilder.CreateIndex(
            name: "ux_calendar_entry_participants_active_pair",
            schema: "internal",
            table: "calendar_entry_participants",
            columns: new[] { "calendar_entry_id", "employee_id" },
            unique: true,
            filter: "removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_calendar_external_participants_active",
            schema: "internal",
            table: "calendar_external_participants",
            column: "calendar_entry_id",
            filter: "removed_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "calendar_entry_participants",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "calendar_external_participants",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "calendar_entries",
            schema: "internal");
    }
}
