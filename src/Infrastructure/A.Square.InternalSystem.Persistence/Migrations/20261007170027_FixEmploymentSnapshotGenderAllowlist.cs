using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace A.Square.InternalSystem.Persistence.Migrations;

/// <inheritdoc />
public partial class FixEmploymentSnapshotGenderAllowlist : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
                CREATE OR REPLACE FUNCTION internal.is_valid_employment_snapshot(snapshot jsonb)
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
                        'gender',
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

                    IF snapshot ? 'gender' AND
                       (jsonb_typeof(snapshot -> 'gender') NOT IN ('string', 'null') OR
                        (jsonb_typeof(snapshot -> 'gender') = 'string' AND
                         snapshot ->> 'gender' NOT IN ('Female', 'Male'))) THEN
                        RETURN false;
                    END IF;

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
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
                CREATE OR REPLACE FUNCTION internal.is_valid_employment_snapshot(snapshot jsonb)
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
    }
}
