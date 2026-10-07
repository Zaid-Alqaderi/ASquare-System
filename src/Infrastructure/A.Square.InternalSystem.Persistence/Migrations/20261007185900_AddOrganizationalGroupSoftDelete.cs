using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddOrganizationalGroupSoftDelete : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "deleted_at",
                schema: "internal",
                table: "organizational_groups",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "deleted_by_employee_id",
                schema: "internal",
                table: "organizational_groups",
                type: "uuid",
                nullable: true);

            migrationBuilder.UpdateData(
                schema: "internal",
                table: "organizational_groups",
                keyColumn: "id",
                keyValue: new Guid("30000000-0000-0000-0000-000000000001"),
                columns: new[] { "deleted_at", "deleted_by_employee_id" },
                values: new object[] { null, null });

            migrationBuilder.CreateIndex(
                name: "ix_organizational_groups_deleted_by_employee_id",
                schema: "internal",
                table: "organizational_groups",
                column: "deleted_by_employee_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_organizational_groups_deletion",
                schema: "internal",
                table: "organizational_groups",
                sql: "(deleted_at IS NULL AND deleted_by_employee_id IS NULL) OR (deleted_at IS NOT NULL AND deleted_by_employee_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "fk_organizational_groups_deleted_by_employee",
                schema: "internal",
                table: "organizational_groups",
                column: "deleted_by_employee_id",
                principalSchema: "internal",
                principalTable: "employees",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_organizational_groups_deleted_by_employee",
            schema: "internal",
            table: "organizational_groups");

        migrationBuilder.DropIndex(
            name: "ix_organizational_groups_deleted_by_employee_id",
            schema: "internal",
            table: "organizational_groups");

        migrationBuilder.DropCheckConstraint(
            name: "ck_organizational_groups_deletion",
            schema: "internal",
            table: "organizational_groups");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            schema: "internal",
            table: "organizational_groups");

        migrationBuilder.DropColumn(
            name: "deleted_by_employee_id",
            schema: "internal",
            table: "organizational_groups");
    }
}
