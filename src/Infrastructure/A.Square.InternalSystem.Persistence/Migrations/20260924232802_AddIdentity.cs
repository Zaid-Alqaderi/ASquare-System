using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddIdentity : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "identity_employee_activations",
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
                table.PrimaryKey("pk_identity_employee_activations", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_employee_activations_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_employee_credentials",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                authentication_version = table.Column<long>(type: "bigint", nullable: false),
                mfa_enabled = table.Column<bool>(type: "boolean", nullable: false),
                failed_login_count = table.Column<int>(type: "integer", nullable: false),
                lockout_level = table.Column<int>(type: "integer", nullable: false),
                lockout_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                last_login_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                suspended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_employee_credentials", x => x.id);
                table.CheckConstraint("ck_identity_employee_credentials_authentication_version", "authentication_version >= 1");
                table.CheckConstraint("ck_identity_employee_credentials_hash", "btrim(password_hash) <> ''");
                table.CheckConstraint("ck_identity_employee_credentials_lockout", "failed_login_count >= 0 AND lockout_level BETWEEN 0 AND 4");
                table.ForeignKey(
                    name: "fk_identity_employee_credentials_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_employee_sessions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                bound_authentication_version = table.Column<long>(type: "bigint", nullable: false),
                refresh_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_activity_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                replaced_by_session_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_employee_sessions", x => x.id);
                table.CheckConstraint("ck_identity_employee_sessions_period", "expires_at > created_at");
                table.ForeignKey(
                    name: "fk_identity_employee_sessions_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_identity_employee_sessions_replaced_by_session",
                    column: x => x.replaced_by_session_id,
                    principalSchema: "internal",
                    principalTable: "identity_employee_sessions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_machine_clients",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                client_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                disabled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_machine_clients", x => x.id);
                table.CheckConstraint("ck_identity_machine_clients_status", "status IN ('Active', 'Disabled')");
            });

        migrationBuilder.CreateTable(
            name: "identity_mfa_enrollment_tokens",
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
                table.PrimaryKey("pk_identity_mfa_enrollment_tokens", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_mfa_enrollment_tokens_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_mfa_enrollments",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                method_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                protected_secret = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                confirmed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_mfa_enrollments", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_mfa_enrollments_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_mfa_methods",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                method_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                protected_secret = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                is_verified = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                verified_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                disabled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_mfa_methods", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_mfa_methods_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_password_reset_tokens",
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
                table.PrimaryKey("pk_identity_password_reset_tokens", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_password_reset_tokens_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_recovery_codes",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                code_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                used_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_recovery_codes", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_recovery_codes_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_workers",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                secret_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                previous_secret_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                previous_secret_expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                disabled_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_workers", x => x.id);
                table.CheckConstraint("ck_identity_workers_name", "btrim(name) <> ''");
                table.CheckConstraint("ck_identity_workers_previous_secret", "(previous_secret_hash IS NULL) = (previous_secret_expires_at IS NULL)");
                table.CheckConstraint("ck_identity_workers_previous_secret_hash", "previous_secret_hash IS NULL OR previous_secret_hash ~ '^[a-f0-9]{64}$'");
                table.CheckConstraint("ck_identity_workers_secret_hash", "secret_hash ~ '^[a-f0-9]{64}$'");
                table.CheckConstraint("ck_identity_workers_status", "status IN ('Active', 'Disabled')");
            });

        migrationBuilder.CreateTable(
            name: "identity_machine_client_credentials",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                machine_client_id = table.Column<Guid>(type: "uuid", nullable: false),
                secret_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_machine_client_credentials", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_machine_client_credentials_client",
                    column: x => x.machine_client_id,
                    principalSchema: "internal",
                    principalTable: "identity_machine_clients",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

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

        migrationBuilder.CreateTable(
            name: "identity_mfa_challenges",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                enrollment_id = table.Column<Guid>(type: "uuid", nullable: true),
                purpose = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                failed_attempt_count = table.Column<int>(type: "integer", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                expires_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_mfa_challenges", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_mfa_challenges_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_identity_mfa_challenges_enrollment",
                    column: x => x.enrollment_id,
                    principalSchema: "internal",
                    principalTable: "identity_mfa_enrollments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_identity_employee_activations_employee_id",
            schema: "internal",
            table: "identity_employee_activations",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_identity_employee_activations_active_token_hash",
            schema: "internal",
            table: "identity_employee_activations",
            column: "token_hash",
            unique: true,
            filter: "consumed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_identity_employee_credentials_active_employee",
            schema: "internal",
            table: "identity_employee_credentials",
            column: "employee_id",
            unique: true,
            filter: "revoked_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_identity_employee_sessions_employee_revoked_at",
            schema: "internal",
            table: "identity_employee_sessions",
            columns: new[] { "employee_id", "revoked_at" });

        migrationBuilder.CreateIndex(
            name: "ix_identity_employee_sessions_replaced_by_session_id",
            schema: "internal",
            table: "identity_employee_sessions",
            column: "replaced_by_session_id");

        migrationBuilder.CreateIndex(
            name: "ux_identity_employee_sessions_active_refresh_hash",
            schema: "internal",
            table: "identity_employee_sessions",
            column: "refresh_hash",
            unique: true,
            filter: "revoked_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_identity_machine_client_credentials_machine_client_id",
            schema: "internal",
            table: "identity_machine_client_credentials",
            column: "machine_client_id");

        migrationBuilder.CreateIndex(
            name: "ux_identity_machine_client_scopes_client_scope",
            schema: "internal",
            table: "identity_machine_client_scopes",
            columns: new[] { "machine_client_id", "scope" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_machine_clients_client_id",
            schema: "internal",
            table: "identity_machine_clients",
            column: "client_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_identity_mfa_challenges_employee_completion",
            schema: "internal",
            table: "identity_mfa_challenges",
            columns: new[] { "employee_id", "completed_at", "expires_at" });

        migrationBuilder.CreateIndex(
            name: "ix_identity_mfa_challenges_enrollment_id",
            schema: "internal",
            table: "identity_mfa_challenges",
            column: "enrollment_id");

        migrationBuilder.CreateIndex(
            name: "ix_identity_mfa_enrollment_tokens_employee_id",
            schema: "internal",
            table: "identity_mfa_enrollment_tokens",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_identity_mfa_enrollment_tokens_active_token_hash",
            schema: "internal",
            table: "identity_mfa_enrollment_tokens",
            column: "token_hash",
            unique: true,
            filter: "consumed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_identity_mfa_enrollments_employee_confirmed_at",
            schema: "internal",
            table: "identity_mfa_enrollments",
            columns: new[] { "employee_id", "confirmed_at" });

        migrationBuilder.CreateIndex(
            name: "ux_identity_mfa_methods_active_employee",
            schema: "internal",
            table: "identity_mfa_methods",
            column: "employee_id",
            unique: true,
            filter: "is_verified = TRUE AND disabled_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_identity_password_reset_tokens_employee_id",
            schema: "internal",
            table: "identity_password_reset_tokens",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_identity_password_reset_tokens_active_token_hash",
            schema: "internal",
            table: "identity_password_reset_tokens",
            column: "token_hash",
            unique: true,
            filter: "consumed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_identity_recovery_codes_employee_code_hash",
            schema: "internal",
            table: "identity_recovery_codes",
            columns: new[] { "employee_id", "code_hash" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_workers_name",
            schema: "internal",
            table: "identity_workers",
            column: "name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_workers_secret_hash",
            schema: "internal",
            table: "identity_workers",
            column: "secret_hash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "identity_employee_activations",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_employee_credentials",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_employee_sessions",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_machine_client_credentials",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_machine_client_scopes",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_mfa_challenges",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_mfa_enrollment_tokens",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_mfa_methods",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_password_reset_tokens",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_recovery_codes",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_workers",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_machine_clients",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "identity_mfa_enrollments",
            schema: "internal");
    }
}
