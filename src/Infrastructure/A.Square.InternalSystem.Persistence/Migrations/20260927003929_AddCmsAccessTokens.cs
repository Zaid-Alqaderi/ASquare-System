using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;
/// <inheritdoc />
public partial class AddCmsAccessTokens : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The CMS link setting is replaced by the one-time CMS access flow. website_settings has never been
        // released and the column was never populated by the panel, so nothing is lost.
        migrationBuilder.DropColumn(
            name: "cms_version_link",
            schema: "internal",
            table: "website_settings");

        migrationBuilder.CreateTable(
            name: "identity_cms_access_audit_log",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                outcome = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                token_hash_prefix = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                source_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                caller_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                failure_reason = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_cms_access_audit_log", x => x.id);
                table.CheckConstraint("ck_identity_cms_access_audit_log_outcome", "(outcome = 'Success' AND failure_reason IS NULL AND employee_id IS NOT NULL) OR (outcome = 'Failure' AND failure_reason IN ('not_found', 'expired', 'already_used'))");
                table.ForeignKey(
                    name: "fk_identity_cms_access_audit_log_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_cms_opening_tokens",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                token_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                issued_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                issued_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_cms_opening_tokens", x => x.id);
                table.CheckConstraint("ck_identity_cms_opening_tokens_period", "expires_at > issued_at");
                table.CheckConstraint("ck_identity_cms_opening_tokens_used_within_life", "used_at IS NULL OR (used_at >= issued_at AND used_at <= expires_at)");
                table.ForeignKey(
                    name: "fk_identity_cms_opening_tokens_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_identity_cms_access_audit_log_employee_id",
            schema: "internal",
            table: "identity_cms_access_audit_log",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_identity_cms_access_audit_log_occurred_at",
            schema: "internal",
            table: "identity_cms_access_audit_log",
            column: "occurred_at");

        migrationBuilder.CreateIndex(
            name: "ix_identity_cms_opening_tokens_employee_issued_at",
            schema: "internal",
            table: "identity_cms_opening_tokens",
            columns: new[] { "employee_id", "issued_at" });

        migrationBuilder.CreateIndex(
            name: "ux_identity_cms_opening_tokens_token_hash",
            schema: "internal",
            table: "identity_cms_opening_tokens",
            column: "token_hash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "identity_cms_access_audit_log",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_cms_opening_tokens",
            schema: "internal");

        migrationBuilder.AddColumn<string>(
            name: "cms_version_link",
            schema: "internal",
            table: "website_settings",
            type: "character varying(2048)",
            maxLength: 2048,
            nullable: true);

        migrationBuilder.UpdateData(
            schema: "internal",
            table: "website_settings",
            keyColumn: "id",
            keyValue: new Guid("5a1b0e0c-7d2e-4c11-9a51-3f6d2b7c1001"),
            column: "cms_version_link",
            value: null);
    }
}
