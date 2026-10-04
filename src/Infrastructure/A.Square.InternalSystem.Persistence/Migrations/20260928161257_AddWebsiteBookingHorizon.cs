using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddWebsiteBookingHorizon : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "booking_horizon_days",
            schema: "internal",
            table: "website_settings",
            type: "integer",
            nullable: false,
            defaultValue: 7);

        migrationBuilder.UpdateData(
            schema: "internal",
            table: "website_settings",
            keyColumn: "id",
            keyValue: new Guid("5a1b0e0c-7d2e-4c11-9a51-3f6d2b7c1001"),
            column: "booking_horizon_days",
            value: 7);

        migrationBuilder.AddCheckConstraint(
            name: "ck_website_settings_booking_horizon_days",
            schema: "internal",
            table: "website_settings",
            sql: "booking_horizon_days BETWEEN 1 AND 90");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_website_settings_booking_horizon_days",
            schema: "internal",
            table: "website_settings");

        migrationBuilder.DropColumn(
            name: "booking_horizon_days",
            schema: "internal",
            table: "website_settings");
    }
}
