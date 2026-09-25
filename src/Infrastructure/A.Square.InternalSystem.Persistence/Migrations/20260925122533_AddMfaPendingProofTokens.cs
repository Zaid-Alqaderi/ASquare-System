using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddMfaPendingProofTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "identity_mfa_pending_proof_tokens",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                consumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_mfa_pending_proof_tokens", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_mfa_pending_proof_tokens_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_identity_mfa_pending_proof_tokens_employee_consumed_at",
            schema: "internal",
            table: "identity_mfa_pending_proof_tokens",
            columns: new[] { "employee_id", "consumed_at" });

        migrationBuilder.CreateIndex(
            name: "ux_identity_mfa_pending_proof_tokens_token_hash",
            schema: "internal",
            table: "identity_mfa_pending_proof_tokens",
            column: "token_hash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "identity_mfa_pending_proof_tokens",
            schema: "internal");
    }
}
