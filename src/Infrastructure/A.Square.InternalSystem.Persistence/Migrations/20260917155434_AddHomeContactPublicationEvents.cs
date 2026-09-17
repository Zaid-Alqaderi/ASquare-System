using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddHomeContactPublicationEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_home_page_content_id_published_revision_id",
            schema: "internal",
            table: "home_page_content");

        migrationBuilder.DropIndex(
            name: "ix_contact_page_content_id_published_revision_id",
            schema: "internal",
            table: "contact_page_content");

        migrationBuilder.CreateTable(
            name: "contact_page_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_page_content_id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_page_content_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("PK_contact_page_publication_events", x => x.id);
                table.UniqueConstraint("ak_contact_page_publication_events_root_revision_id", x => new { x.contact_page_content_id, x.contact_page_content_revision_id, x.id });
                table.CheckConstraint("ck_contact_page_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_contact_page_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_contact_page_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                table.ForeignKey(
                    name: "fk_contact_page_publication_events_revision",
                    columns: x => new { x.contact_page_content_id, x.contact_page_content_revision_id },
                    principalSchema: "internal",
                    principalTable: "contact_page_content_revisions",
                    principalColumns: new[] { "contact_page_content_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "home_page_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                home_page_content_id = table.Column<Guid>(type: "uuid", nullable: false),
                home_page_content_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("PK_home_page_publication_events", x => x.id);
                table.UniqueConstraint("ak_home_page_publication_events_root_revision_id", x => new { x.home_page_content_id, x.home_page_content_revision_id, x.id });
                table.CheckConstraint("ck_home_page_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_home_page_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_home_page_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                table.ForeignKey(
                    name: "fk_home_page_publication_events_revision",
                    columns: x => new { x.home_page_content_id, x.home_page_content_revision_id },
                    principalSchema: "internal",
                    principalTable: "home_page_content_revisions",
                    principalColumns: new[] { "home_page_content_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_home_page_content_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "home_page_content",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contact_page_content_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "contact_page_content",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ux_contact_page_publication_events_baseline",
            schema: "internal",
            table: "contact_page_publication_events",
            columns: new[] { "contact_page_content_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ux_home_page_publication_events_baseline",
            schema: "internal",
            table: "home_page_publication_events",
            columns: new[] { "home_page_content_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        // Backfill SystemBaseline publication events for Development-seeded Home/Contact roots
        // that already store published_event_id before the typed event tables existed.
        migrationBuilder.Sql(
            """
                INSERT INTO internal.home_page_publication_events (
                    id,
                    home_page_content_id,
                    home_page_content_revision_id,
                    actor_kind,
                    system_actor_code,
                    baseline_id,
                    baseline_payload_sha256,
                    correlation_id,
                    published_at)
                SELECT
                    h.published_event_id,
                    h.id,
                    h.published_revision_id,
                    'SystemBaseline',
                    'wp14-baseline-migration',
                    'wp14-approved-v1',
                    '6d0849ecf92b637a6a854d61a17596949c25d18c087495718c5e25e8d2a13360',
                    '66666666-6666-6666-6666-666666666601',
                    NOW()
                FROM internal.home_page_content AS h
                WHERE h.published_event_id IS NOT NULL
                  AND h.published_revision_id IS NOT NULL
                  AND NOT EXISTS (
                      SELECT 1
                      FROM internal.home_page_publication_events AS e
                      WHERE e.id = h.published_event_id);

                INSERT INTO internal.contact_page_publication_events (
                    id,
                    contact_page_content_id,
                    contact_page_content_revision_id,
                    actor_kind,
                    system_actor_code,
                    baseline_id,
                    baseline_payload_sha256,
                    correlation_id,
                    published_at)
                SELECT
                    c.published_event_id,
                    c.id,
                    c.published_revision_id,
                    'SystemBaseline',
                    'wp14-baseline-migration',
                    'wp14-approved-v1',
                    '6d0849ecf92b637a6a854d61a17596949c25d18c087495718c5e25e8d2a13360',
                    '66666666-6666-6666-6666-666666666601',
                    NOW()
                FROM internal.contact_page_content AS c
                WHERE c.published_event_id IS NOT NULL
                  AND c.published_revision_id IS NOT NULL
                  AND NOT EXISTS (
                      SELECT 1
                      FROM internal.contact_page_publication_events AS e
                      WHERE e.id = c.published_event_id);
                """);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_page_content_published_event",
            schema: "internal",
            table: "contact_page_content",
            columns: new[] { "id", "published_revision_id", "published_event_id" },
            principalSchema: "internal",
            principalTable: "contact_page_publication_events",
            principalColumns: new[] { "contact_page_content_id", "contact_page_content_revision_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_home_page_content_published_event",
            schema: "internal",
            table: "home_page_content",
            columns: new[] { "id", "published_revision_id", "published_event_id" },
            principalSchema: "internal",
            principalTable: "home_page_publication_events",
            principalColumns: new[] { "home_page_content_id", "home_page_content_revision_id", "id" },
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_contact_page_content_published_event",
            schema: "internal",
            table: "contact_page_content");

        migrationBuilder.DropForeignKey(
            name: "fk_home_page_content_published_event",
            schema: "internal",
            table: "home_page_content");

        migrationBuilder.DropTable(
            name: "contact_page_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "home_page_publication_events",
            schema: "internal");

        migrationBuilder.DropIndex(
            name: "ix_home_page_content_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "home_page_content");

        migrationBuilder.DropIndex(
            name: "ix_contact_page_content_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "contact_page_content");

        migrationBuilder.CreateIndex(
            name: "ix_home_page_content_id_published_revision_id",
            schema: "internal",
            table: "home_page_content",
            columns: new[] { "id", "published_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contact_page_content_id_published_revision_id",
            schema: "internal",
            table: "contact_page_content",
            columns: new[] { "id", "published_revision_id" });
    }
}
