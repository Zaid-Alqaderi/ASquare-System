using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddEmployeeStrikes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_employment_change_sets_operation_type",
            schema: "internal",
            table: "employment_change_sets");

        migrationBuilder.CreateTable(
            name: "employee_strikes",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                issued_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_strikes", x => x.id);
                table.ForeignKey(
                    name: "fk_employee_strikes_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_strikes_issued_by_employee",
                    column: x => x.issued_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddCheckConstraint(
            name: "ck_employment_change_sets_operation_type",
            schema: "internal",
            table: "employment_change_sets",
            sql: "operation_type IN ('Hire', 'Activate', 'Deactivate', 'Reactivate', 'Promote', 'Transfer', 'RevokeDepartment', 'AssignRole', 'RevokeRole', 'CommitteeChange', 'UpdateEmployee', 'CeoHandover', 'Strike')");

        migrationBuilder.CreateIndex(
            name: "ix_employee_strikes_employee_id",
            schema: "internal",
            table: "employee_strikes",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_employee_strikes_issued_by_employee_id",
            schema: "internal",
            table: "employee_strikes",
            column: "issued_by_employee_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "employee_strikes",
            schema: "internal");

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
}
