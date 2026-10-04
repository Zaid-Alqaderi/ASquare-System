using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddCareersManagementPermission : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.InsertData(
            schema: "internal",
            table: "permissions",
            columns: new[] { "code", "description", "display_name", "module" },
            values: new object[] { "Careers.ManageAll", "Create and manage career opportunities for any department.", "Manage all careers", "Careers" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DeleteData(
            schema: "internal",
            table: "permissions",
            keyColumn: "code",
            keyValue: "Careers.ManageAll");
    }
}
