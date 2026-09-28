using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;
/// <inheritdoc />
public partial class AddWebsiteSettingsAndMeetingSlotGuard : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "website_settings",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                site_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                metadata_description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                cms_version_link = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                allow_submissions = table.Column<bool>(type: "boolean", nullable: false),
                allow_meetings = table.Column<bool>(type: "boolean", nullable: false),
                allow_careers = table.Column<bool>(type: "boolean", nullable: false),
                maintenance_mode = table.Column<bool>(type: "boolean", nullable: false),
                social_links_json = table.Column<string>(type: "jsonb", nullable: false),
                analytics_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                robots_indexing_enabled = table.Column<bool>(type: "boolean", nullable: false),
                logo_url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                favicon_url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                time_zone_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                availability_windows_json = table.Column<string>(type: "jsonb", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_website_settings", x => x.id);
                table.CheckConstraint("ck_website_settings_availability_array", "jsonb_typeof(availability_windows_json) = 'array'");
                table.CheckConstraint("ck_website_settings_singleton", "site_key = 'main'");
                table.CheckConstraint("ck_website_settings_social_links_object", "jsonb_typeof(social_links_json) = 'object'");
            });

        migrationBuilder.InsertData(
            schema: "internal",
            table: "website_settings",
            columns: new[] { "id", "allow_careers", "allow_meetings", "allow_submissions", "analytics_id", "availability_windows_json", "cms_version_link", "created_at", "favicon_url", "logo_url", "maintenance_mode", "metadata_description", "robots_indexing_enabled", "row_version", "site_key", "social_links_json", "time_zone_id", "updated_at" },
            values: new object[] { new Guid("5a1b0e0c-7d2e-4c11-9a51-3f6d2b7c1001"), false, false, false, null, "[{\"dayOfWeek\":1,\"start\":\"09:00\",\"end\":\"17:00\"},{\"dayOfWeek\":2,\"start\":\"09:00\",\"end\":\"17:00\"},{\"dayOfWeek\":3,\"start\":\"09:00\",\"end\":\"17:00\"},{\"dayOfWeek\":4,\"start\":\"09:00\",\"end\":\"17:00\"},{\"dayOfWeek\":5,\"start\":\"09:00\",\"end\":\"17:00\"}]", null, new DateTimeOffset(new DateTime(2026, 9, 27, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, false, null, true, new Guid("5a1b0e0c-7d2e-4c11-9a51-3f6d2b7c1002"), "main", "{}", "Asia/Amman", new DateTimeOffset(new DateTime(2026, 9, 27, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

        migrationBuilder.CreateIndex(
            name: "ux_website_settings_site_key",
            schema: "internal",
            table: "website_settings",
            column: "site_key",
            unique: true);

        // Double-booking guard: two non-cancelled bookings may never overlap in time. The handler checks first for a
        // clean 409; this constraint is what makes two concurrent requests for the same slot safe (the loser fails with
        // 23P01 exclusion_violation). Times are the naive business-zone date/time the booking was made in.
        migrationBuilder.Sql(
            """
            ALTER TABLE internal.meeting_bookings
            ADD CONSTRAINT ex_meeting_bookings_no_overlap
            EXCLUDE USING gist (
                tsrange(
                    (scheduled_date + start_time),
                    (scheduled_date + start_time + make_interval(mins => duration_minutes)),
                    '[)') WITH &&
            ) WHERE (business_status IS DISTINCT FROM 'Cancelled');
            """);

        // The production client the public site's BFF authenticates as. Created with NO credential and no secret: an
        // operator issues the first credential from the Main Website panel (rotate), so nothing secret lives in the repo.
        // Idempotent; the Development seeder finds this row and only adds its dev credential.
        migrationBuilder.Sql(
            """
            INSERT INTO internal.identity_machine_clients (id, client_id, name, status, created_at, updated_at)
            SELECT gen_random_uuid(), 'main-website-api', 'Main Website Express BFF', 'Active', now(), now()
            WHERE NOT EXISTS (
                SELECT 1 FROM internal.identity_machine_clients WHERE client_id = 'main-website-api');
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("ALTER TABLE internal.meeting_bookings DROP CONSTRAINT IF EXISTS ex_meeting_bookings_no_overlap;");
        // The main-website-api machine client row is intentionally kept (records are never hard-deleted).

        migrationBuilder.DropTable(
            name: "website_settings",
            schema: "internal");
    }
}
