using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddServices : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "service_catalog_entries",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                service_catalog_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_id = table.Column<Guid>(type: "uuid", nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_catalog_entries", x => x.id);
                table.CheckConstraint("ck_service_catalog_entries_display_order", "display_order >= 0 AND display_order < 1000000");
            });

        migrationBuilder.CreateTable(
            name: "service_catalog_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                service_catalog_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_catalog_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                actor_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                entra_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                system_actor_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                baseline_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                baseline_payload_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_catalog_publication_events", x => x.id);
                table.UniqueConstraint("ak_service_catalog_publication_events_root_revision_id", x => new { x.service_catalog_id, x.service_catalog_revision_id, x.id });
                table.CheckConstraint("ck_service_catalog_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_service_catalog_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_service_catalog_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
            });

        migrationBuilder.CreateTable(
            name: "service_catalog_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                service_catalog_id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_catalog_revisions", x => x.id);
                table.UniqueConstraint("ak_service_catalog_revisions_id_department_id", x => new { x.id, x.department_id });
                table.UniqueConstraint("ak_service_catalog_revisions_service_catalog_id_id", x => new { x.service_catalog_id, x.id });
                table.CheckConstraint("ck_service_catalog_revisions_schema_version", "schema_version >= 1");
            });

        migrationBuilder.CreateTable(
            name: "service_catalogs",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                active_draft_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                published_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                published_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_catalogs", x => x.id);
                table.UniqueConstraint("ak_service_catalogs_id_department_id", x => new { x.id, x.department_id });
                table.CheckConstraint("ck_service_catalogs_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.ForeignKey(
                    name: "fk_service_catalogs_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "service_catalog_revisions",
                    principalColumns: new[] { "service_catalog_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_service_catalogs_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_service_catalogs_published_event",
                    columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                    principalSchema: "internal",
                    principalTable: "service_catalog_publication_events",
                    principalColumns: new[] { "service_catalog_id", "service_catalog_revision_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_service_catalogs_published_revision",
                    columns: x => new { x.id, x.published_revision_id },
                    principalSchema: "internal",
                    principalTable: "service_catalog_revisions",
                    principalColumns: new[] { "service_catalog_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "service_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                service_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                actor_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                entra_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                system_actor_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                baseline_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                baseline_payload_sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_publication_events", x => x.id);
                table.UniqueConstraint("ak_service_publication_events_root_revision_id", x => new { x.service_id, x.service_revision_id, x.id });
                table.CheckConstraint("ck_service_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_service_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_service_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
            });

        migrationBuilder.CreateTable(
            name: "service_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                service_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                description = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_service_revisions", x => x.id);
                table.UniqueConstraint("ak_service_revisions_service_id_id", x => new { x.service_id, x.id });
                table.CheckConstraint("ck_service_revisions_schema_version", "schema_version >= 1");
                table.CheckConstraint("ck_service_revisions_title_nonempty", "length(btrim(title)) > 0");
            });

        migrationBuilder.CreateTable(
            name: "services",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false),
                active_draft_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                published_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                published_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_services", x => x.id);
                table.UniqueConstraint("ak_services_id_department_id", x => new { x.id, x.department_id });
                table.CheckConstraint("ck_services_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_services_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_services_slug_kebab", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
                table.ForeignKey(
                    name: "fk_services_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "service_revisions",
                    principalColumns: new[] { "service_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_services_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_services_published_event",
                    columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                    principalSchema: "internal",
                    principalTable: "service_publication_events",
                    principalColumns: new[] { "service_id", "service_revision_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_services_published_revision",
                    columns: x => new { x.id, x.published_revision_id },
                    principalSchema: "internal",
                    principalTable: "service_revisions",
                    principalColumns: new[] { "service_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_service_catalog_entries_service_catalog_revision_id_department_id",
            schema: "internal",
            table: "service_catalog_entries",
            columns: new[] { "service_catalog_revision_id", "department_id" });

        migrationBuilder.CreateIndex(
            name: "ix_service_catalog_entries_service_id_department_id",
            schema: "internal",
            table: "service_catalog_entries",
            columns: new[] { "service_id", "department_id" });

        migrationBuilder.CreateIndex(
            name: "ux_service_catalog_entries_revision_display_order",
            schema: "internal",
            table: "service_catalog_entries",
            columns: new[] { "service_catalog_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_service_catalog_entries_revision_service",
            schema: "internal",
            table: "service_catalog_entries",
            columns: new[] { "service_catalog_revision_id", "service_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_service_catalog_publication_events_baseline",
            schema: "internal",
            table: "service_catalog_publication_events",
            columns: new[] { "service_catalog_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ix_service_catalog_revisions_service_catalog_id_department_id",
            schema: "internal",
            table: "service_catalog_revisions",
            columns: new[] { "service_catalog_id", "department_id" });

        migrationBuilder.CreateIndex(
            name: "ix_service_catalogs_id_active_draft_revision_id",
            schema: "internal",
            table: "service_catalogs",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_service_catalogs_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "service_catalogs",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ux_service_catalogs_department_id",
            schema: "internal",
            table: "service_catalogs",
            column: "department_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_service_publication_events_baseline",
            schema: "internal",
            table: "service_publication_events",
            columns: new[] { "service_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ix_services_department_id_is_published_display_order",
            schema: "internal",
            table: "services",
            columns: new[] { "department_id", "is_published", "display_order" });

        migrationBuilder.CreateIndex(
            name: "ix_services_id_active_draft_revision_id",
            schema: "internal",
            table: "services",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_services_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "services",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ux_services_department_id_slug",
            schema: "internal",
            table: "services",
            columns: new[] { "department_id", "slug" },
            unique: true);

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
            name: "fk_service_catalog_publication_events_revision",
            schema: "internal",
            table: "service_catalog_publication_events",
            columns: new[] { "service_catalog_id", "service_catalog_revision_id" },
            principalSchema: "internal",
            principalTable: "service_catalog_revisions",
            principalColumns: new[] { "service_catalog_id", "id" },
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
            name: "fk_service_publication_events_revision",
            schema: "internal",
            table: "service_publication_events",
            columns: new[] { "service_id", "service_revision_id" },
            principalSchema: "internal",
            principalTable: "service_revisions",
            principalColumns: new[] { "service_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_service_revisions_services_service_id",
            schema: "internal",
            table: "service_revisions",
            column: "service_id",
            principalSchema: "internal",
            principalTable: "services",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        // Hand-added (D-033): published revisions and publication events are immutable history (SQLSTATE ASQ01).
        // The function is shared with the Website.Content step, which runs after this one.
        migrationBuilder.Sql(
            """
            CREATE FUNCTION internal.asq_forbid_mutation_of_immutable_history()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
              RAISE EXCEPTION
                'ASQ immutable history: % on %.% is forbidden',
                TG_OP, TG_TABLE_SCHEMA, TG_TABLE_NAME
                USING ERRCODE = 'ASQ01';
            END;
            $$;
            """);

        string[] immutableServiceTables =
        [
            "service_revisions",
            "service_catalog_revisions",
            "service_catalog_entries",
            "service_publication_events",
            "service_catalog_publication_events",
        ];

        foreach (var table in immutableServiceTables)
        {
            migrationBuilder.Sql(
                $"""
                CREATE TRIGGER trg_{table}_immutable
                BEFORE UPDATE OR DELETE ON internal.{table}
                FOR EACH ROW
                EXECUTE FUNCTION internal.asq_forbid_mutation_of_immutable_history();
                """);
        }
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_service_catalog_publication_events_revision",
            schema: "internal",
            table: "service_catalog_publication_events");

        migrationBuilder.DropForeignKey(
            name: "fk_service_catalogs_active_draft_revision",
            schema: "internal",
            table: "service_catalogs");

        migrationBuilder.DropForeignKey(
            name: "fk_service_catalogs_published_revision",
            schema: "internal",
            table: "service_catalogs");

        migrationBuilder.DropForeignKey(
            name: "fk_service_revisions_services_service_id",
            schema: "internal",
            table: "service_revisions");

        migrationBuilder.DropTable(
            name: "service_catalog_entries",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_catalog_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_catalogs",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_catalog_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "services",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_revisions",
            schema: "internal");

        migrationBuilder.Sql("DROP FUNCTION IF EXISTS internal.asq_forbid_mutation_of_immutable_history() CASCADE;");
    }
}
