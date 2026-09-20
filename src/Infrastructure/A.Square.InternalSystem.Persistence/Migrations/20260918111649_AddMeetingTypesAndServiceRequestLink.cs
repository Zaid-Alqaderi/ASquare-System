using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddMeetingTypesAndServiceRequestLink : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "meeting_types",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_meeting_types", x => x.id);
            });

        migrationBuilder.InsertData(
            schema: "internal",
            table: "meeting_types",
            columns: new[] { "id", "code", "created_at", "is_active", "name" },
            values: new object[,]
            {
                { new Guid("a1000001-0000-4000-8000-000000000001"), "general", new DateTimeOffset(new DateTime(2026, 9, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "General" },
                { new Guid("a1000001-0000-4000-8000-000000000002"), "project", new DateTimeOffset(new DateTime(2026, 9, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "Project" },
                { new Guid("a1000001-0000-4000-8000-000000000003"), "partnership", new DateTimeOffset(new DateTime(2026, 9, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "Partnership" },
                { new Guid("a1000001-0000-4000-8000-000000000004"), "service", new DateTimeOffset(new DateTime(2026, 9, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "Service" }
            });

        migrationBuilder.CreateIndex(
            name: "ux_meeting_types_code",
            schema: "internal",
            table: "meeting_types",
            column: "code",
            unique: true);

        migrationBuilder.AddColumn<Guid>(
            name: "meeting_type_id",
            schema: "internal",
            table: "meeting_bookings",
            type: "uuid",
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE internal.meeting_bookings AS booking
            SET meeting_type_id = meeting_type.id
            FROM internal.meeting_types AS meeting_type
            WHERE booking.meeting_type = meeting_type.code;
            """);

        migrationBuilder.Sql(
            """
            DO $$
            BEGIN
                IF EXISTS (
                    SELECT 1
                    FROM internal.meeting_bookings
                    WHERE meeting_type_id IS NULL)
                THEN
                    RAISE EXCEPTION 'Unable to backfill meeting_bookings.meeting_type_id from meeting_type.';
                END IF;
            END $$;
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "meeting_type_id",
            schema: "internal",
            table: "meeting_bookings",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.DropCheckConstraint(
            name: "ck_meeting_bookings_meeting_type",
            schema: "internal",
            table: "meeting_bookings");

        migrationBuilder.DropColumn(
            name: "meeting_type",
            schema: "internal",
            table: "meeting_bookings");

        migrationBuilder.AddColumn<Guid>(
            name: "service_request_id",
            schema: "internal",
            table: "meeting_bookings",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_meeting_bookings_meeting_type_id",
            schema: "internal",
            table: "meeting_bookings",
            column: "meeting_type_id");

        migrationBuilder.CreateIndex(
            name: "ux_meeting_bookings_service_request_id",
            schema: "internal",
            table: "meeting_bookings",
            column: "service_request_id",
            unique: true,
            filter: "service_request_id IS NOT NULL");

        migrationBuilder.AddForeignKey(
            name: "FK_meeting_bookings_meeting_types_meeting_type_id",
            schema: "internal",
            table: "meeting_bookings",
            column: "meeting_type_id",
            principalSchema: "internal",
            principalTable: "meeting_types",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_meeting_bookings_service_requests_service_request_id",
            schema: "internal",
            table: "meeting_bookings",
            column: "service_request_id",
            principalSchema: "internal",
            principalTable: "service_requests",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_meeting_bookings_meeting_types_meeting_type_id",
            schema: "internal",
            table: "meeting_bookings");

        migrationBuilder.DropForeignKey(
            name: "FK_meeting_bookings_service_requests_service_request_id",
            schema: "internal",
            table: "meeting_bookings");

        migrationBuilder.DropIndex(
            name: "ix_meeting_bookings_meeting_type_id",
            schema: "internal",
            table: "meeting_bookings");

        migrationBuilder.DropIndex(
            name: "ux_meeting_bookings_service_request_id",
            schema: "internal",
            table: "meeting_bookings");

        migrationBuilder.DropColumn(
            name: "service_request_id",
            schema: "internal",
            table: "meeting_bookings");

        migrationBuilder.AddColumn<string>(
            name: "meeting_type",
            schema: "internal",
            table: "meeting_bookings",
            type: "character varying(20)",
            maxLength: 20,
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE internal.meeting_bookings AS booking
            SET meeting_type = meeting_type.code
            FROM internal.meeting_types AS meeting_type
            WHERE booking.meeting_type_id = meeting_type.id
              AND meeting_type.code IN ('general', 'project', 'partnership');
            """);

        migrationBuilder.Sql(
            """
            DELETE FROM internal.meeting_bookings
            WHERE meeting_type IS NULL;
            """);

        migrationBuilder.AlterColumn<string>(
            name: "meeting_type",
            schema: "internal",
            table: "meeting_bookings",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(20)",
            oldMaxLength: 20,
            oldNullable: true);

        migrationBuilder.DropColumn(
            name: "meeting_type_id",
            schema: "internal",
            table: "meeting_bookings");

        migrationBuilder.DropTable(
            name: "meeting_types",
            schema: "internal");

        migrationBuilder.AddCheckConstraint(
            name: "ck_meeting_bookings_meeting_type",
            schema: "internal",
            table: "meeting_bookings",
            sql: "meeting_type IN ('general', 'project', 'partnership')");
    }
}
