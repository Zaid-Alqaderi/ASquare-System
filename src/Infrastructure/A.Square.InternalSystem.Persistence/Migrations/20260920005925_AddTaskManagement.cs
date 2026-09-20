using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddTaskManagement : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "tasks",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                description = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                priority = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                deadline_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                time_zone_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                cancelled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                cancelled_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                archived_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                archived_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_tasks", x => x.id);
                table.CheckConstraint("ck_tasks_archive_pair", "(archived_at IS NULL AND archived_by_employee_id IS NULL)\r\nOR\r\n(archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)");
                table.CheckConstraint("ck_tasks_cancel_pair", "(cancelled_at IS NULL AND cancelled_by_employee_id IS NULL)\r\nOR\r\n(cancelled_at IS NOT NULL AND cancelled_by_employee_id IS NOT NULL)");
                table.CheckConstraint("ck_tasks_description_nonempty_when_present", "description IS NULL OR length(btrim(description)) > 0");
                table.CheckConstraint("ck_tasks_priority", "priority IN ('Low', 'Normal', 'High', 'Urgent')");
                table.CheckConstraint("ck_tasks_time_zone_id_nonempty", "length(btrim(time_zone_id)) > 0");
                table.CheckConstraint("ck_tasks_timestamp_chronology", "updated_at >= created_at\r\nAND (cancelled_at IS NULL OR cancelled_at >= created_at)\r\nAND (archived_at IS NULL OR archived_at >= created_at)\r\nAND (archived_at IS NULL OR updated_at >= archived_at)");
                table.CheckConstraint("ck_tasks_title_nonempty", "length(btrim(title)) > 0");
                table.ForeignKey(
                    name: "fk_tasks_archived_by",
                    column: x => x.archived_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tasks_cancelled_by",
                    column: x => x.cancelled_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_tasks_created_by",
                    column: x => x.created_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "task_assignments",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                task_id = table.Column<Guid>(type: "uuid", nullable: false),
                assignee_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                assignee_department_id_snapshot = table.Column<Guid>(type: "uuid", nullable: true),
                status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                assigned_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                accepted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                rejected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                rejection_reason = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                withdrawn_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                withdrawn_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                replacement_assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_task_assignments", x => x.id);
                table.CheckConstraint("ck_task_assignments_completed", "status <> 'Completed' OR completed_at IS NOT NULL");
                table.CheckConstraint("ck_task_assignments_rejection", "status <> 'Rejected' OR (rejected_at IS NOT NULL AND length(btrim(coalesce(rejection_reason, ''))) > 0)");
                table.CheckConstraint("ck_task_assignments_replacement", "status <> 'Replaced' OR (replacement_assignment_id IS NOT NULL AND replacement_assignment_id <> id)");
                table.CheckConstraint("ck_task_assignments_status", "status IN ('PendingAcceptance', 'Accepted', 'InProgress', 'Completed', 'Rejected', 'Withdrawn', 'Replaced')");
                table.CheckConstraint("ck_task_assignments_withdrawal", "status <> 'Withdrawn' OR (withdrawn_at IS NOT NULL AND withdrawn_by_employee_id IS NOT NULL)");
                table.ForeignKey(
                    name: "fk_task_assignments_assigned_by",
                    column: x => x.assigned_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_task_assignments_assignee",
                    column: x => x.assignee_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_task_assignments_department_snapshot",
                    column: x => x.assignee_department_id_snapshot,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_task_assignments_replacement",
                    column: x => x.replacement_assignment_id,
                    principalSchema: "internal",
                    principalTable: "task_assignments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_task_assignments_task",
                    column: x => x.task_id,
                    principalSchema: "internal",
                    principalTable: "tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_task_assignments_withdrawn_by",
                    column: x => x.withdrawn_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "task_assignment_status_history",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                task_assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                previous_status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                new_status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                changed_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                version_before = table.Column<Guid>(type: "uuid", nullable: false),
                version_after = table.Column<Guid>(type: "uuid", nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_task_assignment_status_history", x => x.id);
                table.CheckConstraint("ck_task_assignment_status_history_rejection_reason", "new_status <> 'Rejected' OR length(btrim(coalesce(reason, ''))) > 0");
                table.CheckConstraint("ck_task_assignment_status_history_transition", "previous_status <> new_status AND version_before <> version_after");
                table.ForeignKey(
                    name: "fk_task_assignment_status_history_assignment",
                    column: x => x.task_assignment_id,
                    principalSchema: "internal",
                    principalTable: "task_assignments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_task_assignment_status_history_changed_by",
                    column: x => x.changed_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_task_assignment_status_history_changed_at",
            schema: "internal",
            table: "task_assignment_status_history",
            columns: new[] { "task_assignment_id", "changed_at" });

        migrationBuilder.CreateIndex(
            name: "ix_task_assignment_status_history_changed_by_employee_id",
            schema: "internal",
            table: "task_assignment_status_history",
            column: "changed_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_task_assignment_status_history_operation",
            schema: "internal",
            table: "task_assignment_status_history",
            columns: new[] { "task_assignment_id", "operation_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_task_assignments_assigned_by_employee_id",
            schema: "internal",
            table: "task_assignments",
            column: "assigned_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_task_assignments_assignee_status",
            schema: "internal",
            table: "task_assignments",
            columns: new[] { "assignee_employee_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_task_assignments_department_status",
            schema: "internal",
            table: "task_assignments",
            columns: new[] { "assignee_department_id_snapshot", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_task_assignments_replacement_assignment_id",
            schema: "internal",
            table: "task_assignments",
            column: "replacement_assignment_id");

        migrationBuilder.CreateIndex(
            name: "ix_task_assignments_task_status",
            schema: "internal",
            table: "task_assignments",
            columns: new[] { "task_id", "status" });

        migrationBuilder.CreateIndex(
            name: "ix_task_assignments_withdrawn_by_employee_id",
            schema: "internal",
            table: "task_assignments",
            column: "withdrawn_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_task_assignments_unresolved_assignee",
            schema: "internal",
            table: "task_assignments",
            columns: new[] { "task_id", "assignee_employee_id" },
            unique: true,
            filter: "status IN ('PendingAcceptance', 'Accepted', 'InProgress', 'Rejected')");

        migrationBuilder.CreateIndex(
            name: "ix_tasks_archived_at_updated_at",
            schema: "internal",
            table: "tasks",
            columns: new[] { "archived_at", "updated_at" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_archived_by_employee_id",
            schema: "internal",
            table: "tasks",
            column: "archived_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_tasks_cancelled_by_employee_id",
            schema: "internal",
            table: "tasks",
            column: "cancelled_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_tasks_created_by_archived_at",
            schema: "internal",
            table: "tasks",
            columns: new[] { "created_by_employee_id", "archived_at" });

        migrationBuilder.CreateIndex(
            name: "ix_tasks_deadline_at",
            schema: "internal",
            table: "tasks",
            column: "deadline_at");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "task_assignment_status_history",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "task_assignments",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "tasks",
            schema: "internal");
    }
}
