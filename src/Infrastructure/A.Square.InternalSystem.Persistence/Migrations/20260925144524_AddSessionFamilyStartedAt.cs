using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddSessionFamilyStartedAt : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Added nullable, backfilled, then made required: a NOT NULL column with a fixed default would stamp existing
        // rows with a placeholder instant. A pre-existing row's own CreatedAt is the best available family start.
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "family_started_at",
            schema: "internal",
            table: "identity_employee_sessions",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.Sql("UPDATE internal.identity_employee_sessions SET family_started_at = created_at;");

        migrationBuilder.AlterColumn<DateTimeOffset>(
            name: "family_started_at",
            schema: "internal",
            table: "identity_employee_sessions",
            type: "timestamp with time zone",
            nullable: false,
            oldClrType: typeof(DateTimeOffset),
            oldType: "timestamp with time zone",
            oldNullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "family_started_at",
            schema: "internal",
            table: "identity_employee_sessions");
    }
}
