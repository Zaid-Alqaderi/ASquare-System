using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddFilesRepository : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Chat foundation already created a narrower stored_file_objects table.
        // Rebuild it to the File Storage / Files Repository constraints while
        // preserving the chat_attachments foreign key.
        migrationBuilder.DropForeignKey(
            name: "fk_chat_attachments_stored_file_object",
            schema: "internal",
            table: "chat_attachments");

        migrationBuilder.DropTable(
            name: "stored_file_objects",
            schema: "internal");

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
                table.CheckConstraint("ck_stored_file_objects_scan_pair", "(scan_status = 'Pending' AND scanned_at IS NULL)\r\nOR\r\n(scan_status <> 'Pending' AND scanned_at IS NOT NULL)");
                table.CheckConstraint("ck_stored_file_objects_scan_status", "scan_status IN ('Pending', 'Clean', 'Infected', 'Failed')");
                table.CheckConstraint("ck_stored_file_objects_sha256", "sha256_hash ~ '^[0-9a-f]{64}$'");
                table.CheckConstraint("ck_stored_file_objects_size_bytes", "size_bytes BETWEEN 1 AND 104857600");
            });

        migrationBuilder.AddForeignKey(
            name: "fk_chat_attachments_stored_file_object",
            schema: "internal",
            table: "chat_attachments",
            column: "stored_file_object_id",
            principalSchema: "internal",
            principalTable: "stored_file_objects",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.CreateTable(
            name: "repository_file_versions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                repository_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                version_number = table.Column<int>(type: "integer", nullable: false),
                stored_file_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                uploaded_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_repository_file_versions", x => x.id);
                table.UniqueConstraint("ak_repository_file_versions_file_id", x => new { x.repository_file_id, x.id });
                table.CheckConstraint("ck_repository_file_versions_number", "version_number > 0");
                table.CheckConstraint("ck_repository_file_versions_original_name", "length(btrim(original_file_name, E' \\t\\n\\r')) BETWEEN 1 AND 255");
                table.ForeignKey(
                    name: "fk_repository_file_versions_stored_object",
                    column: x => x.stored_file_object_id,
                    principalSchema: "internal",
                    principalTable: "stored_file_objects",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_repository_file_versions_uploaded_by",
                    column: x => x.uploaded_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "repository_files",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                display_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                owner_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                current_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                archived_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_repository_files", x => x.id);
                table.CheckConstraint("ck_repository_files_archive_pair", "(archived_at IS NULL AND archived_by_employee_id IS NULL)\r\nOR\r\n(archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)");
                table.CheckConstraint("ck_repository_files_description", "description IS NULL OR (description = btrim(description, E' \\t\\n\\r') AND char_length(description) BETWEEN 1 AND 4000)");
                table.CheckConstraint("ck_repository_files_display_name", "display_name = btrim(display_name, E' \\t\\n\\r') AND char_length(display_name) BETWEEN 1 AND 255");
                table.CheckConstraint("ck_repository_files_timestamp_chronology", "updated_at >= created_at\r\nAND (archived_at IS NULL OR archived_at >= created_at)\r\nAND (archived_at IS NULL OR updated_at >= archived_at)");
                table.ForeignKey(
                    name: "fk_repository_files_archived_by",
                    column: x => x.archived_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_repository_files_current_version",
                    columns: x => new { x.id, x.current_version_id },
                    principalSchema: "internal",
                    principalTable: "repository_file_versions",
                    principalColumns: new[] { "repository_file_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_repository_files_owner",
                    column: x => x.owner_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "repository_file_access_audit_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                repository_file_id = table.Column<Guid>(type: "uuid", nullable: false),
                repository_file_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                actor_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                outcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                accessed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_repository_file_access_audit_events", x => x.id);
                table.CheckConstraint("ck_repository_file_access_audit_outcome", "outcome IN ('Succeeded', 'Denied', 'NotClean', 'NotFound')");
                table.ForeignKey(
                    name: "fk_repository_file_access_audit_actor",
                    column: x => x.actor_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_repository_file_access_audit_file",
                    column: x => x.repository_file_id,
                    principalSchema: "internal",
                    principalTable: "repository_files",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_repository_file_access_audit_version",
                    column: x => x.repository_file_version_id,
                    principalSchema: "internal",
                    principalTable: "repository_file_versions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_repository_file_access_audit_actor_accessed_at",
            schema: "internal",
            table: "repository_file_access_audit_events",
            columns: new[] { "actor_employee_id", "accessed_at" });

        migrationBuilder.CreateIndex(
            name: "ix_repository_file_access_audit_file_accessed_at",
            schema: "internal",
            table: "repository_file_access_audit_events",
            columns: new[] { "repository_file_id", "accessed_at" });

        migrationBuilder.CreateIndex(
            name: "ix_repository_file_access_audit_version_id",
            schema: "internal",
            table: "repository_file_access_audit_events",
            column: "repository_file_version_id");

        migrationBuilder.CreateIndex(
            name: "ix_repository_file_versions_file_uploaded_at",
            schema: "internal",
            table: "repository_file_versions",
            columns: new[] { "repository_file_id", "uploaded_at" });

        migrationBuilder.CreateIndex(
            name: "ix_repository_file_versions_uploaded_by_employee_id",
            schema: "internal",
            table: "repository_file_versions",
            column: "uploaded_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_repository_file_versions_number",
            schema: "internal",
            table: "repository_file_versions",
            columns: new[] { "repository_file_id", "version_number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_repository_file_versions_stored_object",
            schema: "internal",
            table: "repository_file_versions",
            column: "stored_file_object_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_repository_files_archived_at_updated_at",
            schema: "internal",
            table: "repository_files",
            columns: new[] { "archived_at", "updated_at" });

        migrationBuilder.CreateIndex(
            name: "ix_repository_files_archived_by_employee_id",
            schema: "internal",
            table: "repository_files",
            column: "archived_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_repository_files_owner_archived_at",
            schema: "internal",
            table: "repository_files",
            columns: new[] { "owner_employee_id", "archived_at" });

        migrationBuilder.CreateIndex(
            name: "ix_stored_file_objects_sha256_hash",
            schema: "internal",
            table: "stored_file_objects",
            column: "sha256_hash");

        // Circular file ↔ version FKs: versions→file is not in the EF model (avoids client-side
        // insert cycles). Both constraints are DEFERRABLE so a single transaction can insert
        // version 1 and the logical file together (D-014 insert-ordering note).
        migrationBuilder.Sql(
            """
            ALTER TABLE internal.repository_files
                DROP CONSTRAINT fk_repository_files_current_version;
            ALTER TABLE internal.repository_files
                ADD CONSTRAINT fk_repository_files_current_version
                FOREIGN KEY (id, current_version_id)
                REFERENCES internal.repository_file_versions (repository_file_id, id)
                ON DELETE RESTRICT
                DEFERRABLE INITIALLY DEFERRED;

            ALTER TABLE internal.repository_file_versions
                ADD CONSTRAINT fk_repository_file_versions_file
                FOREIGN KEY (repository_file_id)
                REFERENCES internal.repository_files (id)
                ON DELETE RESTRICT
                DEFERRABLE INITIALLY DEFERRED;
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "repository_file_access_audit_events",
            schema: "internal");

        // Break the circular file <-> version FKs before dropping either table.
        migrationBuilder.DropForeignKey(
            name: "fk_repository_files_current_version",
            schema: "internal",
            table: "repository_files");

        migrationBuilder.DropForeignKey(
            name: "fk_repository_file_versions_file",
            schema: "internal",
            table: "repository_file_versions");

        migrationBuilder.DropTable(
            name: "repository_files",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "repository_file_versions",
            schema: "internal");

        // Restore the narrower stored_file_objects created by AddChatAndFileStorageFoundation.
        migrationBuilder.DropForeignKey(
            name: "fk_chat_attachments_stored_file_object",
            schema: "internal",
            table: "chat_attachments");

        migrationBuilder.DropTable(
            name: "stored_file_objects",
            schema: "internal");

        migrationBuilder.CreateTable(
            name: "stored_file_objects",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                blob_container = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                blob_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                content_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                sha256_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                scan_status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                scanned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_stored_file_objects", x => x.id);
                table.CheckConstraint("ck_stored_file_objects_scan_status", "\"scan_status\" IN ('Pending', 'Clean', 'Infected', 'Failed')");
                table.CheckConstraint("ck_stored_file_objects_size", "\"size_bytes\" > 0");
            });

        migrationBuilder.CreateIndex(
            name: "ix_stored_file_objects_sha256_hash",
            schema: "internal",
            table: "stored_file_objects",
            column: "sha256_hash");

        migrationBuilder.CreateIndex(
            name: "ux_stored_file_objects_container_key",
            schema: "internal",
            table: "stored_file_objects",
            columns: new[] { "blob_container", "blob_key" },
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_chat_attachments_stored_file_object",
            schema: "internal",
            table: "chat_attachments",
            column: "stored_file_object_id",
            principalSchema: "internal",
            principalTable: "stored_file_objects",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);
    }
}
