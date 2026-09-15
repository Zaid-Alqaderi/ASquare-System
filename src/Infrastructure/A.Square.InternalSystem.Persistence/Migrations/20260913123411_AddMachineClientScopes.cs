using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddMachineClientScopes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "identity_machine_client_scopes",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                machine_client_id = table.Column<Guid>(type: "uuid", nullable: false),
                scope = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_machine_client_scopes", x => x.id);
                table.CheckConstraint("ck_identity_machine_client_scopes_scope", "btrim(scope) <> ''");
                table.ForeignKey(
                    name: "fk_identity_machine_client_scopes_client",
                    column: x => x.machine_client_id,
                    principalSchema: "internal",
                    principalTable: "identity_machine_clients",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ux_identity_machine_client_scopes_client_scope",
            schema: "internal",
            table: "identity_machine_client_scopes",
            columns: new[] { "machine_client_id", "scope" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "identity_machine_client_scopes",
            schema: "internal");
    }
}
