# Foundation Database Constraints and Indexes

All 74 constraint and index names below belong to the 11 business tables in schema `internal` and are created by `InitialInternalFoundation`. This inventory excludes infrastructure metadata on `internal.__ef_migrations_history`, whose single migration row and primary key are verified separately. Foreign keys use `RESTRICT`/`NO ACTION`; the context also rejects tracked hard deletes. All timestamps map to PostgreSQL `timestamptz`, UUIDs to `uuid`, and employment snapshots to `jsonb`. PostgreSQL stores `timestamptz` values at microsecond precision, so boundary tests use a representable one-millisecond difference. The approved `ended_at >= started_at` rule permits equality and rejects any representable earlier end time.

## Primary keys

`pk_departments`, `pk_employees`, `pk_employee_identity_links`, `pk_employee_job_assignments`, `pk_employee_department_memberships`, `pk_roles`, `pk_employee_role_assignments`, `pk_organizational_groups`, `pk_organizational_group_memberships`, `pk_employee_status_history`, and `pk_employment_change_sets` enforce the UUID primary key of each foundation table.

## Foreign keys

| Physical name | Reference |
|---|---|
| `fk_employees_created_by_employee` | `employees.created_by_employee_id` to `employees.id` |
| `fk_employee_identity_links_employee` | identity link to employee |
| `fk_employee_identity_links_linked_by_employee` | identity-link actor to employee |
| `fk_employee_job_assignments_employee` | job history to employee |
| `fk_employee_job_assignments_assigned_by_employee` | job actor to employee |
| `fk_employee_department_memberships_employee` | department history to employee |
| `fk_employee_department_memberships_department` | department history to department |
| `fk_employee_department_memberships_assigned_by_employee` | department actor to employee |
| `fk_employee_role_assignments_employee` | role history to employee |
| `fk_employee_role_assignments_role` | role history to role |
| `fk_employee_role_assignments_scope_department` | Head scope to department |
| `fk_employee_role_assignments_assigned_by_employee` | role actor to employee |
| `fk_organizational_group_memberships_group` | group history to group |
| `fk_organizational_group_memberships_employee` | group history to employee |
| `fk_organizational_group_memberships_assigned_by_employee` | group actor to employee |
| `fk_employee_status_history_employee` | status history to employee |
| `fk_employee_status_history_changed_by_employee` | status actor to employee |
| `fk_employment_change_sets_target_employee` | audit envelope to target employee |
| `fk_employment_change_sets_performed_by_employee` | audit actor to employee |

## Check constraints

| Physical name | Rule |
|---|---|
| `ck_departments_code_normalized` | Department code is nonblank and `normalized_code = upper(btrim(code))`. |
| `ck_employees_employment_status` | Status is `PendingOnboarding`, `Active`, or `Deactivated`. |
| `ck_employees_work_email_normalized` | Work email is nonblank and `normalized_work_email = upper(btrim(work_email))`. |
| `ck_employee_identity_links_effective_period` | Unlink time is null or not earlier than link time. |
| `ck_employee_job_assignments_effective_period` | End time is null or not earlier than start time. |
| `ck_employee_department_memberships_effective_period` | End time is null or not earlier than start time. |
| `ck_employee_role_assignments_effective_period` | End time is null or not earlier than start time. |
| `ck_employee_role_assignments_role_scope` | `HeadOfDepartment` requires one department scope; Employee, Administration, and CEO forbid scope. |
| `ck_roles_code_normalized` | Role code is nonblank and its normalized value cannot drift. |
| `ck_organizational_groups_code_normalized` | Organizational-group code is nonblank and its normalized value cannot drift. |
| `ck_organizational_group_memberships_effective_period` | End time is null or not earlier than start time. |
| `ck_employee_status_history_statuses` | Previous/new status use the approved lifecycle values. |
| `ck_employee_status_history_deactivation_reason` | A transition to `Deactivated` requires a nonblank reason. |
| `ck_employment_change_sets_operation_type` | Operation type is one of the locked Employment actions. |
| `ck_employment_change_sets_no_authentication_secrets` | Before/after JSON must conform to the versioned, typed employment snapshot schema enforced by `internal.is_valid_employment_snapshot(jsonb)`. Schema version `1` is required; unknown properties, incorrect casing, unexpected nested structures, invalid scalar/UUID types, and object-shaped role assignments are rejected. Allowlisted nullable fields may be JSON null. |

