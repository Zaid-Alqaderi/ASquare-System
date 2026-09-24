using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddProfiles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "employee_profiles",
            schema: "internal",
            columns: table => new
            {
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                professional_biography = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                work_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_profiles", x => x.employee_id);
                table.CheckConstraint("ck_employee_profiles_biography_canonical", "professional_biography IS NULL OR (professional_biography = btrim(professional_biography, E' \\t\\n\\r') AND char_length(professional_biography) BETWEEN 1 AND 2000)");
                table.CheckConstraint("ck_employee_profiles_work_phone", "work_phone IS NULL\nOR (\n  work_phone = btrim(work_phone, E' \\t\\n\\r')\n  AND char_length(work_phone) BETWEEN 1 AND 32\n  AND work_phone ~ '^\\+?[0-9 ()-]+$'\n  AND (position('+' in work_phone) = 0 OR position('+' in work_phone) = 1)\n  AND position('+' in substr(work_phone, 2)) = 0\n  AND char_length(regexp_replace(work_phone, '[^0-9]', '', 'g')) BETWEEN 7 AND 15\n)");
                table.ForeignKey(
                    name: "fk_employee_profiles_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        // Hand-added (D-033): give every employee that already exists a profile row.
        migrationBuilder.Sql(
            """
            INSERT INTO internal.employee_profiles (employee_id, professional_biography, work_phone, created_at, updated_at, row_version)
            SELECT e.id, NULL, NULL, timezone('utc', now()), timezone('utc', now()), gen_random_uuid()
            FROM internal.employees e
            WHERE NOT EXISTS (
                SELECT 1
                FROM internal.employee_profiles p
                WHERE p.employee_id = e.id);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "employee_profiles",
            schema: "internal");
    }
}
