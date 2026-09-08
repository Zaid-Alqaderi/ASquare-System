using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class InitialInternalFoundation : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "internal");

        migrationBuilder.CreateTable(
            name: "departments",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                normalized_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_departments", x => x.id);
                table.CheckConstraint("ck_departments_code_normalized", "btrim(code) <> '' AND normalized_code = upper(btrim(code))");
            });

        migrationBuilder.CreateTable(
            name: "employees",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                work_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                normalized_work_email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: false),
                employment_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                hired_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                activated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                deactivated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employees", x => x.id);
                table.CheckConstraint("ck_employees_employment_status", "employment_status IN ('PendingOnboarding', 'Active', 'Deactivated')");
                table.CheckConstraint("ck_employees_work_email_normalized", "btrim(work_email) <> '' AND normalized_work_email = upper(btrim(work_email))");
                table.ForeignKey(
                    name: "fk_employees_created_by_employee",
                    column: x => x.created_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "organizational_groups",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                normalized_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                is_active = table.Column<bool>(type: "boolean", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                row_version = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_organizational_groups", x => x.id);
                table.CheckConstraint("ck_organizational_groups_code_normalized", "btrim(code) <> '' AND normalized_code = upper(btrim(code))");
            });

        migrationBuilder.CreateTable(
            name: "roles",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                normalized_code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_roles", x => x.id);
                table.CheckConstraint("ck_roles_code_normalized", "btrim(code) <> '' AND normalized_code = upper(btrim(code))");
            });

        migrationBuilder.CreateTable(
            name: "employee_department_memberships",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                department_id = table.Column<Guid>(type: "uuid", nullable: false),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                assigned_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                change_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_department_memberships", x => x.id);
                table.CheckConstraint("ck_employee_department_memberships_effective_period", "ended_at IS NULL OR ended_at >= started_at");
                table.ForeignKey(
                    name: "fk_employee_department_memberships_assigned_by_employee",
                    column: x => x.assigned_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_department_memberships_department",
                    column: x => x.department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_department_memberships_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "employee_identity_links",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                identity_provider = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                tenant_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                subject_id = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                linked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                unlinked_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                linked_by_employee_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_identity_links", x => x.id);
                table.CheckConstraint("ck_employee_identity_links_effective_period", "unlinked_at IS NULL OR unlinked_at >= linked_at");
                table.ForeignKey(
                    name: "fk_employee_identity_links_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_identity_links_linked_by_employee",
                    column: x => x.linked_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "employee_job_assignments",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                job_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                change_reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                assigned_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_job_assignments", x => x.id);
                table.CheckConstraint("ck_employee_job_assignments_effective_period", "ended_at IS NULL OR ended_at >= started_at");
                table.ForeignKey(
                    name: "fk_employee_job_assignments_assigned_by_employee",
                    column: x => x.assigned_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_job_assignments_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "employee_status_history",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                previous_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                new_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                changed_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                operation_id = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_status_history", x => x.id);
                table.CheckConstraint("ck_employee_status_history_deactivation_reason", "new_status <> 'Deactivated' OR (reason IS NOT NULL AND btrim(reason) <> '')");
                table.CheckConstraint("ck_employee_status_history_statuses", "previous_status IN ('PendingOnboarding', 'Active', 'Deactivated') AND new_status IN ('PendingOnboarding', 'Active', 'Deactivated')");
                table.ForeignKey(
                    name: "fk_employee_status_history_changed_by_employee",
                    column: x => x.changed_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_status_history_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.Sql(
            """
                CREATE FUNCTION internal.is_valid_employment_snapshot(snapshot jsonb)
                RETURNS boolean
                LANGUAGE plpgsql
                IMMUTABLE
                STRICT
                SET search_path = pg_catalog
                AS $function$
                DECLARE
                    field_name text;
                    element jsonb;
                BEGIN
                    IF jsonb_typeof(snapshot) <> 'object' THEN
                        RETURN false;
                    END IF;

                    IF NOT (snapshot ? 'schema_version') OR snapshot -> 'schema_version' <> '1'::jsonb THEN
                        RETURN false;
                    END IF;

                    IF snapshot - ARRAY[
                        'schema_version',
                        'employee_number',
                        'display_name',
                        'work_email',
                        'employment_status',
                        'hired_at',
                        'activated_at',
                        'deactivated_at',
                        'job_title',
                        'department_id',
                        'role_codes',
                        'organizational_group_ids'
                    ]::text[] <> '{}'::jsonb THEN
                        RETURN false;
                    END IF;

                    FOREACH field_name IN ARRAY ARRAY[
                        'employee_number',
                        'display_name',
                        'work_email',
                        'job_title'
                    ]::text[] LOOP
                        IF snapshot ? field_name AND jsonb_typeof(snapshot -> field_name) NOT IN ('string', 'null') THEN
                            RETURN false;
                        END IF;
                    END LOOP;

                    IF snapshot ? 'employment_status' AND
                       (jsonb_typeof(snapshot -> 'employment_status') NOT IN ('string', 'null') OR
                        (jsonb_typeof(snapshot -> 'employment_status') = 'string' AND
                         snapshot ->> 'employment_status' NOT IN ('PendingOnboarding', 'Active', 'Deactivated'))) THEN
                        RETURN false;
                    END IF;

                    FOREACH field_name IN ARRAY ARRAY[
                        'hired_at',
                        'activated_at',
                        'deactivated_at'
                    ]::text[] LOOP
                        IF snapshot ? field_name THEN
                            IF jsonb_typeof(snapshot -> field_name) = 'string' THEN
                                PERFORM (snapshot ->> field_name)::timestamptz;
                            ELSIF jsonb_typeof(snapshot -> field_name) <> 'null' THEN
                                RETURN false;
                            END IF;
                        END IF;
                    END LOOP;

                    IF snapshot ? 'department_id' THEN
                        IF jsonb_typeof(snapshot -> 'department_id') = 'string' THEN
                            PERFORM (snapshot ->> 'department_id')::uuid;
                        ELSIF jsonb_typeof(snapshot -> 'department_id') <> 'null' THEN
                            RETURN false;
                        END IF;
                    END IF;

                    IF snapshot ? 'role_codes' THEN
                        IF jsonb_typeof(snapshot -> 'role_codes') = 'array' THEN
                            FOR element IN SELECT value FROM jsonb_array_elements(snapshot -> 'role_codes') LOOP
                                IF jsonb_typeof(element) <> 'string' OR btrim(element #>> '{}') = '' THEN
                                    RETURN false;
                                END IF;
                            END LOOP;
                        ELSIF jsonb_typeof(snapshot -> 'role_codes') <> 'null' THEN
                            RETURN false;
                        END IF;
                    END IF;

                    IF snapshot ? 'organizational_group_ids' THEN
                        IF jsonb_typeof(snapshot -> 'organizational_group_ids') = 'array' THEN
                            FOR element IN SELECT value FROM jsonb_array_elements(snapshot -> 'organizational_group_ids') LOOP
                                IF jsonb_typeof(element) <> 'string' THEN
                                    RETURN false;
                                END IF;

                                PERFORM (element #>> '{}')::uuid;
                            END LOOP;
                        ELSIF jsonb_typeof(snapshot -> 'organizational_group_ids') <> 'null' THEN
                            RETURN false;
                        END IF;
                    END IF;

                    RETURN true;
                EXCEPTION
                    WHEN invalid_text_representation OR invalid_datetime_format OR datetime_field_overflow THEN
                        RETURN false;
                END;
                $function$;
                """);

        migrationBuilder.CreateTable(
            name: "employment_change_sets",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                target_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                operation_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                performed_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                before_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                after_snapshot = table.Column<string>(type: "jsonb", nullable: false),
                correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                performed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employment_change_sets", x => x.id);
                table.CheckConstraint("ck_employment_change_sets_no_authentication_secrets", "internal.is_valid_employment_snapshot(before_snapshot) AND internal.is_valid_employment_snapshot(after_snapshot)");
                table.CheckConstraint("ck_employment_change_sets_operation_type", "operation_type IN ('Hire', 'Activate', 'Deactivate', 'Promote', 'Transfer', 'AssignRole', 'RevokeRole', 'CommitteeChange')");
                table.ForeignKey(
                    name: "fk_employment_change_sets_performed_by_employee",
                    column: x => x.performed_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employment_change_sets_target_employee",
                    column: x => x.target_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "organizational_group_memberships",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                organizational_group_id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                assigned_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_organizational_group_memberships", x => x.id);
                table.CheckConstraint("ck_organizational_group_memberships_effective_period", "ended_at IS NULL OR ended_at >= started_at");
                table.ForeignKey(
                    name: "fk_organizational_group_memberships_assigned_by_employee",
                    column: x => x.assigned_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organizational_group_memberships_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_organizational_group_memberships_group",
                    column: x => x.organizational_group_id,
                    principalSchema: "internal",
                    principalTable: "organizational_groups",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "employee_role_assignments",
            schema: "internal",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                role_id = table.Column<Guid>(type: "uuid", nullable: false),
                scope_department_id = table.Column<Guid>(type: "uuid", nullable: true),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                assigned_by_employee_id = table.Column<Guid>(type: "uuid", nullable: false),
                reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_employee_role_assignments", x => x.id);
                table.CheckConstraint("ck_employee_role_assignments_effective_period", "ended_at IS NULL OR ended_at >= started_at");
                table.CheckConstraint("ck_employee_role_assignments_role_scope", "(role_id = '20000000-0000-0000-0000-000000000002'::uuid AND scope_department_id IS NOT NULL) OR (role_id <> '20000000-0000-0000-0000-000000000002'::uuid AND scope_department_id IS NULL)");
                table.ForeignKey(
                    name: "fk_employee_role_assignments_assigned_by_employee",
                    column: x => x.assigned_by_employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_role_assignments_employee",
                    column: x => x.employee_id,
                    principalSchema: "internal",
                    principalTable: "employees",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_role_assignments_role",
                    column: x => x.role_id,
                    principalSchema: "internal",
                    principalTable: "roles",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_employee_role_assignments_scope_department",
                    column: x => x.scope_department_id,
                    principalSchema: "internal",
                    principalTable: "departments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.InsertData(
            schema: "internal",
            table: "departments",
            columns: new[] { "id", "code", "created_at", "display_name", "is_active", "normalized_code", "row_version", "updated_at" },
            values: new object[,]
            {
                    { new Guid("10000000-0000-0000-0000-000000000001"), "IT_SOLUTIONS", new DateTimeOffset(new DateTime(2026, 9, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "IT Solutions", true, "IT_SOLUTIONS", new Guid("10000000-0000-0000-0000-000000000001"), new DateTimeOffset(new DateTime(2026, 9, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("10000000-0000-0000-0000-000000000002"), "MARKETING", new DateTimeOffset(new DateTime(2026, 9, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Marketing", true, "MARKETING", new Guid("10000000-0000-0000-0000-000000000002"), new DateTimeOffset(new DateTime(2026, 9, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) },
                    { new Guid("10000000-0000-0000-0000-000000000003"), "EVENTS", new DateTimeOffset(new DateTime(2026, 9, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Events", true, "EVENTS", new Guid("10000000-0000-0000-0000-000000000003"), new DateTimeOffset(new DateTime(2026, 9, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) }
            });

        migrationBuilder.InsertData(
            schema: "internal",
            table: "organizational_groups",
            columns: new[] { "id", "code", "created_at", "display_name", "is_active", "normalized_code", "row_version", "updated_at" },
            values: new object[] { new Guid("30000000-0000-0000-0000-000000000001"), "ADMINISTRATION_COMMITTEE", new DateTimeOffset(new DateTime(2026, 9, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "Administration Committee", true, "ADMINISTRATION_COMMITTEE", new Guid("30000000-0000-0000-0000-000000000099"), new DateTimeOffset(new DateTime(2026, 9, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)) });

        migrationBuilder.InsertData(
            schema: "internal",
            table: "roles",
            columns: new[] { "id", "code", "display_name", "normalized_code" },
            values: new object[,]
            {
                    { new Guid("20000000-0000-0000-0000-000000000001"), "Employee", "Employee", "EMPLOYEE" },
                    { new Guid("20000000-0000-0000-0000-000000000002"), "HeadOfDepartment", "Head of Department", "HEADOFDEPARTMENT" },
                    { new Guid("20000000-0000-0000-0000-000000000003"), "Administration", "Administration", "ADMINISTRATION" },
                    { new Guid("20000000-0000-0000-0000-000000000004"), "CEO", "CEO", "CEO" }
            });

        migrationBuilder.CreateIndex(
            name: "ux_departments_code",
            schema: "internal",
            table: "departments",
            column: "normalized_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_employee_department_memberships_assigned_by_employee_id",
            schema: "internal",
            table: "employee_department_memberships",
            column: "assigned_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_employee_department_memberships_department_id",
            schema: "internal",
            table: "employee_department_memberships",
            column: "department_id");

        migrationBuilder.CreateIndex(
            name: "ux_employee_department_memberships_active_employee",
            schema: "internal",
            table: "employee_department_memberships",
            column: "employee_id",
            unique: true,
            filter: "ended_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_employee_identity_links_employee_id",
            schema: "internal",
            table: "employee_identity_links",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_employee_identity_links_linked_by_employee_id",
            schema: "internal",
            table: "employee_identity_links",
            column: "linked_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_employee_identity_links_active_provider_subject_no_tenant",
            schema: "internal",
            table: "employee_identity_links",
            columns: new[] { "identity_provider", "subject_id" },
            unique: true,
            filter: "unlinked_at IS NULL AND tenant_id IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_employee_identity_links_active_provider_tenant_subject",
            schema: "internal",
            table: "employee_identity_links",
            columns: new[] { "identity_provider", "tenant_id", "subject_id" },
            unique: true,
            filter: "unlinked_at IS NULL AND tenant_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_employee_job_assignments_assigned_by_employee_id",
            schema: "internal",
            table: "employee_job_assignments",
            column: "assigned_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_employee_job_assignments_active_employee",
            schema: "internal",
            table: "employee_job_assignments",
            column: "employee_id",
            unique: true,
            filter: "ended_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_employee_role_assignments_assigned_by_employee_id",
            schema: "internal",
            table: "employee_role_assignments",
            column: "assigned_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_employee_role_assignments_active_head_department",
            schema: "internal",
            table: "employee_role_assignments",
            column: "scope_department_id",
            unique: true,
            filter: "ended_at IS NULL AND role_id = '20000000-0000-0000-0000-000000000002'::uuid");

        migrationBuilder.CreateIndex(
            name: "ux_employee_role_assignments_active_scoped",
            schema: "internal",
            table: "employee_role_assignments",
            columns: new[] { "employee_id", "role_id", "scope_department_id" },
            unique: true,
            filter: "ended_at IS NULL AND scope_department_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ux_employee_role_assignments_active_unscoped",
            schema: "internal",
            table: "employee_role_assignments",
            columns: new[] { "employee_id", "role_id" },
            unique: true,
            filter: "ended_at IS NULL AND scope_department_id IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_employee_role_assignments_single_active_ceo",
            schema: "internal",
            table: "employee_role_assignments",
            column: "role_id",
            unique: true,
            filter: "ended_at IS NULL AND role_id = '20000000-0000-0000-0000-000000000004'::uuid");

        migrationBuilder.CreateIndex(
            name: "ix_employee_status_history_changed_by_employee_id",
            schema: "internal",
            table: "employee_status_history",
            column: "changed_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_employee_status_history_employee_id",
            schema: "internal",
            table: "employee_status_history",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_employee_status_history_operation_id",
            schema: "internal",
            table: "employee_status_history",
            column: "operation_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_employees_created_by_employee_id",
            schema: "internal",
            table: "employees",
            column: "created_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_employees_employee_number",
            schema: "internal",
            table: "employees",
            column: "employee_number",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_employees_normalized_work_email",
            schema: "internal",
            table: "employees",
            column: "normalized_work_email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_employment_change_sets_performed_by_employee_id",
            schema: "internal",
            table: "employment_change_sets",
            column: "performed_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_employment_change_sets_target_employee_id",
            schema: "internal",
            table: "employment_change_sets",
            column: "target_employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_employment_change_sets_correlation_id",
            schema: "internal",
            table: "employment_change_sets",
            column: "correlation_id",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ix_organizational_group_memberships_assigned_by_employee_id",
            schema: "internal",
            table: "organizational_group_memberships",
            column: "assigned_by_employee_id");

        migrationBuilder.CreateIndex(
            name: "ix_organizational_group_memberships_employee_id",
            schema: "internal",
            table: "organizational_group_memberships",
            column: "employee_id");

        migrationBuilder.CreateIndex(
            name: "ux_organizational_group_memberships_active_group_employee",
            schema: "internal",
            table: "organizational_group_memberships",
            columns: new[] { "organizational_group_id", "employee_id" },
            unique: true,
            filter: "ended_at IS NULL");

        migrationBuilder.CreateIndex(
            name: "ux_organizational_groups_code",
            schema: "internal",
            table: "organizational_groups",
            column: "normalized_code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "ux_roles_code",
            schema: "internal",
            table: "roles",
            column: "normalized_code",
            unique: true);

        migrationBuilder.Sql(
            """
                CREATE FUNCTION internal.enforce_head_department_membership()
                RETURNS trigger
                LANGUAGE plpgsql
                SET search_path = pg_catalog
                AS $function$
                DECLARE
                    head_role_id constant uuid := '20000000-0000-0000-0000-000000000002';
                BEGIN
                    IF TG_LEVEL = 'STATEMENT' THEN
                        -- Both mutation paths acquire this transaction-scoped lock before PostgreSQL
                        -- locks any affected row, preventing cross-table row-lock inversion.
                        PERFORM pg_advisory_xact_lock(1095978322, 1212498244);
                        RETURN NULL;
                    END IF;

                    IF TG_TABLE_NAME = 'employee_role_assignments' THEN
                        IF NEW.role_id = head_role_id AND NEW.ended_at IS NULL THEN
                            PERFORM 1
                            FROM internal.employee_department_memberships AS membership
                            WHERE membership.employee_id = NEW.employee_id
                              AND membership.department_id = NEW.scope_department_id
                              AND membership.ended_at IS NULL
                            FOR UPDATE;

                            IF NOT FOUND THEN
                                RAISE EXCEPTION USING
                                    ERRCODE = '23514',
                                    CONSTRAINT = 'ck_employee_role_assignments_head_membership',
                                    MESSAGE = 'An active HeadOfDepartment scope must match the employee active department membership.';
                            END IF;
                        END IF;

                        RETURN NEW;
                    END IF;

                    IF TG_OP = 'DELETE' THEN
                        PERFORM 1
                        FROM internal.employee_role_assignments AS assignment
                        WHERE assignment.employee_id = OLD.employee_id
                          AND assignment.role_id = head_role_id
                          AND assignment.scope_department_id = OLD.department_id
                          AND assignment.ended_at IS NULL
                        FOR UPDATE;

                        IF FOUND THEN
                            RAISE EXCEPTION USING
                                ERRCODE = '23514',
                                CONSTRAINT = 'ck_employee_department_memberships_active_head',
                                MESSAGE = 'An active department membership cannot be deleted while it supports an active HeadOfDepartment assignment.';
                        END IF;

                        RETURN OLD;
                    END IF;

                    IF OLD.ended_at IS NULL AND
                       (NEW.ended_at IS NOT NULL OR
                        NEW.employee_id IS DISTINCT FROM OLD.employee_id OR
                        NEW.department_id IS DISTINCT FROM OLD.department_id) THEN
                        PERFORM 1
                        FROM internal.employee_role_assignments AS assignment
                        WHERE assignment.employee_id = OLD.employee_id
                          AND assignment.role_id = head_role_id
                          AND assignment.scope_department_id = OLD.department_id
                          AND assignment.ended_at IS NULL
                        FOR UPDATE;

                        IF FOUND THEN
                            RAISE EXCEPTION USING
                                ERRCODE = '23514',
                                CONSTRAINT = 'ck_employee_department_memberships_active_head',
                                MESSAGE = 'End or move the active HeadOfDepartment assignment before ending or moving its department membership.';
                        END IF;
                    END IF;

                    RETURN NEW;
                END;
                $function$;

                CREATE TRIGGER trg_employee_role_assignments_serialize_head_membership
                BEFORE INSERT OR UPDATE OR DELETE ON internal.employee_role_assignments
                FOR EACH STATEMENT EXECUTE FUNCTION internal.enforce_head_department_membership();

                CREATE TRIGGER trg_employee_department_memberships_serialize_active_head
                BEFORE INSERT OR UPDATE OR DELETE ON internal.employee_department_memberships
                FOR EACH STATEMENT EXECUTE FUNCTION internal.enforce_head_department_membership();

                CREATE TRIGGER trg_employee_role_assignments_head_membership
                BEFORE INSERT OR UPDATE ON internal.employee_role_assignments
                FOR EACH ROW EXECUTE FUNCTION internal.enforce_head_department_membership();

                CREATE TRIGGER trg_employee_department_memberships_protect_active_head
                BEFORE UPDATE OR DELETE ON internal.employee_department_memberships
                FOR EACH ROW EXECUTE FUNCTION internal.enforce_head_department_membership();

                CREATE FUNCTION internal.prevent_foundation_audit_mutation()
                RETURNS trigger
                LANGUAGE plpgsql
                SET search_path = pg_catalog
                AS $function$
                BEGIN
                    RAISE EXCEPTION USING
                        ERRCODE = '55000',
                        MESSAGE = 'Foundation audit records are append-only.';
                END;
                $function$;

                CREATE TRIGGER trg_employee_status_history_append_only
                BEFORE UPDATE OR DELETE ON internal.employee_status_history
                FOR EACH ROW EXECUTE FUNCTION internal.prevent_foundation_audit_mutation();

                CREATE TRIGGER trg_employment_change_sets_append_only
                BEFORE UPDATE OR DELETE ON internal.employment_change_sets
                FOR EACH ROW EXECUTE FUNCTION internal.prevent_foundation_audit_mutation();
                """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
                DROP TRIGGER IF EXISTS trg_employee_status_history_append_only ON internal.employee_status_history;
                DROP TRIGGER IF EXISTS trg_employment_change_sets_append_only ON internal.employment_change_sets;
                DROP FUNCTION IF EXISTS internal.prevent_foundation_audit_mutation();
                DROP TRIGGER IF EXISTS trg_employee_role_assignments_serialize_head_membership ON internal.employee_role_assignments;
                DROP TRIGGER IF EXISTS trg_employee_department_memberships_serialize_active_head ON internal.employee_department_memberships;
                DROP TRIGGER IF EXISTS trg_employee_role_assignments_head_membership ON internal.employee_role_assignments;
                DROP TRIGGER IF EXISTS trg_employee_department_memberships_protect_active_head ON internal.employee_department_memberships;
                DROP FUNCTION IF EXISTS internal.enforce_head_department_membership();
                """);

        migrationBuilder.DropTable(
            name: "employee_department_memberships",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "employee_identity_links",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "employee_job_assignments",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "employee_role_assignments",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "employee_status_history",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "employment_change_sets",
            schema: "internal");

        migrationBuilder.Sql("DROP FUNCTION IF EXISTS internal.is_valid_employment_snapshot(jsonb);");

        migrationBuilder.DropTable(
            name: "organizational_group_memberships",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "roles",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "departments",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "employees",
            schema: "internal");

        migrationBuilder.DropTable(
            name: "organizational_groups",
            schema: "internal");
    }
}