The cross-table Head membership rule is database-enforced by function `internal.enforce_head_department_membership()`. Statement-level triggers `trg_employee_role_assignments_serialize_head_membership` and `trg_employee_department_memberships_serialize_active_head` acquire the same transaction-scoped advisory lock before either mutation path locks affected rows. Row-level triggers `trg_employee_role_assignments_head_membership` and `trg_employee_department_memberships_protect_active_head` then require every active Head scope to match the employee's active department and prevent that supporting membership from ending, moving or being deleted until the Head assignment ends or moves. This consistent pre-row serialization prevents cross-table row-lock inversion. The function has a fixed `pg_catalog` search path and uses schema-qualified table references. The Employment application contract must still order related writes atomically.

The migration contains three custom PostgreSQL functions and six custom triggers: the four Head/department serialization and validation triggers above plus the two append-only audit triggers.

Function `internal.is_valid_employment_snapshot(jsonb)` implements the exact version-1 allowlist and value-type checks used by the employment change-set constraint. Application snapshots remain strongly typed and server generated. The function is immutable, has a fixed `pg_catalog` search path, and treats malformed UUID strings as invalid rather than allowing a write.

Function `internal.prevent_foundation_audit_mutation()` and triggers `trg_employee_status_history_append_only` and `trg_employment_change_sets_append_only` reject ordinary direct SQL `UPDATE` or `DELETE` of those audit tables with stable SQLSTATE `55000` while the triggers remain enabled. A table owner or superuser can alter or disable trigger enforcement, so shared-environment deployment must separate the migration-owner credential from a least-privilege runtime role and operationally audit privileged access. The exact shared-environment roles and grants remain a deployment decision to ratify; the application must never run with table-owner or superuser privileges. Migrations remain able to drop the triggers explicitly before dropping the tables.

## Unique and partial unique indexes

| Physical name | Rule |
|---|---|
| `ux_departments_code` | Canonically normalized department code is unique. |
| `ux_employees_employee_number` | Employee number is unique. |
| `ux_employees_normalized_work_email` | Normalized work email is unique. |
| `ux_employee_identity_links_active_provider_tenant_subject` | One active provider/tenant/subject link where tenant is present. |
| `ux_employee_identity_links_active_provider_subject_no_tenant` | One active provider/subject link where tenant is absent. |
| `ux_employee_job_assignments_active_employee` | At most one active title per employee. |
| `ux_employee_department_memberships_active_employee` | At most one active department per employee. |
| `ux_roles_code` | Canonically normalized role code is unique. |
| `ux_employee_role_assignments_active_scoped` | No duplicate active scoped role grant. |
| `ux_employee_role_assignments_active_unscoped` | No duplicate active unscoped role grant. |
| `ux_employee_role_assignments_single_active_ceo` | At most one active CEO. |
| `ux_employee_role_assignments_active_head_department` | At most one active Head per department. |
| `ux_organizational_groups_code` | Canonically normalized organizational-group code is unique. |
| `ux_organizational_group_memberships_active_group_employee` | One active employee/group membership. |
| `ux_employee_status_history_operation_id` | Status operation ID is unique for idempotency. |
| `ux_employment_change_sets_correlation_id` | Change-set correlation ID is unique for idempotency. |

## Supporting indexes

The remaining non-unique indexes support restrictive foreign-key lookups:

- `ix_employees_created_by_employee_id`
- `ix_employee_identity_links_employee_id`
- `ix_employee_identity_links_linked_by_employee_id`
- `ix_employee_job_assignments_assigned_by_employee_id`
- `ix_employee_department_memberships_department_id`
- `ix_employee_department_memberships_assigned_by_employee_id`
- `ix_employee_role_assignments_assigned_by_employee_id`
- `ix_organizational_group_memberships_employee_id`
- `ix_organizational_group_memberships_assigned_by_employee_id`
- `ix_employee_status_history_employee_id`
- `ix_employee_status_history_changed_by_employee_id`
- `ix_employment_change_sets_target_employee_id`
- `ix_employment_change_sets_performed_by_employee_id`

## Optimistic concurrency and deletion

`departments.row_version`, `employees.row_version`, and `organizational_groups.row_version` are UUID concurrency tokens renewed on each tracked insert/update. All 11 entities reject tracked hard deletion. Direct SQL deletion is not generally prohibited for every table; historical references are protected by the named restrictive foreign keys, while the two audit tables additionally have append-only database triggers.
