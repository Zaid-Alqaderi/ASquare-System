using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddVendorDirectory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "vendors",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                category = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                address = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                internal_notes = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                created_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                archived_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vendors", x => x.id);
                table.CheckConstraint("ck_vendors_archive_pair", "(archived_at IS NULL AND archived_by_employee_id IS NULL)\r\nOR\r\n(archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)");
                table.CheckConstraint("ck_vendors_category_nonempty", "btrim(category) <> ''");
                table.CheckConstraint("ck_vendors_display_name_nonempty", "btrim(display_name) <> ''");
                table.CheckConstraint("ck_vendors_status", "status IN ('Active', 'Inactive')");
                table.CheckConstraint("ck_vendors_timestamp_chronology", "updated_at >= created_at\r\nAND (archived_at IS NULL OR archived_at >= created_at)\r\nAND (archived_at IS NULL OR updated_at >= archived_at)");
                table.ForeignKey(
                    name: "fk_vendors_archived_by",
                    column: x => x.archived_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_vendors_created_by",
                    column: x => x.created_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "vendor_contacts",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                vendor_id = table.Column<Guid>(type: "uuid", nullable: false),
                full_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                job_title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                phone_number = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                is_primary = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vendor_contacts", x => x.id);
                table.CheckConstraint("ck_vendor_contacts_full_name_nonempty", "btrim(full_name) <> ''");
                table.CheckConstraint("ck_vendor_contacts_timestamp_chronology", "updated_at >= created_at\r\nAND (removed_at IS NULL OR removed_at >= created_at)\r\nAND (removed_at IS NULL OR updated_at >= removed_at)");
                table.ForeignKey(
                    name: "fk_vendor_contacts_vendor",
                    column: x => x.vendor_id,
                    principalSchema: "internal",
                    principalTable: "vendors",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "vendor_links",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                vendor_id = table.Column<Guid>(type: "uuid", nullable: false),
                link_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vendor_links", x => x.id);
                table.CheckConstraint("ck_vendor_links_https_url", "url ~* '^https://'");
                table.CheckConstraint("ck_vendor_links_link_type_nonempty", "btrim(link_type) <> ''");
                table.ForeignKey(
                    name: "fk_vendor_links_vendor",
                    column: x => x.vendor_id,
                    principalSchema: "internal",
                    principalTable: "vendors",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "vendor_service_offerings",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                vendor_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                removed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_vendor_service_offerings", x => x.id);
                table.CheckConstraint("ck_vendor_service_offerings_service_name_nonempty", "btrim(service_name) <> ''");
                table.ForeignKey(
                    name: "fk_vendor_service_offerings_vendor",
                    column: x => x.vendor_id,
                    principalSchema: "internal",
                    principalTable: "vendors",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_vendor_contacts_active_vendor_id",
            schema: "internal",
            table: "vendor_contacts",
            column: "vendor_id",
            filter: "removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_vendor_contacts_primary_per_vendor",
            schema: "internal",
            table: "vendor_contacts",
            columns: new[] { "vendor_id", "is_primary" },
            unique: true,
            filter: "is_primary = true AND removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_vendor_links_active_vendor_id",
            schema: "internal",
            table: "vendor_links",
            column: "vendor_id",
            filter: "removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_vendor_service_offerings_active_vendor_id",
            schema: "internal",
            table: "vendor_service_offerings",
            column: "vendor_id",
            filter: "removed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_vendors_archived_at",
            schema: "internal",
            table: "vendors",
            column: "archived_at");

        migrationBuilder.CreateIndex(
            name: "ix_vendors_status_category_display_name",
            schema: "internal",
            table: "vendors",
            columns: new[] { "status", "category", "display_name" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "vendor_contacts",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "vendor_links",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "vendor_service_offerings",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "vendors",
            schema: "internal");
    }
}
