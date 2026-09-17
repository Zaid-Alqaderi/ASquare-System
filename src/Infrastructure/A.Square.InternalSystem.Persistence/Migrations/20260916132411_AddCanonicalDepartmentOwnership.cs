using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddCanonicalDepartmentOwnership : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // 1. Add/backfill website_departments.organization_department_id from the link table.
        migrationBuilder.AddColumn<Guid>(
            name: "organization_department_id",
                schema: "internal",
            table: "website_departments",
            type: "uuid",
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE internal.website_departments AS wd
            SET organization_department_id = link.organization_department_id
            FROM internal.website_department_organization_links AS link
            WHERE link.website_department_id = wd.id;
            """);

        migrationBuilder.Sql(
            """
            DO $$
            BEGIN
              IF EXISTS (
                SELECT 1 FROM internal.website_departments WHERE organization_department_id IS NULL
              ) THEN
                RAISE EXCEPTION 'website_departments.organization_department_id backfill incomplete';
              END IF;
            END $$;
            """);

        migrationBuilder.AlterColumn<Guid>(
            name: "organization_department_id",
                schema: "internal",
            table: "website_departments",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);

        migrationBuilder.CreateIndex(
            name: "ux_website_departments_organization_department_id",
                schema: "internal",
            table: "website_departments",
            column: "organization_department_id",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_website_departments_organization_department",
                schema: "internal",
            table: "website_departments",
            column: "organization_department_id",
                        principalSchema: "internal",
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);

        // 2. Drop/rework old business FKs that target website_departments (+ composite service FKs).
        migrationBuilder.DropForeignKey(
            name: "FK_career_opportunities_website_departments_department_id",
                schema: "internal",
            table: "career_opportunities");

        migrationBuilder.DropForeignKey(
            name: "FK_portfolio_items_website_departments_department_id",
                schema: "internal",
            table: "portfolio_items");

        migrationBuilder.DropForeignKey(
            name: "FK_service_requests_services_service_id_department_id",
                schema: "internal",
            table: "service_requests");

        migrationBuilder.DropForeignKey(
            name: "FK_service_requests_website_departments_department_id",
                schema: "internal",
            table: "service_requests");

        migrationBuilder.DropForeignKey(
            name: "fk_service_catalog_entries_revision_department",
                schema: "internal",
            table: "service_catalog_entries");

        migrationBuilder.DropForeignKey(
            name: "fk_service_catalog_entries_service_department",
                schema: "internal",
            table: "service_catalog_entries");

        migrationBuilder.DropForeignKey(
            name: "fk_service_catalog_revisions_catalog_department",
                schema: "internal",
            table: "service_catalog_revisions");

        migrationBuilder.DropForeignKey(
            name: "FK_service_catalogs_website_departments_department_id",
                schema: "internal",
            table: "service_catalogs");

        migrationBuilder.DropForeignKey(
            name: "FK_services_website_departments_department_id",
                schema: "internal",
            table: "services");

        // 3–4. Remap business department_id values (website 1111… → org 1000…) consistently.
        migrationBuilder.Sql(
            """
            UPDATE internal.career_opportunities AS row
            SET department_id = link.organization_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.website_department_id;

            UPDATE internal.portfolio_items AS row
            SET department_id = link.organization_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.website_department_id;

            UPDATE internal.service_catalog_entries AS row
            SET department_id = link.organization_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.website_department_id;

            UPDATE internal.service_catalog_revisions AS row
            SET department_id = link.organization_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.website_department_id;

            UPDATE internal.service_catalogs AS row
            SET department_id = link.organization_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.website_department_id;

            UPDATE internal.service_requests AS row
            SET department_id = link.organization_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.website_department_id;

            UPDATE internal.services AS row
            SET department_id = link.organization_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.website_department_id;
            """);

        // 5–6. Add new FKs to internal.departments and recreate composite service FKs.
        migrationBuilder.AddForeignKey(
            name: "FK_career_opportunities_departments_department_id",
                schema: "internal",
            table: "career_opportunities",
            column: "department_id",
                        principalSchema: "internal",
            principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_portfolio_items_departments_department_id",
                schema: "internal",
            table: "portfolio_items",
            column: "department_id",
                        principalSchema: "internal",
            principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_services_departments_department_id",
                schema: "internal",
            table: "services",
            column: "department_id",
                        principalSchema: "internal",
            principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_service_catalogs_departments_department_id",
                schema: "internal",
            table: "service_catalogs",
            column: "department_id",
                        principalSchema: "internal",
            principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_service_catalog_revisions_catalog_department",
                schema: "internal",
            table: "service_catalog_revisions",
            columns: new[] { "service_catalog_id", "department_id" },
            principalSchema: "internal",
            principalTable: "service_catalogs",
            principalColumns: new[] { "id", "department_id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_service_catalog_entries_revision_department",
                schema: "internal",
            table: "service_catalog_entries",
            columns: new[] { "service_catalog_revision_id", "department_id" },
            principalSchema: "internal",
            principalTable: "service_catalog_revisions",
            principalColumns: new[] { "id", "department_id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_service_catalog_entries_service_department",
                schema: "internal",
            table: "service_catalog_entries",
            columns: new[] { "service_id", "department_id" },
                        principalSchema: "internal",
            principalTable: "services",
            principalColumns: new[] { "id", "department_id" },
                        onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_service_requests_departments_department_id",
                schema: "internal",
            table: "service_requests",
            column: "department_id",
                        principalSchema: "internal",
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_service_requests_services_service_id_department_id",
                schema: "internal",
            table: "service_requests",
            columns: new[] { "service_id", "department_id" },
                        principalSchema: "internal",
            principalTable: "services",
            principalColumns: new[] { "id", "department_id" },
                        onDelete: ReferentialAction.Restrict);

        // 7. Drop link table only after successful backfill/remapping.
        migrationBuilder.DropTable(
            name: "website_department_organization_links",
            schema: "internal");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_career_opportunities_departments_department_id",
                schema: "internal",
            table: "career_opportunities");

        migrationBuilder.DropForeignKey(
            name: "FK_portfolio_items_departments_department_id",
                schema: "internal",
            table: "portfolio_items");

        migrationBuilder.DropForeignKey(
            name: "FK_service_requests_services_service_id_department_id",
                schema: "internal",
            table: "service_requests");

        migrationBuilder.DropForeignKey(
            name: "FK_service_requests_departments_department_id",
                schema: "internal",
            table: "service_requests");

        migrationBuilder.DropForeignKey(
            name: "fk_service_catalog_entries_revision_department",
                schema: "internal",
            table: "service_catalog_entries");

        migrationBuilder.DropForeignKey(
            name: "fk_service_catalog_entries_service_department",
                schema: "internal",
            table: "service_catalog_entries");

        migrationBuilder.DropForeignKey(
            name: "fk_service_catalog_revisions_catalog_department",
                schema: "internal",
            table: "service_catalog_revisions");

        migrationBuilder.DropForeignKey(
            name: "FK_service_catalogs_departments_department_id",
                schema: "internal",
            table: "service_catalogs");

        migrationBuilder.DropForeignKey(
            name: "FK_services_departments_department_id",
                schema: "internal",
            table: "services");

        migrationBuilder.DropForeignKey(
            name: "fk_website_departments_organization_department",
                schema: "internal",
            table: "website_departments");

        migrationBuilder.CreateTable(
        name: "website_department_organization_links",
            schema: "internal",
            columns: table => new
            {
                website_department_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                organization_department_id = table.Column<Guid>(type: "uuid", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_website_department_organization_links", x => x.website_department_id);
                table.ForeignKey(
                name: "fk_website_dept_org_links_organization_department",
                column: x => x.organization_department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                name: "fk_website_dept_org_links_website_department",
                column: x => x.website_department_id,
                    principalSchema: "internal",
                principalTable: "website_departments",
                principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
        name: "ux_website_department_organization_links_org_dept",
            schema: "internal",
        table: "website_department_organization_links",
        column: "organization_department_id",
            unique: true);

        migrationBuilder.Sql(
            """
            INSERT INTO internal.website_department_organization_links (
              website_department_id, organization_department_id, created_at
            )
            SELECT id, organization_department_id, TIMESTAMPTZ '2026-09-02 00:00:00+00'
            FROM internal.website_departments;

            UPDATE internal.career_opportunities AS row
            SET department_id = link.website_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.organization_department_id;

            UPDATE internal.portfolio_items AS row
            SET department_id = link.website_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.organization_department_id;

            UPDATE internal.service_catalog_entries AS row
            SET department_id = link.website_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.organization_department_id;

            UPDATE internal.service_catalog_revisions AS row
            SET department_id = link.website_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.organization_department_id;

            UPDATE internal.service_catalogs AS row
            SET department_id = link.website_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.organization_department_id;

            UPDATE internal.service_requests AS row
            SET department_id = link.website_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.organization_department_id;

            UPDATE internal.services AS row
            SET department_id = link.website_department_id
            FROM internal.website_department_organization_links AS link
            WHERE row.department_id = link.organization_department_id;
            """);

        migrationBuilder.DropIndex(
                name: "ux_website_departments_organization_department_id",
                schema: "internal",
            table: "website_departments");

        migrationBuilder.DropColumn(
            name: "organization_department_id",
                schema: "internal",
            table: "website_departments");

        migrationBuilder.AddForeignKey(
        name: "FK_career_opportunities_website_departments_department_id",
            schema: "internal",
        table: "career_opportunities",
        column: "department_id",
            principalSchema: "internal",
        principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
        name: "FK_portfolio_items_website_departments_department_id",
            schema: "internal",
        table: "portfolio_items",
        column: "department_id",
            principalSchema: "internal",
        principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
        name: "FK_services_website_departments_department_id",
            schema: "internal",
        table: "services",
            column: "department_id",
            principalSchema: "internal",
            principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
        name: "FK_service_catalogs_website_departments_department_id",
            schema: "internal",
        table: "service_catalogs",
            column: "department_id",
            principalSchema: "internal",
            principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
        name: "fk_service_catalog_revisions_catalog_department",
            schema: "internal",
        table: "service_catalog_revisions",
        columns: new[] { "service_catalog_id", "department_id" },
            principalSchema: "internal",
        principalTable: "service_catalogs",
        principalColumns: new[] { "id", "department_id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_service_catalog_entries_revision_department",
            schema: "internal",
            table: "service_catalog_entries",
            columns: new[] { "service_catalog_revision_id", "department_id" },
            principalSchema: "internal",
            principalTable: "service_catalog_revisions",
            principalColumns: new[] { "id", "department_id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_service_catalog_entries_service_department",
            schema: "internal",
            table: "service_catalog_entries",
            columns: new[] { "service_id", "department_id" },
            principalSchema: "internal",
            principalTable: "services",
            principalColumns: new[] { "id", "department_id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
        name: "FK_service_requests_website_departments_department_id",
            schema: "internal",
        table: "service_requests",
        column: "department_id",
            principalSchema: "internal",
        principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_service_requests_services_service_id_department_id",
            schema: "internal",
            table: "service_requests",
            columns: new[] { "service_id", "department_id" },
            principalSchema: "internal",
            principalTable: "services",
            principalColumns: new[] { "id", "department_id" },
            onDelete: ReferentialAction.Restrict);
    }
}
