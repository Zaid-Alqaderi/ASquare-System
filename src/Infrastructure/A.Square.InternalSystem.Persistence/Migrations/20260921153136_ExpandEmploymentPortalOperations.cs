using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class ExpandEmploymentPortalOperations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_employment_change_sets_operation_type",
            schema: "internal",
            table: "employment_change_sets");

        migrationBuilder.AddCheckConstraint(
            name: "ck_employment_change_sets_operation_type",
            schema: "internal",
            table: "employment_change_sets",
            sql: "operation_type IN ('Hire', 'Activate', 'Deactivate', 'Reactivate', 'Promote', 'Transfer', 'RevokeDepartment', 'AssignRole', 'RevokeRole', 'CommitteeChange', 'UpdateEmployee', 'CeoHandover')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_employment_change_sets_operation_type",
            schema: "internal",
            table: "employment_change_sets");

        migrationBuilder.AddCheckConstraint(
            name: "ck_employment_change_sets_operation_type",
            schema: "internal",
            table: "employment_change_sets",
            sql: "operation_type IN ('Hire', 'Activate', 'Deactivate', 'Promote', 'Transfer', 'AssignRole', 'RevokeRole', 'CommitteeChange')");
    }
}
