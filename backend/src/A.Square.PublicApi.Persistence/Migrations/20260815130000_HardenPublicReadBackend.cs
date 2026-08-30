using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.PublicApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HardenPublicReadBackend : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "departments",
                keyColumn: "id",
                keyValue: new Guid("11111111-1111-1111-1111-111111111199"));

            migrationBuilder.AddCheckConstraint(
                name: "ck_portfolio_items_external_url_https",
                table: "portfolio_items",
                sql: "external_url IS NULL OR external_url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_departments_slug_kebab",
                table: "departments",
                sql: "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");

            migrationBuilder.AddCheckConstraint(
                name: "ck_contact_channels_url_scheme",
                table: "contact_channels",
                sql: "url IS NULL OR (channel_type = 'email' AND url ~ '^mailto:[^[:space:][:cntrl:]]+$') OR (channel_type = 'phone' AND url ~ '^tel:[^[:space:][:cntrl:]]+$') OR (channel_type IN ('social', 'address') AND url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_portfolio_items_external_url_https",
                table: "portfolio_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_departments_slug_kebab",
                table: "departments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_contact_channels_url_scheme",
                table: "contact_channels");
        }
    }
}
