using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class DropEntraRoleAssignmentAuditEvents : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            DROP TRIGGER IF EXISTS trg_entra_role_assignment_audit_events_immutable ON internal.entra_role_assignment_audit_events;
            """);

        migrationBuilder.DropTable(
            name: "entra_role_assignment_audit_events",
            schema: "internal");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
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

        migrationBuilder.CreateIndex(
            name: "ux_entra_role_assignment_audit_events_tenant_event",
            schema: "internal",
            table: "entra_role_assignment_audit_events",
            columns: new[] { "tenant_id", "entra_event_id" },
            unique: true);

        migrationBuilder.Sql(
            """
            CREATE TRIGGER trg_entra_role_assignment_audit_events_immutable
            BEFORE UPDATE OR DELETE ON internal.entra_role_assignment_audit_events
            FOR EACH ROW
            EXECUTE FUNCTION internal.asq_forbid_mutation_of_immutable_history();
            """);
    }
}
