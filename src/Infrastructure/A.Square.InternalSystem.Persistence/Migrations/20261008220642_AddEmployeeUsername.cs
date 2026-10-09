using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddEmployeeUsername : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Added nullable first so a populated employees table can be backfilled with a distinct slug per row
        // before the NOT NULL / unique / format constraints are enforced below.
        migrationBuilder.AddColumn<string>(
            name: "username",
            schema: "internal",
            table: "employees",
            type: "character varying(80)",
            maxLength: 80,
            nullable: true);

        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");

        // Approximates EmployeeUsernamePolicy.Slugify in SQL: strip diacritics, lowercase, collapse non
        // [a-z0-9] runs to '-', trim, fall back to 'employee' when empty (e.g. non-Latin-only display names).
        // Collisions (including the 'employee' fallback) are disambiguated with a '-2', '-3', ... suffix,
        // oldest row first. Keep this in sync with EmployeeUsernamePolicy.Slugify if that logic changes.
        migrationBuilder.Sql("""
            WITH base AS (
                SELECT
                    id,
                    created_at,
                    NULLIF(
                        regexp_replace(
                            regexp_replace(lower(unaccent(display_name)), '[^a-z0-9]+', '-', 'g'),
                            '(^-+)|(-+$)',
                            '',
                            'g'
                        ),
                        ''
                    ) AS base_slug
                FROM internal.employees
                WHERE username IS NULL
            ),
            ranked AS (
                SELECT
                    id,
                    COALESCE(base_slug, 'employee') AS base_slug,
                    ROW_NUMBER() OVER (PARTITION BY COALESCE(base_slug, 'employee') ORDER BY created_at, id) AS rn
                FROM base
            )
            UPDATE internal.employees AS e
            SET username = CASE WHEN ranked.rn = 1 THEN ranked.base_slug ELSE ranked.base_slug || '-' || ranked.rn::text END
            FROM ranked
            WHERE e.id = ranked.id;
            """);

        migrationBuilder.AlterColumn<string>(
            name: "username",
            schema: "internal",
            table: "employees",
            type: "character varying(80)",
            maxLength: 80,
            nullable: false,
            oldClrType: typeof(string),
            oldType: "character varying(80)",
            oldMaxLength: 80,
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "ux_employees_username",
            schema: "internal",
            table: "employees",
            column: "username",
            unique: true);

        migrationBuilder.AddCheckConstraint(
            name: "ck_employees_username_format",
            schema: "internal",
            table: "employees",
            sql: "username ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ux_employees_username",
            schema: "internal",
            table: "employees");

        migrationBuilder.DropCheckConstraint(
            name: "ck_employees_username_format",
            schema: "internal",
            table: "employees");

        migrationBuilder.DropColumn(
            name: "username",
            schema: "internal",
            table: "employees");
    }
}
