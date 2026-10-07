using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddEmployeeStrikeRemoval : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "removal_reason",
            schema: "internal",
            table: "employee_strikes",
            type: "character varying(1000)",
            maxLength: 1000,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "removed_at",
            schema: "internal",
            table: "employee_strikes",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "removed_by_employee_id",
            schema: "internal",
            table: "employee_strikes",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_employee_strikes_removed_by_employee_id",
            schema: "internal",
            table: "employee_strikes",
            column: "removed_by_employee_id");

        migrationBuilder.AddCheckConstraint(
            name: "ck_employee_strikes_removal",
            schema: "internal",
            table: "employee_strikes",
            sql: "(removed_at IS NULL AND removed_by_employee_id IS NULL AND removal_reason IS NULL) OR (removed_at IS NOT NULL AND removed_by_employee_id IS NOT NULL AND removal_reason IS NOT NULL)");

        migrationBuilder.AddForeignKey(
            name: "fk_employee_strikes_removed_by_employee",
            schema: "internal",
            table: "employee_strikes",
            column: "removed_by_employee_id",
            principalSchema: "internal",
            principalTable: "employees",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_employee_strikes_removed_by_employee",
            schema: "internal",
            table: "employee_strikes");

        migrationBuilder.DropIndex(
            name: "ix_employee_strikes_removed_by_employee_id",
            schema: "internal",
            table: "employee_strikes");

        migrationBuilder.DropCheckConstraint(
            name: "ck_employee_strikes_removal",
            schema: "internal",
            table: "employee_strikes");

        migrationBuilder.DropColumn(
            name: "removal_reason",
            schema: "internal",
            table: "employee_strikes");

        migrationBuilder.DropColumn(
            name: "removed_at",
            schema: "internal",
            table: "employee_strikes");

        migrationBuilder.DropColumn(
            name: "removed_by_employee_id",
            schema: "internal",
            table: "employee_strikes");
    }
}
