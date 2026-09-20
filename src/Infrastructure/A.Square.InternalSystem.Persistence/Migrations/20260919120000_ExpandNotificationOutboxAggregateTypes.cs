using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class ExpandNotificationOutboxAggregateTypes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_notification_outbox_aggregate_type",
            schema: "internal",
            table: "notification_outbox");

        migrationBuilder.AddCheckConstraint(
            name: "ck_notification_outbox_aggregate_type",
            schema: "internal",
            table: "notification_outbox",
            sql: "aggregate_type IN ('CareerApplication', 'ServiceRequest', 'MeetingBooking', 'ChatMessage', 'ChatMembership')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_notification_outbox_aggregate_type",
            schema: "internal",
            table: "notification_outbox");

        migrationBuilder.AddCheckConstraint(
            name: "ck_notification_outbox_aggregate_type",
            schema: "internal",
            table: "notification_outbox",
            sql: "aggregate_type IN ('CareerApplication', 'ServiceRequest', 'MeetingBooking')");
    }
}
