using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddWebsiteSubmissions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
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
                table.PrimaryKey("pk_career_applications", x => x.id);
                table.CheckConstraint("ck_career_applications_business_status", "business_status IS NULL OR business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
                table.CheckConstraint("ck_career_applications_reference_code", "reference_code ~ '^ASQ-[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$'");
                table.CheckConstraint("ck_career_applications_security_business_coupling", "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
                table.CheckConstraint("ck_career_applications_security_status", "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
                table.ForeignKey(
                    name: "fk_career_applications_career_opportunities_opportunity_id",
                    column: x => x.opportunity_id,
                    principalSchema: "internal",
                    principalTable: "career_opportunities",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "meeting_types",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_meeting_types", x => x.id);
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
                claimed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_error = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_notification_outbox", x => x.id);
                table.CheckConstraint("ck_notification_outbox_aggregate_type", "aggregate_type IN ('CareerApplication', 'ServiceRequest', 'MeetingBooking', 'ChatMessage', 'ChatMembership')");
                table.CheckConstraint("ck_notification_outbox_attempt_count_nonnegative", "attempt_count >= 0");
                table.CheckConstraint("ck_notification_outbox_status", "status IN ('Pending', 'Processing', 'Sent', 'Failed', 'DeadLetter')");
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
                table.PrimaryKey("pk_service_requests", x => x.id);
                table.CheckConstraint("ck_service_requests_business_status", "business_status IS NULL OR business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
                table.CheckConstraint("ck_service_requests_reference_code", "reference_code ~ '^ASQ-[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$'");
                table.CheckConstraint("ck_service_requests_security_business_coupling", "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
                table.CheckConstraint("ck_service_requests_security_status", "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
                table.ForeignKey(
                    name: "fk_service_requests_departments_department_id",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_service_requests_services_service_id_department_id",
                    columns: x => new { x.service_id, x.department_id },
                    principalSchema: "internal",
                    principalTable: "services",
                    principalColumns: new[] { "id", "department_id" },
                    onDelete: ReferentialAction.Restrict);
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
                table.PrimaryKey("pk_career_application_status_history", x => x.id);
                table.CheckConstraint("ck_career_application_status_history_new_business_status", "new_business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
                table.CheckConstraint("ck_career_application_status_history_previous_business_status", "previous_business_status IS NULL OR previous_business_status IN ('Submitted', 'UnderReview', 'Shortlisted', 'Accepted', 'Rejected')");
                table.ForeignKey(
                    name: "fk_career_application_status_history_career_applicatio_07f488ba",
                    column: x => x.career_application_id,
                    principalSchema: "internal",
                    principalTable: "career_applications",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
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
                table.PrimaryKey("pk_cv_files", x => x.id);
                table.CheckConstraint("ck_cv_files_scan_status", "scan_status IN ('Pending', 'Clean', 'Malicious', 'Failed')");
                table.CheckConstraint("ck_cv_files_size_bytes", "size_bytes > 0 AND size_bytes <= 10000000");
                table.ForeignKey(
                    name: "fk_cv_files_career_applications_application_id",
                    column: x => x.application_id,
                    principalSchema: "internal",
                    principalTable: "career_applications",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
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
                meeting_type_id = table.Column<Guid>(type: "uuid", nullable: false),
                service_request_id = table.Column<Guid>(type: "uuid", nullable: true),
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
                table.PrimaryKey("pk_meeting_bookings", x => x.id);
                table.CheckConstraint("ck_meeting_bookings_business_status", "business_status IS NULL OR business_status IN ('Submitted', 'Confirmed', 'Rescheduled', 'Cancelled', 'Completed')");
                table.CheckConstraint("ck_meeting_bookings_duration_minutes", "duration_minutes IN (30, 60)");
                table.CheckConstraint("ck_meeting_bookings_reference_code", "reference_code ~ '^ASQ-[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$'");
                table.CheckConstraint("ck_meeting_bookings_security_business_coupling", "(security_status = 'Clean' AND business_status IS NOT NULL) OR (security_status <> 'Clean' AND business_status IS NULL)");
                table.CheckConstraint("ck_meeting_bookings_security_status", "security_status IN ('PendingScan', 'Clean', 'SecurityRejected', 'ScanFailed')");
                table.ForeignKey(
                    name: "fk_meeting_bookings_meeting_types_meeting_type_id",
                    column: x => x.meeting_type_id,
                    principalSchema: "internal",
                    principalTable: "meeting_types",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_meeting_bookings_service_requests_service_request_id",
                    column: x => x.service_request_id,
                    principalSchema: "internal",
                    principalTable: "service_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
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
                table.PrimaryKey("pk_service_request_attachments", x => x.id);
                table.CheckConstraint("ck_service_request_attachments_scan_status", "scan_status IN ('Pending', 'Clean', 'Malicious', 'Failed')");
                table.CheckConstraint("ck_service_request_attachments_size_bytes", "size_bytes > 0 AND size_bytes <= 20000000");
                table.ForeignKey(
                    name: "fk_service_request_attachments_service_requests_servic_4a95dbfe",
                    column: x => x.service_request_id,
                    principalSchema: "internal",
                    principalTable: "service_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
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
                table.PrimaryKey("pk_service_request_status_history", x => x.id);
                table.CheckConstraint("ck_service_request_status_history_new_business_status", "new_business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
                table.CheckConstraint("ck_service_request_status_history_previous_business_status", "previous_business_status IS NULL OR previous_business_status IN ('Submitted', 'Assigned', 'InReview', 'NeedsInformation', 'Accepted', 'Rejected', 'Closed')");
                table.ForeignKey(
                    name: "fk_service_request_status_history_service_requests_ser_78d02ac8",
                    column: x => x.service_request_id,
                    principalSchema: "internal",
                    principalTable: "service_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "meeting_booking_status_history",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                meeting_booking_id = table.Column<Guid>(type: "uuid", nullable: false),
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
                table.PrimaryKey("pk_meeting_booking_status_history", x => x.id);
                table.CheckConstraint("ck_meeting_booking_status_history_new_business_status", "new_business_status IN ('Submitted', 'Confirmed', 'Rescheduled', 'Cancelled', 'Completed')");
                table.CheckConstraint("ck_meeting_booking_status_history_previous_business_status", "previous_business_status IS NULL OR previous_business_status IN ('Submitted', 'Confirmed', 'Rescheduled', 'Cancelled', 'Completed')");
                table.ForeignKey(
                    name: "fk_meeting_booking_status_history_meeting_bookings_mee_2f57cc20",
                    column: x => x.meeting_booking_id,
                    principalSchema: "internal",
                    principalTable: "meeting_bookings",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            schema: "internal",
            table: "meeting_types",
            columns: new[] { "id", "code", "created_at", "is_active", "name" },
            values: new object[,]
            {
                { new Guid("a1000001-0000-4000-8000-000000000001"), "general", new DateTimeOffset(new DateTime(2026, 9, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "General" },
                { new Guid("a1000001-0000-4000-8000-000000000002"), "project", new DateTimeOffset(new DateTime(2026, 9, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "Project" },
                { new Guid("a1000001-0000-4000-8000-000000000003"), "partnership", new DateTimeOffset(new DateTime(2026, 9, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "Partnership" },
                { new Guid("a1000001-0000-4000-8000-000000000004"), "service", new DateTimeOffset(new DateTime(2026, 9, 16, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), true, "Service" }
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
            name: "ix_meeting_booking_status_history_meeting_booking_id",
            schema: "internal",
            table: "meeting_booking_status_history",
            column: "meeting_booking_id");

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
            name: "ix_meeting_bookings_meeting_type_id",
            schema: "internal",
            table: "meeting_bookings",
            column: "meeting_type_id");

        migrationBuilder.CreateIndex(
            name: "ix_meeting_bookings_reference_code",
            schema: "internal",
            table: "meeting_bookings",
            column: "reference_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_meeting_bookings_service_request_id",
            schema: "internal",
            table: "meeting_bookings",
            column: "service_request_id",
            unique: true,
            filter: "service_request_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ux_meeting_types_code",
            schema: "internal",
            table: "meeting_types",
            column: "code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_notification_outbox_status_next_attempt_at",
            schema: "internal",
            table: "notification_outbox",
            columns: new[] { "status", "next_attempt_at" });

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
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "career_application_status_history",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "cv_files",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "meeting_booking_status_history",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "notification_outbox",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_request_attachments",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_request_status_history",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "career_applications",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "meeting_bookings",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "meeting_types",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "service_requests",
            schema: "internal");
    }
}
