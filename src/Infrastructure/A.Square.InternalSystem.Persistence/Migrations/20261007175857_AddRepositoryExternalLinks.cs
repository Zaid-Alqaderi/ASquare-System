using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddRepositoryExternalLinks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "repository_external_links",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                owner_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                archived_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_repository_external_links", x => x.id);
                table.CheckConstraint("ck_repository_external_links_archive_pair", "(archived_at IS NULL AND archived_by_employee_id IS NULL)\nOR\n(archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)");
                table.CheckConstraint("ck_repository_external_links_description", "description IS NULL OR (description = btrim(description, E' \\t\\n\\r') AND char_length(description) BETWEEN 1 AND 4000)");
                table.CheckConstraint("ck_repository_external_links_display_name", "display_name = btrim(display_name, E' \\t\\n\\r') AND char_length(display_name) BETWEEN 1 AND 255");
                table.CheckConstraint("ck_repository_external_links_timestamp_chronology", "updated_at >= created_at\nAND (archived_at IS NULL OR archived_at >= created_at)\nAND (archived_at IS NULL OR updated_at >= archived_at)");
                table.CheckConstraint("ck_repository_external_links_url", "url = btrim(url, E' \\t\\n\\r') AND char_length(url) BETWEEN 1 AND 2048");
                table.ForeignKey(
                    name: "fk_repository_external_links_archived_by",
                    column: x => x.archived_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_repository_external_links_owner",
                    column: x => x.owner_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_repository_external_links_archived_at_updated_at",
            schema: "internal",
            table: "repository_external_links",
            columns: new[] { "archived_at", "updated_at" });

        migrationBuilder.CreateIndex(
            name: "ix_repository_external_links_archived_by_employee_id",
            schema: "internal",
            table: "repository_external_links",
            column: "archived_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_repository_external_links_owner_archived_at",
            schema: "internal",
            table: "repository_external_links",
            columns: new[] { "owner_employee_id", "archived_at" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "repository_external_links",
            schema: "internal");
    }
}
