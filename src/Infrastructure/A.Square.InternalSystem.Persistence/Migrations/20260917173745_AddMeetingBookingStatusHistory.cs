using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddMeetingBookingStatusHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "meeting_booking_status_history",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                meeting_booking_id = table.Column<Guid>(type: "uuid", nullable: false),
                previous_business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                new_business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                reviewer_subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                reviewer_display_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                reason = table.Column<string>(type: "text", nullable: true),
                correlation_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_meeting_booking_status_history", x => x.id);
                table.CheckConstraint("ck_meeting_booking_status_history_new_business_status", "new_business_status IN ('Submitted', 'Confirmed', 'Rescheduled', 'Cancelled', 'Completed')");
                table.CheckConstraint("ck_meeting_booking_status_history_previous_business_status", "previous_business_status IS NULL OR previous_business_status IN ('Submitted', 'Confirmed', 'Rescheduled', 'Cancelled', 'Completed')");
                table.ForeignKey(
                    name: "FK_meeting_booking_status_history_meeting_bookings_meeting_boo~",
                    column: x => x.meeting_booking_id,
                    principalSchema: "internal",
                    principalTable: "meeting_bookings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_meeting_booking_status_history_meeting_booking_id",
            schema: "internal",
            table: "meeting_booking_status_history",
            column: "meeting_booking_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "meeting_booking_status_history",
            schema: "internal");
    }
}
