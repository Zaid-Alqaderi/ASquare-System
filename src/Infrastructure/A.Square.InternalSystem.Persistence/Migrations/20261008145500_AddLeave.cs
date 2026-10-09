using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddLeave : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "leave_requests",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: true),
                leave_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                end_date = table.Column<DateOnly>(type: "date", nullable: false),
                reason = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancelled_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_leave_requests", x => x.id);
                table.CheckConstraint("ck_leave_requests_cancel_pair", "(cancelled_at IS NULL AND cancelled_by_employee_id IS NULL)\nOR\n(cancelled_at IS NOT NULL AND cancelled_by_employee_id IS NOT NULL)");
                table.CheckConstraint("ck_leave_requests_date_range", "end_date >= start_date");
                table.CheckConstraint("ck_leave_requests_leave_type", "leave_type IN ('Annual', 'Sick', 'Unpaid', 'Other')");
                table.CheckConstraint("ck_leave_requests_status", "status IN ('PendingHod', 'PendingAdministration', 'PendingCeo', 'Approved', 'Rejected', 'ChangesRequested', 'Cancelled')");
            });

        migrationBuilder.CreateTable(
            name: "leave_approval_steps",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                leave_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                stage_order = table.Column<int>(type: "integer", nullable: false),
                stage = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                decided_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                decided_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                comment = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_leave_approval_steps", x => x.id);
                table.CheckConstraint("ck_leave_approval_steps_decision", "decision IN ('Pending', 'Approved', 'Rejected', 'ChangesRequested', 'Skipped')");
                table.CheckConstraint("ck_leave_approval_steps_stage", "stage IN ('HOD', 'Administration', 'CEO')");
                table.ForeignKey(
                    name: "fk_leave_approval_steps_leave_request",
                    column: x => x.leave_request_id,
                    principalSchema: "internal",
                    principalTable: "leave_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ux_leave_approval_steps_request_id_stage_order",
            schema: "internal",
            table: "leave_approval_steps",
            columns: new[] { "leave_request_id", "stage_order" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_leave_requests_department_id_status",
            schema: "internal",
            table: "leave_requests",
            columns: new[] { "department_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_leave_requests_employee_id_date_range",
            schema: "internal",
            table: "leave_requests",
            columns: new[] { "employee_id", "start_date", "end_date" });

        migrationBuilder.CreateIndex(
            name: "ix_leave_requests_employee_id_status",
            schema: "internal",
            table: "leave_requests",
            columns: new[] { "employee_id", "status" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "leave_approval_steps",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "leave_requests",
            schema: "internal");
    }
}
