using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddSharedAudit : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "shared_audit_events",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                actor_kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "Employee"),
                actor_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                actor_subject_id = table.Column<Guid>(type: "uuid", nullable: true),
                module_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                action_code = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                resource_type = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                before_snapshot = table.Column<string>(type: "jsonb", nullable: true),
                after_snapshot = table.Column<string>(type: "jsonb", nullable: true),
                snapshot_schema_version = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shared_audit_events", x => x.id);
                table.CheckConstraint("ck_shared_audit_events_action_code", "btrim(action_code) <> ''");
                table.CheckConstraint("ck_shared_audit_events_actor", "(actor_kind = 'Employee' AND actor_employee_id IS NOT NULL AND actor_subject_id IS NULL)\nOR\n(actor_kind IN ('Worker', 'MachineClient') AND actor_employee_id IS NULL AND actor_subject_id IS NOT NULL)");
                table.CheckConstraint("ck_shared_audit_events_module_code", "btrim(module_code) <> ''");
                table.CheckConstraint("ck_shared_audit_events_outcome", "outcome IN ('Succeeded', 'Denied')");
                table.CheckConstraint("ck_shared_audit_events_resource_type", "btrim(resource_type) <> ''");
                table.CheckConstraint("ck_shared_audit_events_snapshot_objects", "(before_snapshot IS NULL OR jsonb_typeof(before_snapshot) = 'object') AND (after_snapshot IS NULL OR jsonb_typeof(after_snapshot) = 'object')");
                table.CheckConstraint("ck_shared_audit_events_snapshot_schema_version", "(\n    before_snapshot IS NULL\n    AND after_snapshot IS NULL\n    AND snapshot_schema_version IS NULL\n)\nOR\n(\n    (before_snapshot IS NOT NULL OR after_snapshot IS NOT NULL)\n    AND snapshot_schema_version IS NOT NULL\n    AND snapshot_schema_version >= 1\n)");
                table.ForeignKey(
                    name: "fk_shared_audit_events_actor_employee",
                    column: x => x.actor_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_shared_audit_events_actor_occurred",
            schema: "internal",
            table: "shared_audit_events",
            columns: new[] { "actor_employee_id", "occurred_at" },
            descending: new[] { false, true });

        migrationBuilder.CreateIndex(
            name: "ix_shared_audit_events_correlation_id",
            schema: "internal",
            table: "shared_audit_events",
            column: "correlation_id");

        migrationBuilder.CreateIndex(
            name: "ix_shared_audit_events_occurred_at",
            schema: "internal",
            table: "shared_audit_events",
            column: "occurred_at",
            descending: new bool[0]);

        migrationBuilder.CreateIndex(
            name: "ix_shared_audit_events_resource",
            schema: "internal",
            table: "shared_audit_events",
            columns: new[] { "resource_type", "resource_id", "occurred_at" },
            descending: new[] { false, false, true },
            filter: "resource_id IS NOT NULL");

        // Hand-added (D-033): EF cannot model triggers. Shared audit is append-only at the database level.
        migrationBuilder.Sql(
            """
            CREATE FUNCTION internal.prevent_shared_audit_mutation()
            RETURNS trigger
            LANGUAGE plpgsql
            SET search_path = pg_catalog
            AS $function$
            BEGIN
                RAISE EXCEPTION USING
                    ERRCODE = '55000',
                    MESSAGE = 'Shared audit records are append-only.';
            END;
            $function$;

            CREATE TRIGGER trg_shared_audit_events_append_only
            BEFORE UPDATE OR DELETE ON internal.shared_audit_events
            FOR EACH ROW EXECUTE FUNCTION internal.prevent_shared_audit_mutation();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP TRIGGER IF EXISTS trg_shared_audit_events_append_only ON internal.shared_audit_events;
            DROP FUNCTION IF EXISTS internal.prevent_shared_audit_mutation();
            """);

        migrationBuilder.DropTable(
            name: "shared_audit_events",
            schema: "internal");
    }
}
