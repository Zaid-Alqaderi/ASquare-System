using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

    /// <inheritdoc />
    public partial class AddReportsAndPrivateNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "personal_notes",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    body = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    row_version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_personal_notes", x => x.id);
                    table.CheckConstraint("ck_personal_notes_body", "body = btrim(body, E' \\t\\n\\r') AND char_length(body) BETWEEN 1 AND 20000");
                    table.CheckConstraint("ck_personal_notes_chronology", "updated_at >= created_at AND (archived_at IS NULL OR archived_at >= created_at)");
                    table.CheckConstraint("ck_personal_notes_title", "title = btrim(title, E' \\t\\n\\r') AND char_length(title) BETWEEN 1 AND 255");
                    table.ForeignKey(
                        name: "fk_personal_notes_owner_employee",
                        column: x => x.owner_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reports",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    body = table.Column<string>(type: "character varying(20000)", maxLength: 20000, nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    submission_number = table.Column<int>(type: "integer", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    submitted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    row_version = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reports", x => x.id);
                    table.CheckConstraint("ck_reports_body", "body = btrim(body, E' \\t\\n\\r') AND char_length(body) BETWEEN 1 AND 20000");
                    table.CheckConstraint("ck_reports_chronology", "updated_at >= created_at AND (submitted_at IS NULL OR submitted_at >= created_at) AND (completed_at IS NULL OR completed_at >= created_at)");
                    table.CheckConstraint("ck_reports_lifecycle", "(status = 'Draft' AND submission_number = 0 AND submitted_at IS NULL AND completed_at IS NULL) OR (status = 'Submitted' AND submission_number > 0 AND submitted_at IS NOT NULL AND completed_at IS NULL) OR (status IN ('Returned', 'Approved') AND submission_number > 0 AND submitted_at IS NOT NULL AND completed_at IS NOT NULL)");
                    table.CheckConstraint("ck_reports_status", "status IN ('Draft', 'Submitted', 'Returned', 'Approved')");
                    table.CheckConstraint("ck_reports_submission_number", "submission_number >= 0");
                    table.CheckConstraint("ck_reports_title", "title = btrim(title, E' \\t\\n\\r') AND char_length(title) BETWEEN 1 AND 255");
                    table.ForeignKey(
                        name: "fk_reports_author_employee",
                        column: x => x.author_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "report_attachments",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stored_file_object_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_file_name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    uploaded_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    uploaded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_report_attachments", x => x.id);
                    table.CheckConstraint("ck_report_attachments_original_name", "length(btrim(original_file_name, E' \\t\\n\\r')) BETWEEN 1 AND 255");
                    table.ForeignKey(
                        name: "fk_report_attachments_report",
                        column: x => x.report_id,
                        principalSchema: "internal",
                        principalTable: "reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_report_attachments_stored_file_object",
                        column: x => x.stored_file_object_id,
                        principalSchema: "internal",
                        principalTable: "stored_file_objects",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_report_attachments_uploaded_by_employee",
                        column: x => x.uploaded_by_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "report_recipients",
                schema: "internal",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    report_id = table.Column<Guid>(type: "uuid", nullable: false),
                    submission_number = table.Column<int>(type: "integer", nullable: false),
                    reviewer_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipient_kind = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    decision = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    comment = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_report_recipients", x => x.id);
                    table.CheckConstraint("ck_report_recipients_comment", "comment IS NULL OR (comment = btrim(comment, E' \\t\\n\\r') AND char_length(comment) BETWEEN 1 AND 4000)");
                    table.CheckConstraint("ck_report_recipients_decision", "decision IN ('Pending', 'Approved', 'Returned')");
                    table.CheckConstraint("ck_report_recipients_kind", "recipient_kind IN ('DepartmentHead', 'Administration', 'CEO')");
                    table.CheckConstraint("ck_report_recipients_review_pair", "(decision = 'Pending' AND reviewed_at IS NULL AND comment IS NULL) OR (decision = 'Approved' AND reviewed_at IS NOT NULL) OR (decision = 'Returned' AND reviewed_at IS NOT NULL AND comment IS NOT NULL)");
                    table.CheckConstraint("ck_report_recipients_submission_number", "submission_number > 0");
                    table.ForeignKey(
                        name: "fk_report_recipients_report",
                        column: x => x.report_id,
                        principalSchema: "internal",
                        principalTable: "reports",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_report_recipients_reviewer_employee",
                        column: x => x.reviewer_employee_id,
                        principalSchema: "internal",
                        principalTable: "employees",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_personal_notes_owner_archived_updated_at",
                schema: "internal",
                table: "personal_notes",
                columns: new[] { "owner_employee_id", "archived_at", "updated_at" });

            migrationBuilder.CreateIndex(
                name: "ix_report_attachments_report_uploaded_at",
                schema: "internal",
                table: "report_attachments",
                columns: new[] { "report_id", "uploaded_at" });

            migrationBuilder.CreateIndex(
                name: "ix_report_attachments_uploaded_by_employee_id",
                schema: "internal",
                table: "report_attachments",
                column: "uploaded_by_employee_id");

            migrationBuilder.CreateIndex(
                name: "ux_report_attachments_stored_object",
                schema: "internal",
                table: "report_attachments",
                column: "stored_file_object_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_report_recipients_reviewer_decision_assigned_at",
                schema: "internal",
                table: "report_recipients",
                columns: new[] { "reviewer_employee_id", "decision", "assigned_at" });

            migrationBuilder.CreateIndex(
                name: "ux_report_recipients_submission_reviewer",
                schema: "internal",
                table: "report_recipients",
                columns: new[] { "report_id", "submission_number", "reviewer_employee_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_reports_author_updated_at",
                schema: "internal",
                table: "reports",
                columns: new[] { "author_employee_id", "updated_at" });

            migrationBuilder.CreateIndex(
                name: "ix_reports_status_updated_at",
                schema: "internal",
                table: "reports",
                columns: new[] { "status", "updated_at" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "personal_notes",
                schema: "internal");

            migrationBuilder.DropTable(
                name: "report_attachments",
                schema: "internal");

            migrationBuilder.DropTable(
                name: "report_recipients",
                schema: "internal");

            migrationBuilder.DropTable(
                name: "reports",
                schema: "internal");
        }
}
