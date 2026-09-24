using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddWebsiteSourceOfTruth : Migration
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
                table.PrimaryKey("PK_content_authorization_audit_events", x => x.id);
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
                table.PrimaryKey("PK_content_baseline_applications", x => x.id);
                table.CheckConstraint("ck_content_baseline_applications_content_checksum", "content_checksum ~ '^[0-9a-f]{64}$'");
                table.CheckConstraint("ck_content_baseline_applications_system_actor_code", "system_actor_code = 'wp14-baseline-migration'");
            });

        migrationBuilder.CreateTable(
            name: "entra_role_assignment_audit_events",
            schema: "internal",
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
            name: "meeting_bookings",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                reference_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                idempotency_key = table.Column<Guid>(type: "uuid", nullable: false),
                request_fingerprint = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                requester_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                topic = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                notes = table.Column<string>(type: "text", nullable: true),
                meeting_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                duration_minutes = table.Column<int>(type: "integer", nullable: false),
                scheduled_date = table.Column<DateOnly>(type: "date", nullable: false),
                start_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                security_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                privacy_consent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                privacy_policy_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_meeting_bookings", x => x.id);
                table.CheckConstraint("ck_meeting_bookings_business_status", "business_status IS NULL OR business_status IN ('Submitted', 'Confirmed', 'Rescheduled', 'Cancelled', 'Completed')");
                table.CheckConstraint("ck_meeting_bookings_duration_minutes", "duration_minutes IN (30, 60)");
                table.CheckConstraint("ck_meeting_bookings_meeting_type", "meeting_type IN ('general', 'project', 'partnership')");
                table.CheckConstraint("ck_meeting_bookings_reference_code", "reference_code ~ '^ASQ-[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$'");
                table.CheckConstraint("ck_meeting_bookings_security_business_coupling", "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
                table.CheckConstraint("ck_meeting_bookings_security_status", "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
            });

        migrationBuilder.CreateTable(
            name: "notification_outbox",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                notification_type = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                recipient = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                aggregate_type = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                aggregate_id = table.Column<Guid>(type: "uuid", nullable: false),
                payload_json = table.Column<string>(type: "jsonb", nullable: false),
                status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                attempt_count = table.Column<int>(type: "integer", nullable: false),
                next_attempt_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                sent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_error = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_notification_outbox", x => x.id);
                table.CheckConstraint("ck_notification_outbox_aggregate_type", "aggregate_type IN ('CareerApplication', 'ServiceRequest', 'MeetingBooking')");
                table.CheckConstraint("ck_notification_outbox_attempt_count_nonnegative", "attempt_count >= 0");
                table.CheckConstraint("ck_notification_outbox_status", "status IN ('Pending', 'Processing', 'Sent', 'Failed', 'DeadLetter')");
            });

        migrationBuilder.CreateTable(
            name: "career_application_status_history",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                career_application_id = table.Column<Guid>(type: "uuid", nullable: false),
                previous_business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                new_business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                reviewer_subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                reviewer_display_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                reason = table.Column<string>(type: "text", nullable: true),
                correlation_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_career_application_status_history", x => x.id);
                table.CheckConstraint("ck_career_application_status_history_new_business_status", "new_business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
                table.CheckConstraint("ck_career_application_status_history_previous_business_status", "previous_business_status IS NULL OR previous_business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
            });

        migrationBuilder.CreateTable(
            name: "career_applications",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                reference_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                idempotency_key = table.Column<Guid>(type: "uuid", nullable: false),
                request_fingerprint = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                applicant_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                cover_note = table.Column<string>(type: "text", nullable: true),
                security_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                workflow_version = table.Column<long>(type: "bigint", nullable: false),
                privacy_consent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                privacy_policy_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_career_applications", x => x.id);
                table.CheckConstraint("ck_career_applications_business_status", "business_status IS NULL OR business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
                table.CheckConstraint("ck_career_applications_reference_code", "reference_code ~ '^ASQ-[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$'");
                table.CheckConstraint("ck_career_applications_security_business_coupling", "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
                table.CheckConstraint("ck_career_applications_security_status", "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
            });

        migrationBuilder.CreateTable(
            name: "cv_files",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                application_id = table.Column<Guid>(type: "uuid", nullable: false),
                original_filename = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                storage_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                checksum = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                scan_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                scanned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_cv_files", x => x.id);
                table.CheckConstraint("ck_cv_files_scan_status", "scan_status IN ('Pending', 'Clean', 'Malicious', 'Failed')");
                table.CheckConstraint("ck_cv_files_size_bytes", "size_bytes > 0 AND size_bytes <= 10000000");
                table.ForeignKey(
                    name: "FK_cv_files_career_applications_application_id",
                    column: x => x.application_id,
                    principalSchema: "internal",
                    principalTable: "career_applications",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "career_opportunities",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                engagement_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                deadline = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                display_order = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_career_opportunities", x => x.id);
                table.CheckConstraint("ck_career_opportunities_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_career_opportunities_engagement_type", "engagement_type IN ('internship', 'full-time', 'part-time', 'contract')");
                table.CheckConstraint("ck_career_opportunities_slug_kebab", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
                table.CheckConstraint("ck_career_opportunities_status", "status IN ('Draft', 'Open', 'Closed', 'Archived')");
            });

        migrationBuilder.CreateTable(
            name: "opportunity_skills",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                skill_name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                display_order = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_opportunity_skills", x => x.id);
                table.CheckConstraint("ck_opportunity_skills_display_order_nonnegative", "display_order >= 0");
                table.ForeignKey(
                    name: "FK_opportunity_skills_career_opportunities_opportunity_id",
                    column: x => x.opportunity_id,
                    principalSchema: "internal",
                    principalTable: "career_opportunities",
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
                row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_company_profile", x => x.id);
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
                table.PrimaryKey("PK_company_profile_revisions", x => x.id);
                table.UniqueConstraint("ak_company_profile_revisions_company_profile_id_id", x => new { x.company_profile_id, x.id });
                table.CheckConstraint("ck_company_profile_revisions_schema_version", "schema_version >= 1");
                table.ForeignKey(
                    name: "FK_company_profile_revisions_company_profile_company_profile_id",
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
                table.PrimaryKey("PK_company_profile_publication_events", x => x.id);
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
                table.PrimaryKey("PK_company_value_revisions", x => x.id);
                table.CheckConstraint("ck_company_value_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                table.CheckConstraint("ck_company_value_revisions_title_nonempty", "length(btrim(title)) > 0");
                table.ForeignKey(
                    name: "FK_company_value_revisions_company_profile_revisions_company_p~",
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
                table.PrimaryKey("PK_contact_catalog_entries", x => x.id);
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
                table.PrimaryKey("PK_contact_catalog_publication_events", x => x.id);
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
                table.PrimaryKey("PK_contact_catalog_revisions", x => x.id);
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
                    principalSchema: "internal",
                    principalTable: "company_profile",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_catalogs_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "contact_catalog_revisions",
                    principalColumns: new[] { "contact_catalog_id", "id" },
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
                table.PrimaryKey("PK_contact_channel_publication_events", x => x.id);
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
                table.PrimaryKey("PK_contact_channel_revisions", x => x.id);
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
                row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_contact_channels", x => x.id);
                table.CheckConstraint("ck_contact_channels_channel_type", "channel_type IN ('email', 'phone', 'social', 'address')");
                table.CheckConstraint("ck_contact_channels_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_contact_channels_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_contact_channels_url_scheme", "url IS NULL OR (channel_type = 'email' AND url ~ '^mailto:[^[:space:][:cntrl:]]+$') OR (channel_type = 'phone' AND url ~ '^tel:[^[:space:][:cntrl:]]+$') OR (channel_type IN ('social', 'address') AND url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$')");
                table.ForeignKey(
                    name: "FK_contact_channels_company_profile_company_profile_id",
                    column: x => x.company_profile_id,
                    principalSchema: "internal",
                    principalTable: "company_profile",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_contact_channels_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "contact_channel_revisions",
                    principalColumns: new[] { "contact_channel_id", "id" },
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
                row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_contact_page_content", x => x.id);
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
                table.PrimaryKey("PK_contact_page_content_revisions", x => x.id);
                table.UniqueConstraint("ak_contact_page_content_revisions_contact_page_content_id_id", x => new { x.contact_page_content_id, x.id });
                table.CheckConstraint("ck_contact_page_content_revisions_schema_version", "schema_version >= 1");
                table.ForeignKey(
                    name: "FK_contact_page_content_revisions_contact_page_content_contact~",
                    column: x => x.contact_page_content_id,
                    principalSchema: "internal",
                    principalTable: "contact_page_content",
                    principalColumn: "id",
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
                table.PrimaryKey("PK_contact_page_section_revisions", x => x.id);
                table.CheckConstraint("ck_contact_page_section_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                table.CheckConstraint("ck_contact_page_section_revisions_section_kind", "section_kind IN ('Hero', 'ServicePath', 'CareerPath', 'GeneralMeeting')");
                table.CheckConstraint("ck_contact_page_section_revisions_title_nonempty", "length(btrim(title)) > 0");
                table.ForeignKey(
                    name: "FK_contact_page_section_revisions_contact_page_content_revisio~",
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
                table.PrimaryKey("PK_department_catalog_entries", x => x.id);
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
                table.PrimaryKey("PK_department_catalog_publication_events", x => x.id);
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
                table.PrimaryKey("PK_department_catalog_revisions", x => x.id);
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
                table.PrimaryKey("PK_department_feature_revisions", x => x.id);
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
                table.PrimaryKey("PK_department_publication_events", x => x.id);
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
                table.PrimaryKey("PK_department_revisions", x => x.id);
                table.UniqueConstraint("ak_department_revisions_department_id_id", x => new { x.department_id, x.id });
                table.CheckConstraint("ck_department_revisions_schema_version", "schema_version >= 1");
            });

        migrationBuilder.CreateTable(
            name: "website_departments",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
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
                row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_website_departments", x => x.id);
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
                table.PrimaryKey("PK_portfolio_items", x => x.id);
                table.CheckConstraint("ck_portfolio_items_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_portfolio_items_external_url_https", "external_url IS NULL OR external_url ~ '^https://[^/?#[:space:][:cntrl:]]+([/?#][^[:space:][:cntrl:]]*)?$'");
                table.ForeignKey(
                    name: "FK_portfolio_items_website_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "website_departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "website_department_organization_links",
            schema: "internal",
            columns: table => new
            {
                website_department_id = table.Column<Guid>(type: "uuid", nullable: false),
                organization_department_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_website_department_organization_links", x => x.website_department_id);
                table.ForeignKey(
                    name: "fk_website_dept_org_links_organization_department",
                    column: x => x.organization_department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_website_dept_org_links_website_department",
                    column: x => x.website_department_id,
                    principalSchema: "internal",
                    principalTable: "website_departments",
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
                table.PrimaryKey("PK_portfolio_media", x => x.id);
                table.CheckConstraint("ck_portfolio_media_display_order_nonnegative", "display_order >= 0");
                table.ForeignKey(
                    name: "FK_portfolio_media_portfolio_items_portfolio_item_id",
                    column: x => x.portfolio_item_id,
                    principalSchema: "internal",
                    principalTable: "portfolio_items",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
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
                table.PrimaryKey("PK_home_content_block_revisions", x => x.id);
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
                row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_home_page_content", x => x.id);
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
                table.PrimaryKey("PK_home_page_content_revisions", x => x.id);
                table.UniqueConstraint("ak_home_page_content_revisions_home_page_content_id_id", x => new { x.home_page_content_id, x.id });
                table.CheckConstraint("ck_home_page_content_revisions_schema_version", "schema_version >= 1");
                table.ForeignKey(
                    name: "FK_home_page_content_revisions_home_page_content_home_page_con~",
                    column: x => x.home_page_content_id,
                    principalSchema: "internal",
                    principalTable: "home_page_content",
                    principalColumn: "id",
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
                table.PrimaryKey("PK_legal_document_paragraph_revisions", x => x.id);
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
                table.PrimaryKey("PK_legal_document_revisions", x => x.id);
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
                table.PrimaryKey("PK_legal_document_section_revisions", x => x.id);
                table.CheckConstraint("ck_legal_document_section_revisions_display_order", "display_order >= 0 AND display_order < 1000000");
                table.CheckConstraint("ck_legal_document_section_revisions_title_nonempty", "length(btrim(title)) > 0");
                table.ForeignKey(
                    name: "FK_legal_document_section_revisions_legal_document_revisions_l~",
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
                row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_legal_documents", x => x.id);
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
                table.PrimaryKey("PK_service_catalog_entries", x => x.id);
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
                table.PrimaryKey("PK_service_catalog_publication_events", x => x.id);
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
                table.PrimaryKey("PK_service_catalog_revisions", x => x.id);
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
                    name: "FK_service_catalogs_website_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "website_departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_service_catalogs_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "service_catalog_revisions",
                    principalColumns: new[] { "service_catalog_id", "id" },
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
                table.PrimaryKey("PK_service_publication_events", x => x.id);
                table.UniqueConstraint("ak_service_publication_events_root_revision_id", x => new { x.service_id, x.service_revision_id, x.id });
                table.CheckConstraint("ck_service_publication_events_actor", "(\n  (\n    actor_kind = 'Human'\n    AND entra_tenant_id IS NOT NULL\n    AND actor_object_id IS NOT NULL\n    AND system_actor_code IS NULL\n    AND baseline_id IS NULL\n    AND baseline_payload_sha256 IS NULL\n    AND correlation_id IS NOT NULL\n  )\n  OR\n  (\n    actor_kind = 'SystemBaseline'\n    AND entra_tenant_id IS NULL\n    AND actor_object_id IS NULL\n    AND system_actor_code = 'wp14-baseline-migration'\n    AND baseline_id IS NOT NULL\n    AND baseline_payload_sha256 IS NOT NULL\n    AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'\n    AND correlation_id IS NOT NULL\n  )\n)");
                table.CheckConstraint("ck_service_publication_events_actor_kind", "actor_kind IN ('Human', 'SystemBaseline')");
                table.CheckConstraint("ck_service_publication_events_sha256", "baseline_payload_sha256 IS NULL OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'");
            });

        migrationBuilder.CreateTable(
            name: "service_request_attachments",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                service_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                original_filename = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                storage_key = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                content_type = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                size_bytes = table.Column<long>(type: "bigint", nullable: false),
                checksum = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                scan_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                scanned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_service_request_attachments", x => x.id);
                table.CheckConstraint("ck_service_request_attachments_scan_status", "scan_status IN ('Pending', 'Clean', 'Malicious', 'Failed')");
                table.CheckConstraint("ck_service_request_attachments_size_bytes", "size_bytes > 0 AND size_bytes <= 20000000");
            });

        migrationBuilder.CreateTable(
            name: "service_request_status_history",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                service_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                previous_business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                new_business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                reviewer_subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                reviewer_display_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                reason = table.Column<string>(type: "text", nullable: true),
                correlation_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_service_request_status_history", x => x.id);
                table.CheckConstraint("ck_service_request_status_history_new_business_status", "new_business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
                table.CheckConstraint("ck_service_request_status_history_previous_business_status", "previous_business_status IS NULL OR previous_business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
            });

        migrationBuilder.CreateTable(
            name: "service_requests",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                reference_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                idempotency_key = table.Column<Guid>(type: "uuid", nullable: false),
                request_fingerprint = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_id = table.Column<Guid>(type: "uuid", nullable: true),
                requester_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                organization = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                request_title = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                detailed_description = table.Column<string>(type: "text", nullable: false),
                preferred_timeline = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                budget_range = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                security_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                business_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                workflow_version = table.Column<long>(type: "bigint", nullable: false),
                privacy_consent_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                privacy_policy_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_service_requests", x => x.id);
                table.CheckConstraint("ck_service_requests_business_status", "business_status IS NULL OR business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
                table.CheckConstraint("ck_service_requests_reference_code", "reference_code ~ '^ASQ-[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$'");
                table.CheckConstraint("ck_service_requests_security_business_coupling", "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
                table.CheckConstraint("ck_service_requests_security_status", "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
                table.ForeignKey(
                    name: "FK_service_requests_website_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "website_departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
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
                table.PrimaryKey("PK_service_revisions", x => x.id);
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
                row_version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_services", x => x.id);
                table.UniqueConstraint("ak_services_id_department_id", x => new { x.id, x.department_id });
                table.CheckConstraint("ck_services_display_order_nonnegative", "display_order >= 0");
                table.CheckConstraint("ck_services_published_pointers_paired", "(published_revision_id IS NULL) = (published_event_id IS NULL)");
                table.CheckConstraint("ck_services_slug_kebab", "slug ~ '^[a-z0-9]+(-[a-z0-9]+)*$'");
                table.ForeignKey(
                    name: "FK_services_website_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "website_departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_services_active_draft_revision",
                    columns: x => new { x.id, x.active_draft_revision_id },
                    principalSchema: "internal",
                    principalTable: "service_revisions",
                    principalColumns: new[] { "service_id", "id" },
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
            name: "ix_career_application_status_history_career_application_id",
            schema: "internal",
            table: "career_application_status_history",
            column: "career_application_id");

        migrationBuilder.CreateIndex(
            name: "ix_career_applications_business_status_created_at",
            schema: "internal",
            table: "career_applications",
            columns: new[] { "business_status", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_career_applications_idempotency_key",
            schema: "internal",
            table: "career_applications",
            column: "idempotency_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_career_applications_opportunity_id",
            schema: "internal",
            table: "career_applications",
            column: "opportunity_id");

        migrationBuilder.CreateIndex(
            name: "ix_career_applications_reference_code",
            schema: "internal",
            table: "career_applications",
            column: "reference_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_career_opportunities_department_id",
            schema: "internal",
            table: "career_opportunities",
            column: "department_id");

        migrationBuilder.CreateIndex(
            name: "ix_career_opportunities_slug",
            schema: "internal",
            table: "career_opportunities",
            column: "slug",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_career_opportunities_status_published_at_deadline",
            schema: "internal",
            table: "career_opportunities",
            columns: new[] { "status", "published_at", "deadline" });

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
            name: "ix_contact_page_content_id_published_revision_id",
            schema: "internal",
            table: "contact_page_content",
            columns: new[] { "id", "published_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ux_contact_page_content_singleton_key",
            schema: "internal",
            table: "contact_page_content",
            column: "singleton_key",
            unique: true);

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
            name: "ix_cv_files_application_id",
            schema: "internal",
            table: "cv_files",
            column: "application_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_cv_files_storage_key",
            schema: "internal",
            table: "cv_files",
            column: "storage_key",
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
            name: "ux_entra_role_assignment_audit_events_tenant_event",
            schema: "internal",
            table: "entra_role_assignment_audit_events",
            columns: new[] { "tenant_id", "entra_event_id" },
            unique: true);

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
            name: "ix_home_page_content_id_published_revision_id",
            schema: "internal",
            table: "home_page_content",
            columns: new[] { "id", "published_revision_id" });

        migrationBuilder.CreateIndex(
            name: "ux_home_page_content_singleton_key",
            schema: "internal",
            table: "home_page_content",
            column: "singleton_key",
            unique: true);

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
            name: "ix_meeting_bookings_business_status_created_at",
            schema: "internal",
            table: "meeting_bookings",
            columns: new[] { "business_status", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_meeting_bookings_idempotency_key",
            schema: "internal",
            table: "meeting_bookings",
            column: "idempotency_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_meeting_bookings_reference_code",
            schema: "internal",
            table: "meeting_bookings",
            column: "reference_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_notification_outbox_status_next_attempt_at",
            schema: "internal",
            table: "notification_outbox",
            columns: new[] { "status", "next_attempt_at" });

        migrationBuilder.CreateIndex(
            name: "ix_opportunity_skills_opportunity_id_display_order",
            schema: "internal",
            table: "opportunity_skills",
            columns: new[] { "opportunity_id", "display_order" });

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
            name: "ix_service_request_attachments_service_request_id",
            schema: "internal",
            table: "service_request_attachments",
            column: "service_request_id");

        migrationBuilder.CreateIndex(
            name: "ix_service_request_attachments_storage_key",
            schema: "internal",
            table: "service_request_attachments",
            column: "storage_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_service_request_status_history_service_request_id",
            schema: "internal",
            table: "service_request_status_history",
            column: "service_request_id");

        migrationBuilder.CreateIndex(
            name: "ix_service_requests_business_status_created_at",
            schema: "internal",
            table: "service_requests",
            columns: new[] { "business_status", "created_at" });

        migrationBuilder.CreateIndex(
            name: "ix_service_requests_department_id",
            schema: "internal",
            table: "service_requests",
            column: "department_id");

        migrationBuilder.CreateIndex(
            name: "ix_service_requests_idempotency_key",
            schema: "internal",
            table: "service_requests",
            column: "idempotency_key",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_service_requests_reference_code",
            schema: "internal",
            table: "service_requests",
            column: "reference_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_service_requests_service_id_department_id",
            schema: "internal",
            table: "service_requests",
            columns: new[] { "service_id", "department_id" });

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

        migrationBuilder.CreateIndex(
            name: "ux_website_department_organization_links_org_dept",
            schema: "internal",
            table: "website_department_organization_links",
            column: "organization_department_id",
            unique: true);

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
            name: "ux_website_departments_public_route_key",
            schema: "internal",
            table: "website_departments",
            column: "public_route_key",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_career_application_status_history_career_applications_caree~",
            schema: "internal",
            table: "career_application_status_history",
            column: "career_application_id",
            principalSchema: "internal",
            principalTable: "career_applications",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_career_applications_career_opportunities_opportunity_id",
            schema: "internal",
            table: "career_applications",
            column: "opportunity_id",
            principalSchema: "internal",
            principalTable: "career_opportunities",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_career_opportunities_website_departments_department_id",
            schema: "internal",
            table: "career_opportunities",
            column: "department_id",
            principalSchema: "internal",
            principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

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
            name: "FK_contact_catalog_entries_contact_catalog_revisions_contact_c~",
            schema: "internal",
            table: "contact_catalog_entries",
            column: "contact_catalog_revision_id",
            principalSchema: "internal",
            principalTable: "contact_catalog_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_contact_catalog_entries_contact_channels_contact_channel_id",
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
            name: "FK_contact_catalog_revisions_contact_catalogs_contact_catalog_~",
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
            name: "FK_contact_channel_revisions_contact_channels_contact_channel_~",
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
            name: "FK_department_catalog_entries_department_catalog_revisions_dep~",
            schema: "internal",
            table: "department_catalog_entries",
            column: "department_catalog_revision_id",
            principalSchema: "internal",
            principalTable: "department_catalog_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_department_catalog_entries_website_departments_department_id",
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
            name: "FK_department_catalog_revisions_department_catalogs_department~",
            schema: "internal",
            table: "department_catalog_revisions",
            column: "department_catalog_id",
            principalSchema: "internal",
            principalTable: "department_catalogs",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_department_feature_revisions_department_revisions_departmen~",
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
            name: "FK_department_revisions_website_departments_department_id",
            schema: "internal",
            table: "department_revisions",
            column: "department_id",
            principalSchema: "internal",
            principalTable: "website_departments",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_home_content_block_revisions_home_page_content_revisions_ho~",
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
            name: "FK_legal_document_paragraph_revisions_legal_document_section_r~",
            schema: "internal",
            table: "legal_document_paragraph_revisions",
            column: "legal_document_section_revision_id",
            principalSchema: "internal",
            principalTable: "legal_document_section_revisions",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_legal_document_revisions_legal_documents_legal_document_id",
            schema: "internal",
            table: "legal_document_revisions",
            column: "legal_document_id",
            principalSchema: "internal",
            principalTable: "legal_documents",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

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
            name: "FK_service_request_attachments_service_requests_service_reques~",
            schema: "internal",
            table: "service_request_attachments",
            column: "service_request_id",
            principalSchema: "internal",
            principalTable: "service_requests",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_service_request_status_history_service_requests_service_req~",
            schema: "internal",
            table: "service_request_status_history",
            column: "service_request_id",
            principalSchema: "internal",
            principalTable: "service_requests",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_service_requests_services_service_id_department_id",
            schema: "internal",
            table: "service_requests",
            columns: new[] { "service_id", "department_id" },
            principalSchema: "internal",
            principalTable: "services",
            principalColumns: new[] { "id", "department_id" },
            onDelete: ReferentialAction.Restrict);

        migrationBuilder.AddForeignKey(
            name: "FK_service_revisions_services_service_id",
            schema: "internal",
            table: "service_revisions",
            column: "service_id",
            principalSchema: "internal",
            principalTable: "services",
            principalColumn: "id",
            onDelete: ReferentialAction.Restrict);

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

        string[] immutableTables =
        [
            "company_profile_revisions",
                "home_content_block_revisions",
                "home_page_content_revisions",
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
                "contact_page_content_revisions",
                "contact_page_section_revisions",
                "legal_document_revisions",
                "legal_document_section_revisions",
                "legal_document_paragraph_revisions",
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
                    BEFORE UPDATE OR DELETE ON internal.{table}
                    FOR EACH ROW
                    EXECUTE FUNCTION internal.asq_forbid_mutation_of_immutable_history();
                    """);
        }

        // Deterministic website department roots (IDs preserved from PublicApi).
        var seededAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        migrationBuilder.InsertData(
            schema: "internal",
            table: "website_departments",
            columns: new[]
            {
                    "id", "name", "slug", "public_route_key", "summary", "description",
                    "is_published", "display_order", "active_draft_revision_id", "published_revision_id",
                    "published_event_id", "is_archived", "row_version", "created_at", "updated_at"
            },
            values: new object[,]
            {
                    {
                        new Guid("11111111-1111-1111-1111-111111111101"),
                        "IT Solutions", "it-solutions", "it",
                        "Technology solutions that help organizations plan, build, and operate digital products.",
                        "IT Solutions delivers software, infrastructure, and digital product capabilities for A Square clients.",
                        false, 1, null, null, null, false, 0L, seededAt, seededAt
                    },
                    {
                        new Guid("11111111-1111-1111-1111-111111111102"),
                        "Event Coordination", "event-coordination", "event-planning",
                        "End-to-end coordination for campus and professional events with clear delivery ownership.",
                        "Event Coordination plans and executes events with reliable logistics, staffing, and client communication.",
                        false, 2, null, null, null, false, 0L, seededAt, seededAt
                    },
                    {
                        new Guid("11111111-1111-1111-1111-111111111103"),
                        "Marketing", "marketing", "marketing",
                        "Brand, content, and campaign support that communicates A Square capabilities clearly.",
                        "Marketing produces approved public messaging, campaigns, and content that support client discovery.",
                        false, 3, null, null, null, false, 0L, seededAt, seededAt
                    },
            });

        var linkAt = new DateTimeOffset(2026, 9, 2, 0, 0, 0, TimeSpan.Zero);
        migrationBuilder.InsertData(
            schema: "internal",
            table: "website_department_organization_links",
            columns: new[] { "website_department_id", "organization_department_id", "created_at" },
            values: new object[,]
            {
                    { new Guid("11111111-1111-1111-1111-111111111101"), new Guid("10000000-0000-0000-0000-000000000001"), linkAt },
                    { new Guid("11111111-1111-1111-1111-111111111103"), new Guid("10000000-0000-0000-0000-000000000002"), linkAt },
                    { new Guid("11111111-1111-1111-1111-111111111102"), new Guid("10000000-0000-0000-0000-000000000003"), linkAt },
            });

    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            "DROP FUNCTION IF EXISTS internal.asq_forbid_mutation_of_immutable_history() CASCADE;");

        migrationBuilder.DropForeignKey(
            name: "FK_department_revisions_website_departments_department_id",
            schema: "internal",
            table: "department_revisions");

        migrationBuilder.DropForeignKey(
            name: "FK_service_catalogs_website_departments_department_id",
            schema: "internal",
            table: "service_catalogs");

        migrationBuilder.DropForeignKey(
            name: "FK_services_website_departments_department_id",
            schema: "internal",
            table: "services");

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
            name: "FK_contact_catalogs_company_profile_company_profile_id",
            schema: "internal",
            table: "contact_catalogs");

        migrationBuilder.DropForeignKey(
            name: "FK_contact_channels_company_profile_company_profile_id",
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
            name: "FK_contact_channel_revisions_contact_channels_contact_channel_~",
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
            name: "fk_home_page_content_active_draft_revision",
            schema: "internal",
            table: "home_page_content");

        migrationBuilder.DropForeignKey(
            name: "fk_home_page_content_published_revision",
            schema: "internal",
            table: "home_page_content");

        migrationBuilder.DropForeignKey(
            name: "FK_legal_document_revisions_legal_documents_legal_document_id",
            schema: "internal",
            table: "legal_document_revisions");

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
            name: "FK_service_revisions_services_service_id",
            schema: "internal",
            table: "service_revisions");

        migrationBuilder.DropTable(
            name: "career_application_status_history",
            schema: "internal");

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
            name: "cv_files",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_catalog_entries",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_feature_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "entra_role_assignment_audit_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "home_content_block_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "legal_document_paragraph_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "meeting_bookings",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "notification_outbox",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "opportunity_skills",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "portfolio_media",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_catalog_entries",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_request_attachments",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_request_status_history",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "website_department_organization_links",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "career_applications",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "legal_document_section_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "portfolio_items",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_requests",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "career_opportunities",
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
            name: "department_catalog_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_catalogs",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "department_catalog_publication_events",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "home_page_content_revisions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "home_page_content",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "legal_documents",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "legal_document_revisions",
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
    }
}
