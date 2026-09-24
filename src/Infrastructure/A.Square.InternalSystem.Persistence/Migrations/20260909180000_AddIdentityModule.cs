using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class AddIdentityModule : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "internal");

        migrationBuilder.CreateTable(
            name: "identity_employees",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                normalized_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                first_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                last_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: true),
                authentication_version = table.Column<long>(type: "bigint", nullable: false),
                mfa_enabled = table.Column<bool>(type: "boolean", nullable: false),
                failed_login_count = table.Column<int>(type: "integer", nullable: false),
                lockout_level = table.Column<int>(type: "integer", nullable: false),
                lockout_until = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                last_login_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                offboarded_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_employees", x => x.id);
                table.CheckConstraint(
                    "ck_identity_employees_status",
                    "status IN ('Pending', 'Active', 'Suspended', 'Locked', 'Disabled', 'Offboarded')");
                table.CheckConstraint(
                    "ck_identity_employees_email_normalized",
                    "btrim(email) <> '' AND normalized_email = upper(btrim(email))");
                table.CheckConstraint("ck_identity_employees_authentication_version", "authentication_version >= 1");
            });

        migrationBuilder.CreateTable(
            name: "identity_roles",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                normalized_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_roles", x => x.id);
                table.CheckConstraint(
                    "ck_identity_roles_name_normalized",
                    "btrim(name) <> '' AND normalized_name = upper(btrim(name))");
            });

        migrationBuilder.CreateTable(
            name: "identity_permissions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                normalized_name = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_permissions", x => x.id);
                table.CheckConstraint(
                    "ck_identity_permissions_name_normalized",
                    "btrim(name) <> '' AND normalized_name = upper(btrim(name))");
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
            name: "identity_employee_credentials",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_employee_credentials", x => x.id);
                table.CheckConstraint("ck_identity_employee_credentials_hash", "btrim(password_hash) <> ''");
                table.ForeignKey(
                    name: "fk_identity_employee_credentials_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "identity_employees",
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
                    principalTable: "identity_employees",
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
                    principalTable: "identity_employees",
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
                    principalTable: "identity_employees",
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
                    principalTable: "identity_employees",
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
                    principalTable: "identity_employees",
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
                    principalTable: "identity_employees",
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
                    principalTable: "identity_employees",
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

        migrationBuilder.CreateTable(
            name: "identity_employee_roles",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                role_id = table.Column<Guid>(type: "uuid", nullable: false),
                assigned_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                revoked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_employee_roles", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_employee_roles_assigned_by_employee",
                    column: x => x.assigned_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "identity_employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_identity_employee_roles_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "identity_employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_identity_employee_roles_role",
                    column: x => x.role_id,
                    principalSchema: "internal",
                    principalTable: "identity_roles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "identity_role_permissions",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                role_id = table.Column<Guid>(type: "uuid", nullable: false),
                permission_id = table.Column<Guid>(type: "uuid", nullable: false),
                granted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_identity_role_permissions", x => x.id);
                table.ForeignKey(
                    name: "fk_identity_role_permissions_permission",
                    column: x => x.permission_id,
                    principalSchema: "internal",
                    principalTable: "identity_permissions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_identity_role_permissions_role",
                    column: x => x.role_id,
                    principalSchema: "internal",
                    principalTable: "identity_roles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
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

        migrationBuilder.CreateIndex(
            name: "ux_identity_employees_normalized_email",
            schema: "internal",
            table: "identity_employees",
            column: "normalized_email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_identity_employees_status",
            schema: "internal",
            table: "identity_employees",
            column: "status");

        migrationBuilder.CreateIndex(
            name: "ux_identity_roles_normalized_name",
            schema: "internal",
            table: "identity_roles",
            column: "normalized_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_permissions_normalized_name",
            schema: "internal",
            table: "identity_permissions",
            column: "normalized_name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_machine_clients_client_id",
            schema: "internal",
            table: "identity_machine_clients",
            column: "client_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_identity_employee_credentials_active_employee",
            schema: "internal",
            table: "identity_employee_credentials",
            column: "employee_id",
            unique: true,
            filter: "revoked_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_identity_employee_sessions_active_refresh_hash",
            schema: "internal",
            table: "identity_employee_sessions",
            column: "refresh_hash",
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
            name: "ux_identity_employee_activations_active_token_hash",
            schema: "internal",
            table: "identity_employee_activations",
            column: "token_hash",
            unique: true,
            filter: "consumed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_identity_employee_activations_employee_id",
            schema: "internal",
            table: "identity_employee_activations",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_identity_password_reset_tokens_active_token_hash",
            schema: "internal",
            table: "identity_password_reset_tokens",
            column: "token_hash",
            unique: true,
            filter: "consumed_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_identity_password_reset_tokens_employee_id",
            schema: "internal",
            table: "identity_password_reset_tokens",
            column: "employee_id");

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
            name: "ux_identity_recovery_codes_employee_code_hash",
            schema: "internal",
            table: "identity_recovery_codes",
            columns: new[] { "employee_id", "code_hash" },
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
            name: "ux_identity_employee_roles_active_employee_role",
            schema: "internal",
            table: "identity_employee_roles",
            columns: new[] { "employee_id", "role_id" },
            unique: true,
            filter: "revoked_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_identity_employee_roles_role_id",
            schema: "internal",
            table: "identity_employee_roles",
            column: "role_id");

        migrationBuilder.CreateIndex(
            name: "ix_identity_employee_roles_assigned_by_employee_id",
            schema: "internal",
            table: "identity_employee_roles",
            column: "assigned_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_identity_role_permissions_role_permission",
            schema: "internal",
            table: "identity_role_permissions",
            columns: new[] { "role_id", "permission_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_identity_role_permissions_permission_id",
            schema: "internal",
            table: "identity_role_permissions",
            column: "permission_id");

        migrationBuilder.CreateIndex(
            name: "ix_identity_machine_client_credentials_machine_client_id",
            schema: "internal",
            table: "identity_machine_client_credentials",
            column: "machine_client_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "identity_machine_client_credentials", schema: "internal");
        migrationBuilder.DropTable(name: "identity_role_permissions", schema: "internal");
        migrationBuilder.DropTable(name: "identity_employee_roles", schema: "internal");
        migrationBuilder.DropTable(name: "identity_mfa_challenges", schema: "internal");
        migrationBuilder.DropTable(name: "identity_recovery_codes", schema: "internal");
        migrationBuilder.DropTable(name: "identity_mfa_methods", schema: "internal");
        migrationBuilder.DropTable(name: "identity_mfa_enrollments", schema: "internal");
        migrationBuilder.DropTable(name: "identity_password_reset_tokens", schema: "internal");
        migrationBuilder.DropTable(name: "identity_employee_activations", schema: "internal");
        migrationBuilder.DropTable(name: "identity_employee_sessions", schema: "internal");
        migrationBuilder.DropTable(name: "identity_employee_credentials", schema: "internal");
        migrationBuilder.DropTable(name: "identity_machine_clients", schema: "internal");
        migrationBuilder.DropTable(name: "identity_permissions", schema: "internal");
        migrationBuilder.DropTable(name: "identity_roles", schema: "internal");
        migrationBuilder.DropTable(name: "identity_employees", schema: "internal");
    }
}
