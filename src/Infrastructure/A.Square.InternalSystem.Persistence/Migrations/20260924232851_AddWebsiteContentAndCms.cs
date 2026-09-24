using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddWebsiteContentAndCms : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "content_authorization_audit_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                actor_tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                actor_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                subject_kind = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                subject_id = table.Column<Guid>(type: "uuid", nullable: false),
                revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                result = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                correlation_id = table.Column<Guid>(type: "uuid", nullable: true),
                detail_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_content_authorization_audit_events", x => x.id);
                table.CheckConstraint("ck_content_authorization_audit_events_result", "result IN ('Succeeded', 'Rejected', 'Failed')");
            });

        migrationBuilder.CreateTable(
            name: "content_baseline_applications",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                baseline_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                content_checksum = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                applied_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                system_actor_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                migration_correlation_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_content_baseline_applications", x => x.id);
                table.CheckConstraint("ck_content_baseline_applications_content_checksum", "content_checksum ~ '^[0-9a-f]{64}$'");
                table.CheckConstraint("ck_content_baseline_applications_system_actor_code", "system_actor_code = 'wp14-baseline-migration'");
            });

        migrationBuilder.CreateTable(
            name: "portfolio_items",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                details = table.Column<string>(type: "text", nullable: false),
                external_url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                completed_on = table.Column<DateOnly>(type: "date", nullable: true),
                is_featured = table.Column<bool>(type: "boolean", nullable: false),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_portfolio_items", x => x.id);
                table.CheckConstraint("ck_portfolio_items_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_portfolio_items_external_url_https", "external_url IS NULL OR external_url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$'");
                table.ForeignKey(
                    name: "fk_portfolio_items_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "portfolio_media",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                portfolio_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                storage_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                media_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                alt_text = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_portfolio_media", x => x.id);
                table.CheckConstraint("ck_portfolio_media_display_order_nonnegative", "display_order >= 0");
                table.ForeignKey(
                    name: "fk_portfolio_media_portfolio_items_portfolio_item_id",
                    column: x => x.portfolio_item_id,
                    principalSchema: "internal",
                    principalTable: "portfolio_items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "company_profile",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                tagline = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                definition = table.Column<string>(type: "text", nullable: false),
                story = table.Column<string>(type: "text", nullable: false),
                mission = table.Column<string>(type: "text", nullable: true),
                vision = table.Column<string>(type: "text", nullable: true),
                values_json = table.Column<string>(type: "jsonb", nullable: true),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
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
                table.PrimaryKey("pk_company_profile", x => x.id);
                table.CheckConstraint("ck_company_profile_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_company_profile_values_json_array", "values_json IS NULL OR jsonb_typeof(values_json) = 'array'");
            });

        migrationBuilder.CreateTable(
            name: "company_profile_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                company_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                tagline = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                definition = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                story = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: false),
                vision = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_company_profile_revisions", x => x.id);
                table.UniqueConstraint("ak_company_profile_revisions_company_profile_id_id", x => new { x.company_profile_id, x.id });
                table.CheckConstraint("ck_company_profile_revisions_schema_version", "schema_version >= 1");
                table.ForeignKey(
                    name: "fk_company_profile_revisions_company_profile_company_profile_id",
                    column: x => x.company_profile_id,
                    principalSchema: "internal",
                    principalTable: "company_profile",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "company_profile_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                company_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                company_profile_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("pk_company_profile_publication_events", x => x.id);
                table.UniqueConstraint("ak_company_profile_publication_events_root_revision_id", x => new { x.company_profile_id, x.company_profile_revision_id, x.id });
                table.CheckConstraint("ck_company_profile_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_company_profile_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_company_profile_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                table.ForeignKey(
                    name: "fk_company_profile_publication_events_revision",
                    columns: x => new { x.company_profile_id, x.company_profile_revision_id },
                    principalSchema: "internal",
                    principalTable: "company_profile_revisions",
                    principalColumns: new[] { "company_profile_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "company_value_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                company_profile_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_company_value_revisions", x => x.id);
                table.CheckConstraint("ck_company_value_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                table.CheckConstraint("ck_company_value_revisions_title_nonempty", "length(btrim(title)) > 0");
                table.ForeignKey(
                    name: "fk_company_value_revisions_company_profile_revisions_c_f56f2e5b",
                    column: x => x.company_profile_revision_id,
                    principalSchema: "internal",
                    principalTable: "company_profile_revisions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "contact_catalog_entries",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_catalog_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_catalog_entries", x => x.id);
                table.CheckConstraint("ck_contact_catalog_entries_display_order", "display_order >= 0 AND display_order < 1000000");
            });

        migrationBuilder.CreateTable(
            name: "contact_catalog_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_catalog_id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_catalog_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("pk_contact_catalog_publication_events", x => x.id);
                table.UniqueConstraint("ak_contact_catalog_publication_events_root_revision_id", x => new { x.contact_catalog_id, x.contact_catalog_revision_id, x.id });
                table.CheckConstraint("ck_contact_catalog_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_contact_catalog_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_contact_catalog_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
            });

        migrationBuilder.CreateTable(
            name: "contact_catalog_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_catalog_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_catalog_revisions", x => x.id);
                table.UniqueConstraint("ak_contact_catalog_revisions_contact_catalog_id_id", x => new { x.contact_catalog_id, x.id });
                table.CheckConstraint("ck_contact_catalog_revisions_schema_version", "schema_version >= 1");
            });

        migrationBuilder.CreateTable(
            name: "contact_catalogs",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                company_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("pk_contact_catalogs", x => x.id);
                table.CheckConstraint("ck_contact_catalogs_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.ForeignKey(
                    name: "fk_contact_catalogs_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "contact_catalog_revisions",
                    principalColumns: new[] { "contact_catalog_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_catalogs_company_profile_company_profile_id",
                    column: x => x.company_profile_id,
                    principalSchema: "internal",
                    principalTable: "company_profile",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_catalogs_published_event",
                    columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                    principalSchema: "internal",
                    principalTable: "contact_catalog_publication_events",
                    principalColumns: new[] { "contact_catalog_id", "contact_catalog_revision_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_catalogs_published_revision",
                    columns: x => new { x.id, x.published_revision_id },
                    principalSchema: "internal",
                    principalTable: "contact_catalog_revisions",
                    principalColumns: new[] { "contact_catalog_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "contact_channel_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_channel_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("pk_contact_channel_publication_events", x => x.id);
                table.UniqueConstraint("ak_contact_channel_publication_events_root_revision_id", x => new { x.contact_channel_id, x.contact_channel_revision_id, x.id });
                table.CheckConstraint("ck_contact_channel_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_contact_channel_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_contact_channel_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
            });

        migrationBuilder.CreateTable(
            name: "contact_channel_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                channel_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                value = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_channel_revisions", x => x.id);
                table.UniqueConstraint("ak_contact_channel_revisions_contact_channel_id_id", x => new { x.contact_channel_id, x.id });
                table.CheckConstraint("ck_contact_channel_revisions_channel_type", "channel_type IN ('email', 'phone', 'social', 'address')");
                table.CheckConstraint("ck_contact_channel_revisions_schema_version", "schema_version >= 1");
                table.CheckConstraint("ck_contact_channel_revisions_url_scheme", "url IS NULL OR (channel_type = 'email' AND url ~ '^mailto:[^[:space:][:cntrl:]]+$') OR (channel_type = 'phone' AND url ~ '^tel:[^[:space:][:cntrl:]]+$') OR (channel_type IN ('social', 'address') AND url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$')");
            });

        migrationBuilder.CreateTable(
            name: "contact_channels",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                company_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                canonical_channel_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                channel_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                value = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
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
                table.PrimaryKey("pk_contact_channels", x => x.id);
                table.CheckConstraint("ck_contact_channels_channel_type", "channel_type IN ('email', 'phone', 'social', 'address')");
                table.CheckConstraint("ck_contact_channels_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_contact_channels_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_contact_channels_url_scheme", "url IS NULL OR (channel_type = 'email' AND url ~ '^mailto:[^[:space:][:cntrl:]]+$') OR (channel_type = 'phone' AND url ~ '^tel:[^[:space:][:cntrl:]]+$') OR (channel_type IN ('social', 'address') AND url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$')");
                table.ForeignKey(
                    name: "fk_contact_channels_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "contact_channel_revisions",
                    principalColumns: new[] { "contact_channel_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_channels_company_profile_company_profile_id",
                    column: x => x.company_profile_id,
                    principalSchema: "internal",
                    principalTable: "company_profile",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_channels_published_event",
                    columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                    principalSchema: "internal",
                    principalTable: "contact_channel_publication_events",
                    principalColumns: new[] { "contact_channel_id", "contact_channel_revision_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_channels_published_revision",
                    columns: x => new { x.id, x.published_revision_id },
                    principalSchema: "internal",
                    principalTable: "contact_channel_revisions",
                    principalColumns: new[] { "contact_channel_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "contact_page_content",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                singleton_key = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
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
                table.PrimaryKey("pk_contact_page_content", x => x.id);
                table.CheckConstraint("ck_contact_page_content_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_contact_page_content_singleton_key", "singleton_key = 1");
            });

        migrationBuilder.CreateTable(
            name: "contact_page_content_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_page_content_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_page_content_revisions", x => x.id);
                table.UniqueConstraint("ak_contact_page_content_revisions_contact_page_content_id_id", x => new { x.contact_page_content_id, x.id });
                table.CheckConstraint("ck_contact_page_content_revisions_schema_version", "schema_version >= 1");
                table.ForeignKey(
                    name: "fk_contact_page_content_revisions_contact_page_content_7dbe1a70",
                    column: x => x.contact_page_content_id,
                    principalSchema: "internal",
                    principalTable: "contact_page_content",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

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
                table.PrimaryKey("pk_contact_page_publication_events", x => x.id);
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
            name: "contact_page_section_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                contact_page_content_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                section_kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                badge = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                subtitle = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                cta_label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                booking_title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                booking_description = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_contact_page_section_revisions", x => x.id);
                table.CheckConstraint("ck_contact_page_section_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                table.CheckConstraint("ck_contact_page_section_revisions_section_kind", "section_kind IN ('Hero', 'ServicePath', 'CareerPath', 'GeneralMeeting')");
                table.CheckConstraint("ck_contact_page_section_revisions_title_nonempty", "length(btrim(title)) > 0");
                table.ForeignKey(
                    name: "fk_contact_page_section_revisions_contact_page_content_c7d29a24",
                    column: x => x.contact_page_content_revision_id,
                    principalSchema: "internal",
                    principalTable: "contact_page_content_revisions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "department_catalog_entries",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_catalog_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_department_catalog_entries", x => x.id);
                table.CheckConstraint("ck_department_catalog_entries_display_order", "display_order >= 0 AND display_order < 1000000");
            });

        migrationBuilder.CreateTable(
            name: "department_catalog_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_catalog_id = table.Column<Guid>(type: "uuid", nullable: false),
                department_catalog_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("pk_department_catalog_publication_events", x => x.id);
                table.UniqueConstraint("ak_department_catalog_publication_events_root_revision_id", x => new { x.department_catalog_id, x.department_catalog_revision_id, x.id });
                table.CheckConstraint("ck_department_catalog_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_department_catalog_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_department_catalog_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
            });

        migrationBuilder.CreateTable(
            name: "department_catalog_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_catalog_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_department_catalog_revisions", x => x.id);
                table.UniqueConstraint("ak_department_catalog_revisions_department_catalog_id_id", x => new { x.department_catalog_id, x.id });
                table.CheckConstraint("ck_department_catalog_revisions_schema_version", "schema_version >= 1");
            });

        migrationBuilder.CreateTable(
            name: "department_catalogs",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                singleton_key = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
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
                table.PrimaryKey("pk_department_catalogs", x => x.id);
                table.CheckConstraint("ck_department_catalogs_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_department_catalogs_singleton_key", "singleton_key = 1");
                table.ForeignKey(
                    name: "fk_department_catalogs_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "department_catalog_revisions",
                    principalColumns: new[] { "department_catalog_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_department_catalogs_published_event",
                    columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                    principalSchema: "internal",
                    principalTable: "department_catalog_publication_events",
                    principalColumns: new[] { "department_catalog_id", "department_catalog_revision_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_department_catalogs_published_revision",
                    columns: x => new { x.id, x.published_revision_id },
                    principalSchema: "internal",
                    principalTable: "department_catalog_revisions",
                    principalColumns: new[] { "department_catalog_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "department_feature_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_department_feature_revisions", x => x.id);
                table.CheckConstraint("ck_department_feature_revisions_description_nonempty", "description IS NULL OR description ~ '[^[:space:]]'");
                table.CheckConstraint("ck_department_feature_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                table.CheckConstraint("ck_department_feature_revisions_title_nonempty", "length(btrim(title)) > 0");
            });

        migrationBuilder.CreateTable(
            name: "department_publication_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                department_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("pk_department_publication_events", x => x.id);
                table.UniqueConstraint("ak_department_publication_events_root_revision_id", x => new { x.department_id, x.department_revision_id, x.id });
                table.CheckConstraint("ck_department_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_department_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_department_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
            });

        migrationBuilder.CreateTable(
            name: "department_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                summary = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                description = table.Column<string>(type: "character varying(16000)", maxLength: 16000, nullable: false),
                tagline = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                short_description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                listing_title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                listing_body = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: true),
                leadership_paragraph = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_department_revisions", x => x.id);
                table.UniqueConstraint("ak_department_revisions_department_id_id", x => new { x.department_id, x.id });
                table.CheckConstraint("ck_department_revisions_schema_version", "schema_version >= 1");
            });

        migrationBuilder.CreateTable(
            name: "website_departments",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_department_id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                public_route_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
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
                table.PrimaryKey("pk_website_departments", x => x.id);
                table.CheckConstraint("ck_website_departments_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_website_departments_public_route_key", "public_route_key IN ('it', 'marketing', 'event-planning')");
                table.CheckConstraint("ck_website_departments_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_website_departments_slug_kebab", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
                table.ForeignKey(
                    name: "fk_website_departments_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "department_revisions",
                    principalColumns: new[] { "department_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_website_departments_organization_department",
                    column: x => x.organization_department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_website_departments_published_event",
                    columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                    principalSchema: "internal",
                    principalTable: "department_publication_events",
                    principalColumns: new[] { "department_id", "department_revision_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_website_departments_published_revision",
                    columns: x => new { x.id, x.published_revision_id },
                    principalSchema: "internal",
                    principalTable: "department_revisions",
                    principalColumns: new[] { "department_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "home_content_block_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                home_page_content_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                block_kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                description = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_home_content_block_revisions", x => x.id);
                table.CheckConstraint("ck_home_content_block_revisions_block_kind", "block_kind IN ('Mission', 'Ecosystem', 'GivingBack', 'CallToAction')");
                table.CheckConstraint("ck_home_content_block_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                table.CheckConstraint("ck_home_content_block_revisions_title_nonempty", "length(btrim(title)) > 0");
            });

        migrationBuilder.CreateTable(
            name: "home_page_content",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                singleton_key = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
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
                table.PrimaryKey("pk_home_page_content", x => x.id);
                table.CheckConstraint("ck_home_page_content_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_home_page_content_singleton_key", "singleton_key = 1");
            });

        migrationBuilder.CreateTable(
            name: "home_page_content_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                home_page_content_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                hero_headline = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                hero_body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_home_page_content_revisions", x => x.id);
                table.UniqueConstraint("ak_home_page_content_revisions_home_page_content_id_id", x => new { x.home_page_content_id, x.id });
                table.CheckConstraint("ck_home_page_content_revisions_schema_version", "schema_version >= 1");
                table.ForeignKey(
                    name: "fk_home_page_content_revisions_home_page_content_home__33cc60f6",
                    column: x => x.home_page_content_id,
                    principalSchema: "internal",
                    principalTable: "home_page_content",
                    principalColumn: "id",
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
                table.PrimaryKey("pk_home_page_publication_events", x => x.id);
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

        migrationBuilder.CreateTable(
            name: "legal_document_paragraph_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                legal_document_section_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_legal_document_paragraph_revisions", x => x.id);
                table.CheckConstraint("ck_legal_document_paragraph_revisions_text_nonempty", "length(btrim(text)) > 0");
            });

        migrationBuilder.CreateTable(
            name: "legal_document_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                legal_document_id = table.Column<Guid>(type: "uuid", nullable: false),
                schema_version = table.Column<int>(type: "integer", nullable: false),
                content_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                eyebrow = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                introduction = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                last_updated_label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_legal_document_revisions", x => x.id);
                table.UniqueConstraint("ak_legal_document_revisions_legal_document_id_id", x => new { x.legal_document_id, x.id });
                table.CheckConstraint("ck_legal_document_revisions_schema_version", "schema_version >= 1");
                table.CheckConstraint("ck_legal_document_revisions_title_nonempty", "length(btrim(title)) > 0");
            });

        migrationBuilder.CreateTable(
            name: "legal_document_section_revisions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                legal_document_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_legal_document_section_revisions", x => x.id);
                table.CheckConstraint("ck_legal_document_section_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                table.CheckConstraint("ck_legal_document_section_revisions_title_nonempty", "length(btrim(title)) > 0");
                table.ForeignKey(
                    name: "fk_legal_document_section_revisions_legal_document_rev_118ad4ec",
                    column: x => x.legal_document_revision_id,
                    principalSchema: "internal",
                    principalTable: "legal_document_revisions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "legal_documents",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                is_published = table.Column<bool>(type: "boolean", nullable: false),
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
                table.PrimaryKey("pk_legal_documents", x => x.id);
                table.CheckConstraint("ck_legal_documents_kind", "kind IN ('Privacy', 'TermsAndConditions', 'PoliciesAndTerms')");
                table.CheckConstraint("ck_legal_documents_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.ForeignKey(
                    name: "fk_legal_documents_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "legal_document_revisions",
                    principalColumns: new[] { "legal_document_id", "id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_legal_documents_published_revision",
                    columns: x => new { x.id, x.published_revision_id },
                    principalSchema: "internal",
                    principalTable: "legal_document_revisions",
                    principalColumns: new[] { "legal_document_id", "id" },
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_company_profile_id_active_draft_revision_id",
            schema: "internal",
            table: "company_profile",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_company_profile_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "company_profile",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ux_company_profile_single_published",
            schema: "internal",
            table: "company_profile",
            column: "is_published",
            unique: true,
            filter: "is_published = true");

        migrationBuilder.CreateIndex(
            name: "ux_company_profile_publication_events_baseline",
            schema: "internal",
            table: "company_profile_publication_events",
            columns: new[] { "company_profile_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ux_company_value_revisions_revision_display_order",
            schema: "internal",
            table: "company_value_revisions",
            columns: new[] { "company_profile_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_contact_catalog_entries_contact_channel_id",
            schema: "internal",
            table: "contact_catalog_entries",
            column: "contact_channel_id");

        migrationBuilder.CreateIndex(
            name: "ux_contact_catalog_entries_revision_channel",
            schema: "internal",
            table: "contact_catalog_entries",
            columns: new[] { "contact_catalog_revision_id", "contact_channel_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_contact_catalog_entries_revision_display_order",
            schema: "internal",
            table: "contact_catalog_entries",
            columns: new[] { "contact_catalog_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_contact_catalog_publication_events_baseline",
            schema: "internal",
            table: "contact_catalog_publication_events",
            columns: new[] { "contact_catalog_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ix_contact_catalogs_id_active_draft_revision_id",
            schema: "internal",
            table: "contact_catalogs",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contact_catalogs_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "contact_catalogs",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ux_contact_catalogs_company_profile_id",
            schema: "internal",
            table: "contact_catalogs",
            column: "company_profile_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_contact_channel_publication_events_baseline",
            schema: "internal",
            table: "contact_channel_publication_events",
            columns: new[] { "contact_channel_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ix_contact_channels_id_active_draft_revision_id",
            schema: "internal",
            table: "contact_channels",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contact_channels_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "contact_channels",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contact_channels_profile_public_order",
            schema: "internal",
            table: "contact_channels",
            columns: new[] { "company_profile_id", "is_published", "display_order" });

        migrationBuilder.CreateIndex(
            name: "ux_contact_channels_canonical_channel_key",
            schema: "internal",
            table: "contact_channels",
            column: "canonical_channel_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_contact_page_content_id_active_draft_revision_id",
            schema: "internal",
            table: "contact_page_content",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_contact_page_content_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "contact_page_content",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ux_contact_page_content_singleton_key",
            schema: "internal",
            table: "contact_page_content",
            column: "singleton_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_contact_page_publication_events_baseline",
            schema: "internal",
            table: "contact_page_publication_events",
            columns: new[] { "contact_page_content_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ux_contact_page_section_revisions_revision_display_order",
            schema: "internal",
            table: "contact_page_section_revisions",
            columns: new[] { "contact_page_content_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_contact_page_section_revisions_revision_section_kind",
            schema: "internal",
            table: "contact_page_section_revisions",
            columns: new[] { "contact_page_content_revision_id", "section_kind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_content_baseline_applications_baseline_id",
            schema: "internal",
            table: "content_baseline_applications",
            column: "baseline_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_department_catalog_entries_department_id",
            schema: "internal",
            table: "department_catalog_entries",
            column: "department_id");

        migrationBuilder.CreateIndex(
            name: "ux_department_catalog_entries_revision_department",
            schema: "internal",
            table: "department_catalog_entries",
            columns: new[] { "department_catalog_revision_id", "department_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_department_catalog_entries_revision_display_order",
            schema: "internal",
            table: "department_catalog_entries",
            columns: new[] { "department_catalog_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_department_catalog_publication_events_baseline",
            schema: "internal",
            table: "department_catalog_publication_events",
            columns: new[] { "department_catalog_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ix_department_catalogs_id_active_draft_revision_id",
            schema: "internal",
            table: "department_catalogs",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_department_catalogs_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "department_catalogs",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ux_department_catalogs_singleton_key",
            schema: "internal",
            table: "department_catalogs",
            column: "singleton_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_department_feature_revisions_revision_display_order",
            schema: "internal",
            table: "department_feature_revisions",
            columns: new[] { "department_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_department_publication_events_baseline",
            schema: "internal",
            table: "department_publication_events",
            columns: new[] { "department_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ux_home_content_block_revisions_revision_block_kind",
            schema: "internal",
            table: "home_content_block_revisions",
            columns: new[] { "home_page_content_revision_id", "block_kind" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_home_content_block_revisions_revision_display_order",
            schema: "internal",
            table: "home_content_block_revisions",
            columns: new[] { "home_page_content_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_home_page_content_id_active_draft_revision_id",
            schema: "internal",
            table: "home_page_content",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_home_page_content_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "home_page_content",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ux_home_page_content_singleton_key",
            schema: "internal",
            table: "home_page_content",
            column: "singleton_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_home_page_publication_events_baseline",
            schema: "internal",
            table: "home_page_publication_events",
            columns: new[] { "home_page_content_id", "baseline_id" },
            unique: true,
            filter: "actor_kind = 'SystemBaseline'");

        migrationBuilder.CreateIndex(
            name: "ux_legal_document_paragraph_revisions_section_display_order",
            schema: "internal",
            table: "legal_document_paragraph_revisions",
            columns: new[] { "legal_document_section_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_legal_document_section_revisions_revision_display_order",
            schema: "internal",
            table: "legal_document_section_revisions",
            columns: new[] { "legal_document_revision_id", "display_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_legal_documents_id_active_draft_revision_id",
            schema: "internal",
            table: "legal_documents",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_legal_documents_id_published_revision_id",
            schema: "internal",
            table: "legal_documents",
            columns: new[] { "id", "published_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ux_legal_documents_kind",
            schema: "internal",
            table: "legal_documents",
            column: "kind",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_portfolio_items_department_id_is_published_display_order",
            schema: "internal",
            table: "portfolio_items",
            columns: new[] { "department_id", "is_published", "display_order" });

        migrationBuilder.CreateIndex(
            name: "ix_portfolio_media_item_id_display_order",
            schema: "internal",
            table: "portfolio_media",
            columns: new[] { "portfolio_item_id", "display_order" });

        migrationBuilder.CreateIndex(
            name: "ix_website_departments_id_active_draft_revision_id",
            schema: "internal",
            table: "website_departments",
            columns: new[] { "id", "active_draft_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ix_website_departments_id_published_revision_id_published_event_id",
            schema: "internal",
            table: "website_departments",
            columns: new[] { "id", "published_revision_id", "published_event_id" });

        migrationBuilder.CreateIndex(
            name: "ix_website_departments_is_published_display_order",
            schema: "internal",
            table: "website_departments",
            columns: new[] { "is_published", "display_order" });

        migrationBuilder.CreateIndex(
            name: "ix_website_departments_slug",
            schema: "internal",
            table: "website_departments",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_website_departments_organization_department_id",
            schema: "internal",
            table: "website_departments",
            column: "organization_department_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_website_departments_public_route_key",
            schema: "internal",
            table: "website_departments",
            column: "public_route_key",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "fk_company_profile_active_draft_revision",
            schema: "internal",
            table: "company_profile",
            columns: new[] { "id", "active_draft_revision_id" },
            principalSchema: "internal",
            principalTable: "company_profile_revisions",
            principalColumns: new[] { "company_profile_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_company_profile_published_revision",
            schema: "internal",
            table: "company_profile",
            columns: new[] { "id", "published_revision_id" },
            principalSchema: "internal",
            principalTable: "company_profile_revisions",
            principalColumns: new[] { "company_profile_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_company_profile_published_event",
            schema: "internal",
            table: "company_profile",
            columns: new[] { "id", "published_revision_id", "published_event_id" },
            principalSchema: "internal",
            principalTable: "company_profile_publication_events",
            principalColumns: new[] { "company_profile_id", "company_profile_revision_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_catalog_entries_contact_catalog_revisions_c_f92458a2",
            schema: "internal",
            table: "contact_catalog_entries",
            column: "contact_catalog_revision_id",
            principalSchema: "internal",
            principalTable: "contact_catalog_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_catalog_entries_contact_channels_contact_channel_id",
            schema: "internal",
            table: "contact_catalog_entries",
            column: "contact_channel_id",
            principalSchema: "internal",
            principalTable: "contact_channels",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_catalog_publication_events_revision",
            schema: "internal",
            table: "contact_catalog_publication_events",
            columns: new[] { "contact_catalog_id", "contact_catalog_revision_id" },
            principalSchema: "internal",
            principalTable: "contact_catalog_revisions",
            principalColumns: new[] { "contact_catalog_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_catalog_revisions_contact_catalogs_contact__11baeb83",
            schema: "internal",
            table: "contact_catalog_revisions",
            column: "contact_catalog_id",
            principalSchema: "internal",
            principalTable: "contact_catalogs",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_channel_publication_events_revision",
            schema: "internal",
            table: "contact_channel_publication_events",
            columns: new[] { "contact_channel_id", "contact_channel_revision_id" },
            principalSchema: "internal",
            principalTable: "contact_channel_revisions",
            principalColumns: new[] { "contact_channel_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_channel_revisions_contact_channels_contact__23796ae4",
            schema: "internal",
            table: "contact_channel_revisions",
            column: "contact_channel_id",
            principalSchema: "internal",
            principalTable: "contact_channels",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_page_content_active_draft_revision",
            schema: "internal",
            table: "contact_page_content",
            columns: new[] { "id", "active_draft_revision_id" },
            principalSchema: "internal",
            principalTable: "contact_page_content_revisions",
            principalColumns: new[] { "contact_page_content_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_contact_page_content_published_revision",
            schema: "internal",
            table: "contact_page_content",
            columns: new[] { "id", "published_revision_id" },
            principalSchema: "internal",
            principalTable: "contact_page_content_revisions",
            principalColumns: new[] { "contact_page_content_id", "id" },
            onDelete: ReferentialAction.Restrict);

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
            name: "fk_department_catalog_entries_department_catalog_revis_81e0ec4d",
            schema: "internal",
            table: "department_catalog_entries",
            column: "department_catalog_revision_id",
            principalSchema: "internal",
            principalTable: "department_catalog_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_department_catalog_entries_website_departments_department_id",
            schema: "internal",
            table: "department_catalog_entries",
            column: "department_id",
            principalSchema: "internal",
            principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_department_catalog_publication_events_revision",
            schema: "internal",
            table: "department_catalog_publication_events",
            columns: new[] { "department_catalog_id", "department_catalog_revision_id" },
            principalSchema: "internal",
            principalTable: "department_catalog_revisions",
            principalColumns: new[] { "department_catalog_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_department_catalog_revisions_department_catalogs_de_14c8311f",
            schema: "internal",
            table: "department_catalog_revisions",
            column: "department_catalog_id",
            principalSchema: "internal",
            principalTable: "department_catalogs",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_department_feature_revisions_department_revisions_d_f2918918",
            schema: "internal",
            table: "department_feature_revisions",
            column: "department_revision_id",
            principalSchema: "internal",
            principalTable: "department_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_department_publication_events_revision",
            schema: "internal",
            table: "department_publication_events",
            columns: new[] { "department_id", "department_revision_id" },
            principalSchema: "internal",
            principalTable: "department_revisions",
            principalColumns: new[] { "department_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_department_revisions_website_departments_department_id",
            schema: "internal",
            table: "department_revisions",
            column: "department_id",
            principalSchema: "internal",
            principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_home_content_block_revisions_home_page_content_revi_3c5bd3bd",
            schema: "internal",
            table: "home_content_block_revisions",
            column: "home_page_content_revision_id",
            principalSchema: "internal",
            principalTable: "home_page_content_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_home_page_content_active_draft_revision",
            schema: "internal",
            table: "home_page_content",
            columns: new[] { "id", "active_draft_revision_id" },
            principalSchema: "internal",
            principalTable: "home_page_content_revisions",
            principalColumns: new[] { "home_page_content_id", "id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_home_page_content_published_revision",
            schema: "internal",
            table: "home_page_content",
            columns: new[] { "id", "published_revision_id" },
            principalSchema: "internal",
            principalTable: "home_page_content_revisions",
            principalColumns: new[] { "home_page_content_id", "id" },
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

        migrationBuilder.AddForeignKey(
            name: "fk_legal_document_paragraph_revisions_legal_document_s_c480d113",
            schema: "internal",
            table: "legal_document_paragraph_revisions",
            column: "legal_document_section_revision_id",
            principalSchema: "internal",
            principalTable: "legal_document_section_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "fk_legal_document_revisions_legal_documents_legal_document_id",
            schema: "internal",
            table: "legal_document_revisions",
            column: "legal_document_id",
            principalSchema: "internal",
            principalTable: "legal_documents",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        // Hand-added (D-033): published revisions, publication events and the authorization audit are immutable
        // history (SQLSTATE ASQ01). The function is created by the Services step.
        string[] immutableContentTables =
        [
            "company_profile_revisions",
            "home_content_block_revisions",
            "home_page_content_revisions",
            "company_value_revisions",
            "department_revisions",
            "department_feature_revisions",
            "contact_channel_revisions",
            "department_catalog_revisions",
            "department_catalog_entries",
            "contact_catalog_revisions",
            "contact_catalog_entries",
            "contact_page_content_revisions",
            "contact_page_section_revisions",
            "legal_document_revisions",
            "legal_document_section_revisions",
            "legal_document_paragraph_revisions",
            "company_profile_publication_events",
            "department_publication_events",
            "contact_channel_publication_events",
            "department_catalog_publication_events",
            "contact_catalog_publication_events",
            "content_authorization_audit_events",
        ];

        foreach (var table in immutableContentTables)
        {
            migrationBuilder.Sql(
                $"""
                CREATE TRIGGER trg_{table}_immutable
                BEFORE UPDATE OR DELETE ON internal.{table}
                FOR EACH ROW
                EXECUTE FUNCTION internal.asq_forbid_mutation_of_immutable_history();
                """);
        }

        // Hand-added (D-033): deterministic website department roots (IDs preserved from PublicApi), each owned by
        // the matching Organization department seeded in InitialInternalFoundation.
        var seededAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        migrationBuilder.InsertData(
            schema: "internal",
            table: "website_departments",
            columns: new[]
            {
                "id", "organization_department_id", "name", "slug", "public_route_key", "summary", "description",
                "is_published", "display_order", "active_draft_revision_id", "published_revision_id",
                "published_event_id", "is_archived", "row_version", "created_at", "updated_at"
            },
            values: new object[,]
            {
                {
                    new Guid("11111111-1111-1111-1111-111111111101"),
                    new Guid("10000000-0000-0000-0000-000000000001"),
                    "IT Solutions", "it-solutions", "it",
                    "Technology solutions that help organizations plan, build, and operate digital products.",
                    "IT Solutions delivers software, infrastructure, and digital product capabilities for A Square clients.",
                    false, 1, null, null, null, false, new Guid("22222222-2222-2222-2222-222222222201"), seededAt, seededAt
                },
                {
                    new Guid("11111111-1111-1111-1111-111111111102"),
                    new Guid("10000000-0000-0000-0000-000000000003"),
                    "Event Coordination", "event-coordination", "event-planning",
                    "End-to-end coordination for campus and professional events with clear delivery ownership.",
                    "Event Coordination plans and executes events with reliable logistics, staffing, and client communication.",
                    false, 2, null, null, null, false, new Guid("22222222-2222-2222-2222-222222222202"), seededAt, seededAt
                },
                {
                    new Guid("11111111-1111-1111-1111-111111111103"),
                    new Guid("10000000-0000-0000-0000-000000000002"),
                    "Marketing", "marketing", "marketing",
                    "Brand, content, and campaign support that communicates A Square capabilities clearly.",
                    "Marketing produces approved public messaging, campaigns, and content that support client discovery.",
                    false, 3, null, null, null, false, new Guid("22222222-2222-2222-2222-222222222203"), seededAt, seededAt
                },
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_company_profile_active_draft_revision",
            schema: "internal",
            table: "company_profile");

        migrationBuilder.DropForeignKey(
            name: "fk_company_profile_published_revision",
            schema: "internal",
            table: "company_profile");

        migrationBuilder.DropForeignKey(
            name: "fk_company_profile_publication_events_revision",
            schema: "internal",
            table: "company_profile_publication_events");

        migrationBuilder.DropForeignKey(
            name: "fk_company_profile_published_event",
            schema: "internal",
            table: "company_profile");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_catalogs_company_profile_company_profile_id",
            schema: "internal",
            table: "contact_catalogs");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_channels_company_profile_company_profile_id",
            schema: "internal",
            table: "contact_channels");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_catalog_publication_events_revision",
            schema: "internal",
            table: "contact_catalog_publication_events");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_catalogs_active_draft_revision",
            schema: "internal",
            table: "contact_catalogs");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_catalogs_published_revision",
            schema: "internal",
            table: "contact_catalogs");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_channel_revisions_contact_channels_contact__23796ae4",
            schema: "internal",
            table: "contact_channel_revisions");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_page_content_active_draft_revision",
            schema: "internal",
            table: "contact_page_content");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_page_content_published_revision",
            schema: "internal",
            table: "contact_page_content");

        migrationBuilder.DropForeignKey(
            name: "fk_contact_page_publication_events_revision",
            schema: "internal",
            table: "contact_page_publication_events");

        migrationBuilder.DropForeignKey(
            name: "fk_department_catalog_publication_events_revision",
            schema: "internal",
            table: "department_catalog_publication_events");

        migrationBuilder.DropForeignKey(
            name: "fk_department_catalogs_active_draft_revision",
            schema: "internal",
            table: "department_catalogs");

        migrationBuilder.DropForeignKey(
            name: "fk_department_catalogs_published_revision",
            schema: "internal",
            table: "department_catalogs");

        migrationBuilder.DropForeignKey(
            name: "fk_department_revisions_website_departments_department_id",
            schema: "internal",
            table: "department_revisions");

        migrationBuilder.DropForeignKey(
            name: "fk_home_page_content_active_draft_revision",
            schema: "internal",
            table: "home_page_content");

        migrationBuilder.DropForeignKey(
            name: "fk_home_page_content_published_revision",
            schema: "internal",
            table: "home_page_content");

        migrationBuilder.DropForeignKey(
            name: "fk_home_page_publication_events_revision",
            schema: "internal",
            table: "home_page_publication_events");

        migrationBuilder.DropForeignKey(
            name: "fk_legal_document_revisions_legal_documents_legal_document_id",
            schema: "internal",
            table: "legal_document_revisions");

        migrationBuilder.DropTable(
            name: "company_value_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_catalog_entries",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_page_section_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "content_authorization_audit_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "content_baseline_applications",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_catalog_entries",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_feature_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "home_content_block_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "legal_document_paragraph_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "portfolio_media",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "legal_document_section_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "portfolio_items",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "company_profile_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "company_profile_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "company_profile",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_catalog_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_catalogs",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_catalog_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_channels",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_channel_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_channel_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_page_content_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_page_content",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "contact_page_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_catalog_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_catalogs",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_catalog_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "website_departments",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "home_page_content_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "home_page_content",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "home_page_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "legal_documents",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "legal_document_revisions",
            schema: "internal");
    }
}
