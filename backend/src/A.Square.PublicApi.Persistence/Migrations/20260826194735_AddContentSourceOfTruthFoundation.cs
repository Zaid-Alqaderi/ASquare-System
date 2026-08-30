using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.PublicApi.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContentSourceOfTruthFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "active_draft_revision_id",
                table: "services",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_archived",
                table: "services",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "published_event_id",
                table: "services",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "published_revision_id",
                table: "services",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "services",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<Guid>(
                name: "active_draft_revision_id",
                table: "departments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_archived",
                table: "departments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "public_route_key",
                table: "departments",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "published_event_id",
                table: "departments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "published_revision_id",
                table: "departments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "departments",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<Guid>(
                name: "active_draft_revision_id",
                table: "contact_channels",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "canonical_channel_key",
                table: "contact_channels",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "created_at",
                table: "contact_channels",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_archived",
                table: "contact_channels",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "published_event_id",
                table: "contact_channels",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "published_revision_id",
                table: "contact_channels",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "contact_channels",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "updated_at",
                table: "contact_channels",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "active_draft_revision_id",
                table: "company_profile",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_archived",
                table: "company_profile",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "published_event_id",
                table: "company_profile",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "published_revision_id",
                table: "company_profile",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "row_version",
                table: "company_profile",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "company_profile_revisions",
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
                    home_hero_headline = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    home_hero_body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_profile_revisions", x => x.id);
                    table.UniqueConstraint("ak_company_profile_revisions_company_profile_id_id", x => new { x.company_profile_id, x.id });
                    table.CheckConstraint("ck_company_profile_revisions_schema_version", "schema_version >= 1");
                    table.ForeignKey(
                        name: "FK_company_profile_revisions_company_profile_company_profile_id",
                        column: x => x.company_profile_id,
                        principalTable: "company_profile",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contact_channel_revisions",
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
                    table.PrimaryKey("PK_contact_channel_revisions", x => x.id);
                    table.UniqueConstraint("ak_contact_channel_revisions_contact_channel_id_id", x => new { x.contact_channel_id, x.id });
                    table.CheckConstraint("ck_contact_channel_revisions_channel_type", "channel_type IN ('email', 'phone', 'social', 'address')");
                    table.CheckConstraint("ck_contact_channel_revisions_schema_version", "schema_version >= 1");
                    table.CheckConstraint("ck_contact_channel_revisions_url_scheme", "url IS NULL OR (channel_type = 'email' AND url ~ '^mailto:[^[:space:][:cntrl:]]+$') OR (channel_type = 'phone' AND url ~ '^tel:[^[:space:][:cntrl:]]+$') OR (channel_type IN ('social', 'address') AND url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$')");
                    table.ForeignKey(
                        name: "FK_contact_channel_revisions_contact_channels_contact_channel_~",
                        column: x => x.contact_channel_id,
                        principalTable: "contact_channels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "content_authorization_audit_events",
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
                    table.PrimaryKey("PK_content_authorization_audit_events", x => x.id);
                    table.CheckConstraint("ck_content_authorization_audit_events_result", "result IN ('Succeeded', 'Rejected', 'Failed')");
                });

            migrationBuilder.CreateTable(
                name: "content_baseline_applications",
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
                    table.PrimaryKey("PK_content_baseline_applications", x => x.id);
                    table.CheckConstraint("ck_content_baseline_applications_content_checksum", "content_checksum ~ '^[0-9a-f]{64}$'");
                    table.CheckConstraint("ck_content_baseline_applications_system_actor_code", "system_actor_code = 'wp14-baseline-migration'");
                });

            migrationBuilder.CreateTable(
                name: "department_revisions",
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
                    leadership_paragraph = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_object_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_department_revisions", x => x.id);
                    table.UniqueConstraint("ak_department_revisions_department_id_id", x => new { x.department_id, x.id });
                    table.CheckConstraint("ck_department_revisions_schema_version", "schema_version >= 1");
                    table.ForeignKey(
                        name: "FK_department_revisions_departments_department_id",
                        column: x => x.department_id,
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "entra_role_assignment_audit_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    entra_event_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    event_timestamp = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_object_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    target_object_id = table.Column<Guid>(type: "uuid", nullable: true),
                    target_object_type = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    group_or_role_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operation = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    old_membership_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    new_membership_json = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    result_status = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    correlation_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    raw_event_checksum = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ingested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_entra_role_assignment_audit_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "service_revisions",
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
                    table.PrimaryKey("PK_service_revisions", x => x.id);
                    table.UniqueConstraint("ak_service_revisions_service_id_id", x => new { x.service_id, x.id });
                    table.CheckConstraint("ck_service_revisions_schema_version", "schema_version >= 1");
                    table.CheckConstraint("ck_service_revisions_title_nonempty", "length(btrim(title)) > 0");
                    table.ForeignKey(
                        name: "FK_service_revisions_services_service_id",
                        column: x => x.service_id,
                        principalTable: "services",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "company_profile_publication_events",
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
                    table.PrimaryKey("PK_company_profile_publication_events", x => x.id);
                    table.UniqueConstraint("ak_company_profile_publication_events_root_revision_id", x => new { x.company_profile_id, x.company_profile_revision_id, x.id });
                    table.CheckConstraint("ck_company_profile_publication_events_actor", "(\r\n  (\r\n    actor_kind = 'Human'\r\n    AND entra_tenant_id IS NOT NULL\r\n    AND actor_object_id IS NOT NULL\r\n    AND system_actor_code IS NULL\r\n    AND baseline_id IS NULL\r\n    AND baseline_payload_sha256 IS NULL\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n  OR\r\n  (\r\n    actor_kind = 'SystemBaseline'\r\n    AND entra_tenant_id IS NULL\r\n    AND actor_object_id IS NULL\r\n    AND system_actor_code = 'wp14-baseline-migration'\r\n    AND baseline_id IS NOT NULL\r\n    AND baseline_payload_sha256 IS NOT NULL\r\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n)");
                    table.CheckConstraint("ck_company_profile_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                    table.CheckConstraint("ck_company_profile_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_company_profile_publication_events_revision",
                        columns: x => new { x.company_profile_id, x.company_profile_revision_id },
                        principalTable: "company_profile_revisions",
                        principalColumns: new[] { "company_profile_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "company_value_revisions",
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
                    table.PrimaryKey("PK_company_value_revisions", x => x.id);
                    table.CheckConstraint("ck_company_value_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                    table.CheckConstraint("ck_company_value_revisions_title_nonempty", "length(btrim(title)) > 0");
                    table.ForeignKey(
                        name: "FK_company_value_revisions_company_profile_revisions_company_p~",
                        column: x => x.company_profile_revision_id,
                        principalTable: "company_profile_revisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "home_content_block_revisions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_profile_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    block_kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    title = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    description = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_home_content_block_revisions", x => x.id);
                    table.CheckConstraint("ck_home_content_block_revisions_block_kind", "block_kind IN ('Mission', 'Ecosystem', 'GivingBack', 'CallToAction')");
                    table.CheckConstraint("ck_home_content_block_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                    table.CheckConstraint("ck_home_content_block_revisions_title_nonempty", "length(btrim(title)) > 0");
                    table.ForeignKey(
                        name: "FK_home_content_block_revisions_company_profile_revisions_comp~",
                        column: x => x.company_profile_revision_id,
                        principalTable: "company_profile_revisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contact_channel_publication_events",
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
                    table.PrimaryKey("PK_contact_channel_publication_events", x => x.id);
                    table.UniqueConstraint("ak_contact_channel_publication_events_root_revision_id", x => new { x.contact_channel_id, x.contact_channel_revision_id, x.id });
                    table.CheckConstraint("ck_contact_channel_publication_events_actor", "(\r\n  (\r\n    actor_kind = 'Human'\r\n    AND entra_tenant_id IS NOT NULL\r\n    AND actor_object_id IS NOT NULL\r\n    AND system_actor_code IS NULL\r\n    AND baseline_id IS NULL\r\n    AND baseline_payload_sha256 IS NULL\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n  OR\r\n  (\r\n    actor_kind = 'SystemBaseline'\r\n    AND entra_tenant_id IS NULL\r\n    AND actor_object_id IS NULL\r\n    AND system_actor_code = 'wp14-baseline-migration'\r\n    AND baseline_id IS NOT NULL\r\n    AND baseline_payload_sha256 IS NOT NULL\r\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n)");
                    table.CheckConstraint("ck_contact_channel_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                    table.CheckConstraint("ck_contact_channel_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_contact_channel_publication_events_revision",
                        columns: x => new { x.contact_channel_id, x.contact_channel_revision_id },
                        principalTable: "contact_channel_revisions",
                        principalColumns: new[] { "contact_channel_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "department_feature_revisions",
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
                    table.PrimaryKey("PK_department_feature_revisions", x => x.id);
                    table.CheckConstraint("ck_department_feature_revisions_description_nonempty", "description IS NULL OR description ~ '[^[:space:]]'");
                    table.CheckConstraint("ck_department_feature_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                    table.CheckConstraint("ck_department_feature_revisions_title_nonempty", "length(btrim(title)) > 0");
                    table.ForeignKey(
                        name: "FK_department_feature_revisions_department_revisions_departmen~",
                        column: x => x.department_revision_id,
                        principalTable: "department_revisions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "department_publication_events",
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
                    table.PrimaryKey("PK_department_publication_events", x => x.id);
                    table.UniqueConstraint("ak_department_publication_events_root_revision_id", x => new { x.department_id, x.department_revision_id, x.id });
                    table.CheckConstraint("ck_department_publication_events_actor", "(\r\n  (\r\n    actor_kind = 'Human'\r\n    AND entra_tenant_id IS NOT NULL\r\n    AND actor_object_id IS NOT NULL\r\n    AND system_actor_code IS NULL\r\n    AND baseline_id IS NULL\r\n    AND baseline_payload_sha256 IS NULL\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n  OR\r\n  (\r\n    actor_kind = 'SystemBaseline'\r\n    AND entra_tenant_id IS NULL\r\n    AND actor_object_id IS NULL\r\n    AND system_actor_code = 'wp14-baseline-migration'\r\n    AND baseline_id IS NOT NULL\r\n    AND baseline_payload_sha256 IS NOT NULL\r\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n)");
                    table.CheckConstraint("ck_department_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                    table.CheckConstraint("ck_department_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_department_publication_events_revision",
                        columns: x => new { x.department_id, x.department_revision_id },
                        principalTable: "department_revisions",
                        principalColumns: new[] { "department_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "service_publication_events",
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
                    table.PrimaryKey("PK_service_publication_events", x => x.id);
                    table.UniqueConstraint("ak_service_publication_events_root_revision_id", x => new { x.service_id, x.service_revision_id, x.id });
                    table.CheckConstraint("ck_service_publication_events_actor", "(\r\n  (\r\n    actor_kind = 'Human'\r\n    AND entra_tenant_id IS NOT NULL\r\n    AND actor_object_id IS NOT NULL\r\n    AND system_actor_code IS NULL\r\n    AND baseline_id IS NULL\r\n    AND baseline_payload_sha256 IS NULL\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n  OR\r\n  (\r\n    actor_kind = 'SystemBaseline'\r\n    AND entra_tenant_id IS NULL\r\n    AND actor_object_id IS NULL\r\n    AND system_actor_code = 'wp14-baseline-migration'\r\n    AND baseline_id IS NOT NULL\r\n    AND baseline_payload_sha256 IS NOT NULL\r\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n)");
                    table.CheckConstraint("ck_service_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                    table.CheckConstraint("ck_service_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_service_publication_events_revision",
                        columns: x => new { x.service_id, x.service_revision_id },
                        principalTable: "service_revisions",
                        principalColumns: new[] { "service_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contact_catalog_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_catalog_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contact_channel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contact_catalog_entries", x => x.id);
                    table.CheckConstraint("ck_contact_catalog_entries_display_order", "display_order >= 0 AND display_order < 1000000");
                    table.ForeignKey(
                        name: "FK_contact_catalog_entries_contact_channels_contact_channel_id",
                        column: x => x.contact_channel_id,
                        principalTable: "contact_channels",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "contact_catalog_publication_events",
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
                    table.PrimaryKey("PK_contact_catalog_publication_events", x => x.id);
                    table.UniqueConstraint("ak_contact_catalog_publication_events_root_revision_id", x => new { x.contact_catalog_id, x.contact_catalog_revision_id, x.id });
                    table.CheckConstraint("ck_contact_catalog_publication_events_actor", "(\r\n  (\r\n    actor_kind = 'Human'\r\n    AND entra_tenant_id IS NOT NULL\r\n    AND actor_object_id IS NOT NULL\r\n    AND system_actor_code IS NULL\r\n    AND baseline_id IS NULL\r\n    AND baseline_payload_sha256 IS NULL\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n  OR\r\n  (\r\n    actor_kind = 'SystemBaseline'\r\n    AND entra_tenant_id IS NULL\r\n    AND actor_object_id IS NULL\r\n    AND system_actor_code = 'wp14-baseline-migration'\r\n    AND baseline_id IS NOT NULL\r\n    AND baseline_payload_sha256 IS NOT NULL\r\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n)");
                    table.CheckConstraint("ck_contact_catalog_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                    table.CheckConstraint("ck_contact_catalog_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                });

            migrationBuilder.CreateTable(
                name: "contact_catalog_revisions",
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
                    table.PrimaryKey("PK_contact_catalog_revisions", x => x.id);
                    table.UniqueConstraint("ak_contact_catalog_revisions_contact_catalog_id_id", x => new { x.contact_catalog_id, x.id });
                    table.CheckConstraint("ck_contact_catalog_revisions_schema_version", "schema_version >= 1");
                });

            migrationBuilder.CreateTable(
                name: "contact_catalogs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    company_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    active_draft_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    published_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    published_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_contact_catalogs", x => x.id);
                    table.CheckConstraint("ck_contact_catalogs_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                    table.ForeignKey(
                        name: "FK_contact_catalogs_company_profile_company_profile_id",
                        column: x => x.company_profile_id,
                        principalTable: "company_profile",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_contact_catalogs_active_draft_revision",
                        columns: x => new { x.id, x.active_draft_revision_id },
                        principalTable: "contact_catalog_revisions",
                        principalColumns: new[] { "contact_catalog_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_contact_catalogs_published_event",
                        columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                        principalTable: "contact_catalog_publication_events",
                        principalColumns: new[] { "contact_catalog_id", "contact_catalog_revision_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_contact_catalogs_published_revision",
                        columns: x => new { x.id, x.published_revision_id },
                        principalTable: "contact_catalog_revisions",
                        principalColumns: new[] { "contact_catalog_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "department_catalog_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_catalog_revision_id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_order = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_department_catalog_entries", x => x.id);
                    table.CheckConstraint("ck_department_catalog_entries_display_order", "display_order >= 0 AND display_order < 1000000");
                    table.ForeignKey(
                        name: "FK_department_catalog_entries_departments_department_id",
                        column: x => x.department_id,
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "department_catalog_publication_events",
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
                    table.PrimaryKey("PK_department_catalog_publication_events", x => x.id);
                    table.UniqueConstraint("ak_department_catalog_publication_events_root_revision_id", x => new { x.department_catalog_id, x.department_catalog_revision_id, x.id });
                    table.CheckConstraint("ck_department_catalog_publication_events_actor", "(\r\n  (\r\n    actor_kind = 'Human'\r\n    AND entra_tenant_id IS NOT NULL\r\n    AND actor_object_id IS NOT NULL\r\n    AND system_actor_code IS NULL\r\n    AND baseline_id IS NULL\r\n    AND baseline_payload_sha256 IS NULL\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n  OR\r\n  (\r\n    actor_kind = 'SystemBaseline'\r\n    AND entra_tenant_id IS NULL\r\n    AND actor_object_id IS NULL\r\n    AND system_actor_code = 'wp14-baseline-migration'\r\n    AND baseline_id IS NOT NULL\r\n    AND baseline_payload_sha256 IS NOT NULL\r\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n)");
                    table.CheckConstraint("ck_department_catalog_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                    table.CheckConstraint("ck_department_catalog_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                });

            migrationBuilder.CreateTable(
                name: "department_catalog_revisions",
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
                    table.PrimaryKey("PK_department_catalog_revisions", x => x.id);
                    table.UniqueConstraint("ak_department_catalog_revisions_department_catalog_id_id", x => new { x.department_catalog_id, x.id });
                    table.CheckConstraint("ck_department_catalog_revisions_schema_version", "schema_version >= 1");
                });

            migrationBuilder.CreateTable(
                name: "department_catalogs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    singleton_key = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    active_draft_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    published_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    published_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_department_catalogs", x => x.id);
                    table.CheckConstraint("ck_department_catalogs_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                    table.CheckConstraint("ck_department_catalogs_singleton_key", "singleton_key = 1");
                    table.ForeignKey(
                        name: "fk_department_catalogs_active_draft_revision",
                        columns: x => new { x.id, x.active_draft_revision_id },
                        principalTable: "department_catalog_revisions",
                        principalColumns: new[] { "department_catalog_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_department_catalogs_published_event",
                        columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                        principalTable: "department_catalog_publication_events",
                        principalColumns: new[] { "department_catalog_id", "department_catalog_revision_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_department_catalogs_published_revision",
                        columns: x => new { x.id, x.published_revision_id },
                        principalTable: "department_catalog_revisions",
                        principalColumns: new[] { "department_catalog_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "service_catalog_entries",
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
                    table.PrimaryKey("PK_service_catalog_entries", x => x.id);
                    table.CheckConstraint("ck_service_catalog_entries_display_order", "display_order >= 0 AND display_order < 1000000");
                    table.ForeignKey(
                        name: "fk_service_catalog_entries_service_department",
                        columns: x => new { x.service_id, x.department_id },
                        principalTable: "services",
                        principalColumns: new[] { "id", "department_id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "service_catalog_publication_events",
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
                    table.PrimaryKey("PK_service_catalog_publication_events", x => x.id);
                    table.UniqueConstraint("ak_service_catalog_publication_events_root_revision_id", x => new { x.service_catalog_id, x.service_catalog_revision_id, x.id });
                    table.CheckConstraint("ck_service_catalog_publication_events_actor", "(\r\n  (\r\n    actor_kind = 'Human'\r\n    AND entra_tenant_id IS NOT NULL\r\n    AND actor_object_id IS NOT NULL\r\n    AND system_actor_code IS NULL\r\n    AND baseline_id IS NULL\r\n    AND baseline_payload_sha256 IS NULL\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n  OR\r\n  (\r\n    actor_kind = 'SystemBaseline'\r\n    AND entra_tenant_id IS NULL\r\n    AND actor_object_id IS NULL\r\n    AND system_actor_code = 'wp14-baseline-migration'\r\n    AND baseline_id IS NOT NULL\r\n    AND baseline_payload_sha256 IS NOT NULL\r\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\r\n    AND correlation_id IS NOT NULL\r\n  )\r\n)");
                    table.CheckConstraint("ck_service_catalog_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                    table.CheckConstraint("ck_service_catalog_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
                });

            migrationBuilder.CreateTable(
                name: "service_catalog_revisions",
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
                    table.PrimaryKey("PK_service_catalog_revisions", x => x.id);
                    table.UniqueConstraint("ak_service_catalog_revisions_id_department_id", x => new { x.id, x.department_id });
                    table.UniqueConstraint("ak_service_catalog_revisions_service_catalog_id_id", x => new { x.service_catalog_id, x.id });
                    table.CheckConstraint("ck_service_catalog_revisions_schema_version", "schema_version >= 1");
                });

            migrationBuilder.CreateTable(
                name: "service_catalogs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    active_draft_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    published_revision_id = table.Column<Guid>(type: "uuid", nullable: true),
                    published_event_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_catalogs", x => x.id);
                    table.UniqueConstraint("ak_service_catalogs_id_department_id", x => new { x.id, x.department_id });
                    table.CheckConstraint("ck_service_catalogs_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                    table.ForeignKey(
                        name: "FK_service_catalogs_departments_department_id",
                        column: x => x.department_id,
                        principalTable: "departments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_service_catalogs_active_draft_revision",
                        columns: x => new { x.id, x.active_draft_revision_id },
                        principalTable: "service_catalog_revisions",
                        principalColumns: new[] { "service_catalog_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_service_catalogs_published_event",
                        columns: x => new { x.id, x.published_revision_id, x.published_event_id },
                        principalTable: "service_catalog_publication_events",
                        principalColumns: new[] { "service_catalog_id", "service_catalog_revision_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_service_catalogs_published_revision",
                        columns: x => new { x.id, x.published_revision_id },
                        principalTable: "service_catalog_revisions",
                        principalColumns: new[] { "service_catalog_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_services_id_active_draft_revision_id",
                table: "services",
                columns: new[] { "id", "active_draft_revision_id" });

            migrationBuilder.CreateIndex(
                name: "IX_services_id_published_revision_id_published_event_id",
                table: "services",
                columns: new[] { "id", "published_revision_id", "published_event_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_services_published_pointers_paired",
                table: "services",
                sql: "(published_revision_id IS NULL) = (published_event_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_departments_id_active_draft_revision_id",
                table: "departments",
                columns: new[] { "id", "active_draft_revision_id" });

            migrationBuilder.CreateIndex(
                name: "IX_departments_id_published_revision_id_published_event_id",
                table: "departments",
                columns: new[] { "id", "published_revision_id", "published_event_id" });

            migrationBuilder.CreateIndex(
                name: "ux_departments_public_route_key",
                table: "departments",
                column: "public_route_key",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_departments_public_route_key",
                table: "departments",
                sql: "public_route_key IS NULL OR public_route_key IN ('it', 'marketing', 'event-planning')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_departments_published_pointers_paired",
                table: "departments",
                sql: "(published_revision_id IS NULL) = (published_event_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_contact_channels_id_active_draft_revision_id",
                table: "contact_channels",
                columns: new[] { "id", "active_draft_revision_id" });

            migrationBuilder.CreateIndex(
                name: "IX_contact_channels_id_published_revision_id_published_event_id",
                table: "contact_channels",
                columns: new[] { "id", "published_revision_id", "published_event_id" });

            migrationBuilder.CreateIndex(
                name: "ux_contact_channels_canonical_channel_key",
                table: "contact_channels",
                column: "canonical_channel_key",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_contact_channels_published_pointers_paired",
                table: "contact_channels",
                sql: "(published_revision_id IS NULL) = (published_event_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_company_profile_id_active_draft_revision_id",
                table: "company_profile",
                columns: new[] { "id", "active_draft_revision_id" });

            migrationBuilder.CreateIndex(
                name: "IX_company_profile_id_published_revision_id_published_event_id",
                table: "company_profile",
                columns: new[] { "id", "published_revision_id", "published_event_id" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_company_profile_published_pointers_paired",
                table: "company_profile",
                sql: "(published_revision_id IS NULL) = (published_event_id IS NULL)");

            migrationBuilder.CreateIndex(
                name: "ux_company_profile_publication_events_baseline",
                table: "company_profile_publication_events",
                columns: new[] { "company_profile_id", "baseline_id" },
                unique: true,
                filter: "actor_kind = 'SystemBaseline'");

            migrationBuilder.CreateIndex(
                name: "ux_company_value_revisions_revision_display_order",
                table: "company_value_revisions",
                columns: new[] { "company_profile_revision_id", "display_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_contact_catalog_entries_contact_channel_id",
                table: "contact_catalog_entries",
                column: "contact_channel_id");

            migrationBuilder.CreateIndex(
                name: "ux_contact_catalog_entries_revision_channel",
                table: "contact_catalog_entries",
                columns: new[] { "contact_catalog_revision_id", "contact_channel_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_contact_catalog_entries_revision_display_order",
                table: "contact_catalog_entries",
                columns: new[] { "contact_catalog_revision_id", "display_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_contact_catalog_publication_events_baseline",
                table: "contact_catalog_publication_events",
                columns: new[] { "contact_catalog_id", "baseline_id" },
                unique: true,
                filter: "actor_kind = 'SystemBaseline'");

            migrationBuilder.CreateIndex(
                name: "IX_contact_catalogs_id_active_draft_revision_id",
                table: "contact_catalogs",
                columns: new[] { "id", "active_draft_revision_id" });

            migrationBuilder.CreateIndex(
                name: "IX_contact_catalogs_id_published_revision_id_published_event_id",
                table: "contact_catalogs",
                columns: new[] { "id", "published_revision_id", "published_event_id" });

            migrationBuilder.CreateIndex(
                name: "ux_contact_catalogs_company_profile_id",
                table: "contact_catalogs",
                column: "company_profile_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_contact_channel_publication_events_baseline",
                table: "contact_channel_publication_events",
                columns: new[] { "contact_channel_id", "baseline_id" },
                unique: true,
                filter: "actor_kind = 'SystemBaseline'");

            migrationBuilder.CreateIndex(
                name: "ux_content_baseline_applications_baseline_id",
                table: "content_baseline_applications",
                column: "baseline_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_department_catalog_entries_department_id",
                table: "department_catalog_entries",
                column: "department_id");

            migrationBuilder.CreateIndex(
                name: "ux_department_catalog_entries_revision_department",
                table: "department_catalog_entries",
                columns: new[] { "department_catalog_revision_id", "department_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_department_catalog_entries_revision_display_order",
                table: "department_catalog_entries",
                columns: new[] { "department_catalog_revision_id", "display_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_department_catalog_publication_events_baseline",
                table: "department_catalog_publication_events",
                columns: new[] { "department_catalog_id", "baseline_id" },
                unique: true,
                filter: "actor_kind = 'SystemBaseline'");

            migrationBuilder.CreateIndex(
                name: "IX_department_catalogs_id_active_draft_revision_id",
                table: "department_catalogs",
                columns: new[] { "id", "active_draft_revision_id" });

            migrationBuilder.CreateIndex(
                name: "IX_department_catalogs_id_published_revision_id_published_even~",
                table: "department_catalogs",
                columns: new[] { "id", "published_revision_id", "published_event_id" });

            migrationBuilder.CreateIndex(
                name: "ux_department_catalogs_singleton_key",
                table: "department_catalogs",
                column: "singleton_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_department_feature_revisions_revision_display_order",
                table: "department_feature_revisions",
                columns: new[] { "department_revision_id", "display_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_department_publication_events_baseline",
                table: "department_publication_events",
                columns: new[] { "department_id", "baseline_id" },
                unique: true,
                filter: "actor_kind = 'SystemBaseline'");

            migrationBuilder.CreateIndex(
                name: "ux_entra_role_assignment_audit_events_tenant_event",
                table: "entra_role_assignment_audit_events",
                columns: new[] { "tenant_id", "entra_event_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_home_content_block_revisions_revision_block_kind",
                table: "home_content_block_revisions",
                columns: new[] { "company_profile_revision_id", "block_kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_home_content_block_revisions_revision_display_order",
                table: "home_content_block_revisions",
                columns: new[] { "company_profile_revision_id", "display_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_service_catalog_entries_service_catalog_revision_id_departm~",
                table: "service_catalog_entries",
                columns: new[] { "service_catalog_revision_id", "department_id" });

            migrationBuilder.CreateIndex(
                name: "IX_service_catalog_entries_service_id_department_id",
                table: "service_catalog_entries",
                columns: new[] { "service_id", "department_id" });

            migrationBuilder.CreateIndex(
                name: "ux_service_catalog_entries_revision_display_order",
                table: "service_catalog_entries",
                columns: new[] { "service_catalog_revision_id", "display_order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_service_catalog_entries_revision_service",
                table: "service_catalog_entries",
                columns: new[] { "service_catalog_revision_id", "service_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_service_catalog_publication_events_baseline",
                table: "service_catalog_publication_events",
                columns: new[] { "service_catalog_id", "baseline_id" },
                unique: true,
                filter: "actor_kind = 'SystemBaseline'");

            migrationBuilder.CreateIndex(
                name: "IX_service_catalog_revisions_service_catalog_id_department_id",
                table: "service_catalog_revisions",
                columns: new[] { "service_catalog_id", "department_id" });

            migrationBuilder.CreateIndex(
                name: "IX_service_catalogs_id_active_draft_revision_id",
                table: "service_catalogs",
                columns: new[] { "id", "active_draft_revision_id" });

            migrationBuilder.CreateIndex(
                name: "IX_service_catalogs_id_published_revision_id_published_event_id",
                table: "service_catalogs",
                columns: new[] { "id", "published_revision_id", "published_event_id" });

            migrationBuilder.CreateIndex(
                name: "ux_service_catalogs_department_id",
                table: "service_catalogs",
                column: "department_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_service_publication_events_baseline",
                table: "service_publication_events",
                columns: new[] { "service_id", "baseline_id" },
                unique: true,
                filter: "actor_kind = 'SystemBaseline'");

            migrationBuilder.AddForeignKey(
                name: "fk_company_profile_active_draft_revision",
                table: "company_profile",
                columns: new[] { "id", "active_draft_revision_id" },
                principalTable: "company_profile_revisions",
                principalColumns: new[] { "company_profile_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_company_profile_published_event",
                table: "company_profile",
                columns: new[] { "id", "published_revision_id", "published_event_id" },
                principalTable: "company_profile_publication_events",
                principalColumns: new[] { "company_profile_id", "company_profile_revision_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_company_profile_published_revision",
                table: "company_profile",
                columns: new[] { "id", "published_revision_id" },
                principalTable: "company_profile_revisions",
                principalColumns: new[] { "company_profile_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_contact_channels_active_draft_revision",
                table: "contact_channels",
                columns: new[] { "id", "active_draft_revision_id" },
                principalTable: "contact_channel_revisions",
                principalColumns: new[] { "contact_channel_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_contact_channels_published_event",
                table: "contact_channels",
                columns: new[] { "id", "published_revision_id", "published_event_id" },
                principalTable: "contact_channel_publication_events",
                principalColumns: new[] { "contact_channel_id", "contact_channel_revision_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_contact_channels_published_revision",
                table: "contact_channels",
                columns: new[] { "id", "published_revision_id" },
                principalTable: "contact_channel_revisions",
                principalColumns: new[] { "contact_channel_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_departments_active_draft_revision",
                table: "departments",
                columns: new[] { "id", "active_draft_revision_id" },
                principalTable: "department_revisions",
                principalColumns: new[] { "department_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_departments_published_event",
                table: "departments",
                columns: new[] { "id", "published_revision_id", "published_event_id" },
                principalTable: "department_publication_events",
                principalColumns: new[] { "department_id", "department_revision_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_departments_published_revision",
                table: "departments",
                columns: new[] { "id", "published_revision_id" },
                principalTable: "department_revisions",
                principalColumns: new[] { "department_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_services_active_draft_revision",
                table: "services",
                columns: new[] { "id", "active_draft_revision_id" },
                principalTable: "service_revisions",
                principalColumns: new[] { "service_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_services_published_event",
                table: "services",
                columns: new[] { "id", "published_revision_id", "published_event_id" },
                principalTable: "service_publication_events",
                principalColumns: new[] { "service_id", "service_revision_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_services_published_revision",
                table: "services",
                columns: new[] { "id", "published_revision_id" },
                principalTable: "service_revisions",
                principalColumns: new[] { "service_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contact_catalog_entries_contact_catalog_revisions_contact_c~",
                table: "contact_catalog_entries",
                column: "contact_catalog_revision_id",
                principalTable: "contact_catalog_revisions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_contact_catalog_publication_events_revision",
                table: "contact_catalog_publication_events",
                columns: new[] { "contact_catalog_id", "contact_catalog_revision_id" },
                principalTable: "contact_catalog_revisions",
                principalColumns: new[] { "contact_catalog_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_contact_catalog_revisions_contact_catalogs_contact_catalog_~",
                table: "contact_catalog_revisions",
                column: "contact_catalog_id",
                principalTable: "contact_catalogs",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_department_catalog_entries_department_catalog_revisions_dep~",
                table: "department_catalog_entries",
                column: "department_catalog_revision_id",
                principalTable: "department_catalog_revisions",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_department_catalog_publication_events_revision",
                table: "department_catalog_publication_events",
                columns: new[] { "department_catalog_id", "department_catalog_revision_id" },
                principalTable: "department_catalog_revisions",
                principalColumns: new[] { "department_catalog_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_department_catalog_revisions_department_catalogs_department~",
                table: "department_catalog_revisions",
                column: "department_catalog_id",
                principalTable: "department_catalogs",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_service_catalog_entries_revision_department",
                table: "service_catalog_entries",
                columns: new[] { "service_catalog_revision_id", "department_id" },
                principalTable: "service_catalog_revisions",
                principalColumns: new[] { "id", "department_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_service_catalog_publication_events_revision",
                table: "service_catalog_publication_events",
                columns: new[] { "service_catalog_id", "service_catalog_revision_id" },
                principalTable: "service_catalog_revisions",
                principalColumns: new[] { "service_catalog_id", "id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_service_catalog_revisions_catalog_department",
                table: "service_catalog_revisions",
                columns: new[] { "service_catalog_id", "department_id" },
                principalTable: "service_catalogs",
                principalColumns: new[] { "id", "department_id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(
                """
                CREATE FUNCTION asq_forbid_mutation_of_immutable_history()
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

            string[] immutableTables =
            [
                "company_profile_revisions",
                "home_content_block_revisions",
                "company_value_revisions",
                "department_revisions",
                "department_feature_revisions",
                "service_revisions",
                "contact_channel_revisions",
                "department_catalog_revisions",
                "department_catalog_entries",
                "service_catalog_revisions",
                "service_catalog_entries",
                "contact_catalog_revisions",
                "contact_catalog_entries",
                "company_profile_publication_events",
                "department_publication_events",
                "service_publication_events",
                "contact_channel_publication_events",
                "department_catalog_publication_events",
                "service_catalog_publication_events",
                "contact_catalog_publication_events",
                "content_authorization_audit_events",
                "entra_role_assignment_audit_events",
            ];

            foreach (var table in immutableTables)
            {
                migrationBuilder.Sql(
                    $"""
                    CREATE TRIGGER trg_{table}_immutable
                    BEFORE UPDATE OR DELETE ON {table}
                    FOR EACH ROW
                    EXECUTE FUNCTION asq_forbid_mutation_of_immutable_history();
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "DROP FUNCTION IF EXISTS asq_forbid_mutation_of_immutable_history() CASCADE;");

            migrationBuilder.DropForeignKey(
                name: "fk_company_profile_active_draft_revision",
                table: "company_profile");

            migrationBuilder.DropForeignKey(
                name: "fk_company_profile_published_event",
                table: "company_profile");

            migrationBuilder.DropForeignKey(
                name: "fk_company_profile_published_revision",
                table: "company_profile");

            migrationBuilder.DropForeignKey(
                name: "fk_contact_channels_active_draft_revision",
                table: "contact_channels");

            migrationBuilder.DropForeignKey(
                name: "fk_contact_channels_published_event",
                table: "contact_channels");

            migrationBuilder.DropForeignKey(
                name: "fk_contact_channels_published_revision",
                table: "contact_channels");

            migrationBuilder.DropForeignKey(
                name: "fk_departments_active_draft_revision",
                table: "departments");

            migrationBuilder.DropForeignKey(
                name: "fk_departments_published_event",
                table: "departments");

            migrationBuilder.DropForeignKey(
                name: "fk_departments_published_revision",
                table: "departments");

            migrationBuilder.DropForeignKey(
                name: "fk_services_active_draft_revision",
                table: "services");

            migrationBuilder.DropForeignKey(
                name: "fk_services_published_event",
                table: "services");

            migrationBuilder.DropForeignKey(
                name: "fk_services_published_revision",
                table: "services");

            migrationBuilder.DropForeignKey(
                name: "fk_contact_catalog_publication_events_revision",
                table: "contact_catalog_publication_events");

            migrationBuilder.DropForeignKey(
                name: "fk_contact_catalogs_active_draft_revision",
                table: "contact_catalogs");

            migrationBuilder.DropForeignKey(
                name: "fk_contact_catalogs_published_revision",
                table: "contact_catalogs");

            migrationBuilder.DropForeignKey(
                name: "fk_department_catalog_publication_events_revision",
                table: "department_catalog_publication_events");

            migrationBuilder.DropForeignKey(
                name: "fk_department_catalogs_active_draft_revision",
                table: "department_catalogs");

            migrationBuilder.DropForeignKey(
                name: "fk_department_catalogs_published_revision",
                table: "department_catalogs");

            migrationBuilder.DropForeignKey(
                name: "fk_service_catalog_publication_events_revision",
                table: "service_catalog_publication_events");

            migrationBuilder.DropForeignKey(
                name: "fk_service_catalogs_active_draft_revision",
                table: "service_catalogs");

            migrationBuilder.DropForeignKey(
                name: "fk_service_catalogs_published_revision",
                table: "service_catalogs");

            migrationBuilder.DropTable(
                name: "company_profile_publication_events");

            migrationBuilder.DropTable(
                name: "company_value_revisions");

            migrationBuilder.DropTable(
                name: "contact_catalog_entries");

            migrationBuilder.DropTable(
                name: "contact_channel_publication_events");

            migrationBuilder.DropTable(
                name: "content_authorization_audit_events");

            migrationBuilder.DropTable(
                name: "content_baseline_applications");

            migrationBuilder.DropTable(
                name: "department_catalog_entries");

            migrationBuilder.DropTable(
                name: "department_feature_revisions");

            migrationBuilder.DropTable(
                name: "department_publication_events");

            migrationBuilder.DropTable(
                name: "entra_role_assignment_audit_events");

            migrationBuilder.DropTable(
                name: "home_content_block_revisions");

            migrationBuilder.DropTable(
                name: "service_catalog_entries");

            migrationBuilder.DropTable(
                name: "service_publication_events");

            migrationBuilder.DropTable(
                name: "contact_channel_revisions");

            migrationBuilder.DropTable(
                name: "department_revisions");

            migrationBuilder.DropTable(
                name: "company_profile_revisions");

            migrationBuilder.DropTable(
                name: "service_revisions");

            migrationBuilder.DropTable(
                name: "contact_catalog_revisions");

            migrationBuilder.DropTable(
                name: "contact_catalogs");

            migrationBuilder.DropTable(
                name: "contact_catalog_publication_events");

            migrationBuilder.DropTable(
                name: "department_catalog_revisions");

            migrationBuilder.DropTable(
                name: "department_catalogs");

            migrationBuilder.DropTable(
                name: "department_catalog_publication_events");

            migrationBuilder.DropTable(
                name: "service_catalog_revisions");

            migrationBuilder.DropTable(
                name: "service_catalogs");

            migrationBuilder.DropTable(
                name: "service_catalog_publication_events");

            migrationBuilder.DropIndex(
                name: "IX_services_id_active_draft_revision_id",
                table: "services");

            migrationBuilder.DropIndex(
                name: "IX_services_id_published_revision_id_published_event_id",
                table: "services");

            migrationBuilder.DropCheckConstraint(
                name: "ck_services_published_pointers_paired",
                table: "services");

            migrationBuilder.DropIndex(
                name: "IX_departments_id_active_draft_revision_id",
                table: "departments");

            migrationBuilder.DropIndex(
                name: "IX_departments_id_published_revision_id_published_event_id",
                table: "departments");

            migrationBuilder.DropIndex(
                name: "ux_departments_public_route_key",
                table: "departments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_departments_public_route_key",
                table: "departments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_departments_published_pointers_paired",
                table: "departments");

            migrationBuilder.DropIndex(
                name: "IX_contact_channels_id_active_draft_revision_id",
                table: "contact_channels");

            migrationBuilder.DropIndex(
                name: "IX_contact_channels_id_published_revision_id_published_event_id",
                table: "contact_channels");

            migrationBuilder.DropIndex(
                name: "ux_contact_channels_canonical_channel_key",
                table: "contact_channels");

            migrationBuilder.DropCheckConstraint(
                name: "ck_contact_channels_published_pointers_paired",
                table: "contact_channels");

            migrationBuilder.DropIndex(
                name: "IX_company_profile_id_active_draft_revision_id",
                table: "company_profile");

            migrationBuilder.DropIndex(
                name: "IX_company_profile_id_published_revision_id_published_event_id",
                table: "company_profile");

            migrationBuilder.DropCheckConstraint(
                name: "ck_company_profile_published_pointers_paired",
                table: "company_profile");

            migrationBuilder.DropColumn(
                name: "active_draft_revision_id",
                table: "services");

            migrationBuilder.DropColumn(
                name: "is_archived",
                table: "services");

            migrationBuilder.DropColumn(
                name: "published_event_id",
                table: "services");

            migrationBuilder.DropColumn(
                name: "published_revision_id",
                table: "services");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "services");

            migrationBuilder.DropColumn(
                name: "active_draft_revision_id",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "is_archived",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "public_route_key",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "published_event_id",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "published_revision_id",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "active_draft_revision_id",
                table: "contact_channels");

            migrationBuilder.DropColumn(
                name: "canonical_channel_key",
                table: "contact_channels");

            migrationBuilder.DropColumn(
                name: "created_at",
                table: "contact_channels");

            migrationBuilder.DropColumn(
                name: "is_archived",
                table: "contact_channels");

            migrationBuilder.DropColumn(
                name: "published_event_id",
                table: "contact_channels");

            migrationBuilder.DropColumn(
                name: "published_revision_id",
                table: "contact_channels");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "contact_channels");

            migrationBuilder.DropColumn(
                name: "updated_at",
                table: "contact_channels");

            migrationBuilder.DropColumn(
                name: "active_draft_revision_id",
                table: "company_profile");

            migrationBuilder.DropColumn(
                name: "is_archived",
                table: "company_profile");

            migrationBuilder.DropColumn(
                name: "published_event_id",
                table: "company_profile");

            migrationBuilder.DropColumn(
                name: "published_revision_id",
                table: "company_profile");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "company_profile");
        }
    }
}
