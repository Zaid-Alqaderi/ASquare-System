using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddFileStorage : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "stored_file_objects",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                blob_container = table.Column<string>(type: "character varying(63)", maxLength: 63, nullable: false),
                blob_key = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                content_type = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                sha256_hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                scan_status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                scanned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stored_file_objects", x => x.id);
                table.CheckConstraint("ck_stored_file_objects_blob_key", "length(btrim(blob_key, E' \\t\\n\\r')) BETWEEN 1 AND 1024");
                table.CheckConstraint("ck_stored_file_objects_container", "length(btrim(blob_container, E' \\t\\n\\r')) BETWEEN 3 AND 63");
                table.CheckConstraint("ck_stored_file_objects_content_type", "length(btrim(content_type, E' \\t\\n\\r')) BETWEEN 1 AND 255 AND position('/' in content_type) > 1");
                table.CheckConstraint("ck_stored_file_objects_scan_pair", "(scan_status = 'Pending' AND scanned_at IS NULL)\nOR\n(scan_status <> 'Pending' AND scanned_at IS NOT NULL)");
                table.CheckConstraint("ck_stored_file_objects_scan_status", "scan_status IN ('Pending', 'Clean', 'Malicious', 'Failed')");
                table.CheckConstraint("ck_stored_file_objects_sha256", "sha256_hash ~ '^[0-9a-f]{64}$'");
                table.CheckConstraint("ck_stored_file_objects_size_bytes", "size_bytes BETWEEN 1 AND 104857600");
            });

        migrationBuilder.CreateIndex(
            name: "ix_stored_file_objects_sha256_hash",
            schema: "internal",
            table: "stored_file_objects",
            column: "sha256_hash");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "stored_file_objects",
            schema: "internal");
    }
}
