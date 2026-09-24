using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddNotificationOutboxClaimedAt : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "claimed_at",
            schema: "internal",
            table: "notification_outbox",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "claimed_at",
            schema: "internal",
            table: "notification_outbox");
    }
}
