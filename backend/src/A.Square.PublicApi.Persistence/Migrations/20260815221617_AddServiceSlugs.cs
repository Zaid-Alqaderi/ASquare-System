using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.PublicApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddServiceSlugs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "slug",
                table: "services",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222101"),
                column: "slug",
                value: "web-and-mobile-development");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222102"),
                column: "slug",
                value: "software-engineering");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222103"),
                column: "slug",
                value: "ui-ux-and-product-design");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222104"),
                column: "slug",
                value: "technical-solutions");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222105"),
                column: "slug",
                value: "digital-transformation");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222106"),
                column: "slug",
                value: "security-and-code-audits");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222201"),
                column: "slug",
                value: "corporate-and-campus-events");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222202"),
                column: "slug",
                value: "conferences-and-expos");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222203"),
                column: "slug",
                value: "workshops-and-masterclasses");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222204"),
                column: "slug",
                value: "launch-events-and-unveilings");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222205"),
                column: "slug",
                value: "event-coordination-and-logistics");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222206"),
                column: "slug",
                value: "stage-and-experiential-branding");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222301"),
                column: "slug",
                value: "digital-growth-and-campaigns");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222302"),
                column: "slug",
                value: "social-media-management");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222303"),
                column: "slug",
                value: "branding-and-media-identity");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222304"),
                column: "slug",
                value: "content-creation-and-copywriting");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222305"),
                column: "slug",
                value: "business-and-market-research");

            migrationBuilder.UpdateData(
                table: "services",
                keyColumn: "id",
                keyValue: new Guid("22222222-2222-2222-2222-222222222306"),
                column: "slug",
                value: "pr-and-brand-activations");

            migrationBuilder.Sql(
                """
                UPDATE services
                SET slug = 'legacy-' || REPLACE(LOWER(id::text), '-', '')
                WHERE slug IS NULL;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "slug",
                table: "services",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "ak_services_id_department_id",
                table: "services",
                columns: new[] { "id", "department_id" });

            migrationBuilder.CreateIndex(
                name: "ux_services_department_id_slug",
                table: "services",
                columns: new[] { "department_id", "slug" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_services_slug_kebab",
                table: "services",
                sql: "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropUniqueConstraint(
                name: "ak_services_id_department_id",
                table: "services");

            migrationBuilder.DropIndex(
                name: "ux_services_department_id_slug",
                table: "services");

            migrationBuilder.DropCheckConstraint(
                name: "ck_services_slug_kebab",
                table: "services");

            migrationBuilder.DropColumn(
                name: "slug",
                table: "services");
        }
    }
}
