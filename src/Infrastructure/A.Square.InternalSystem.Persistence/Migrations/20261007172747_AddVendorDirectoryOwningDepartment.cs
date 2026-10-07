using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddVendorDirectoryOwningDepartment : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Vendors were Events-only before this migration (D-012); backfill existing rows to the Events
        // department so they keep showing up in that department's directory.
        migrationBuilder.AddColumn<Guid>(
            name: "owning_department_id",
            schema: "internal",
            table: "vendors",
            type: "uuid",
            nullable: false,
            defaultValue: new Guid("10000000-0000-0000-0000-000000000003"));

        migrationBuilder.CreateIndex(
            name: "ix_vendors_owning_department_id_status_display_name",
            schema: "internal",
            table: "vendors",
            columns: new[] { "owning_department_id", "status", "display_name" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_vendors_owning_department_id_status_display_name",
            schema: "internal",
            table: "vendors");

        migrationBuilder.DropColumn(
            name: "owning_department_id",
            schema: "internal",
            table: "vendors");
    }
}
