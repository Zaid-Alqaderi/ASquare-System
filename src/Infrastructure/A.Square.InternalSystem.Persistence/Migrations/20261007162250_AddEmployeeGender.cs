using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddEmployeeGender : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "gender",
            schema: "internal",
            table: "employees",
            type: "character varying(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_employees_gender",
            schema: "internal",
            table: "employees",
            sql: "gender IS NULL OR gender IN ('Female', 'Male')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_employees_gender",
            schema: "internal",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "gender",
            schema: "internal",
            table: "employees");
    }
}
