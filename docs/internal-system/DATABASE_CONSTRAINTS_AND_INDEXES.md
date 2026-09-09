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

---

# Shared Audit constraints (owner-ratified (design); implemented)

Status: **owner-ratified (design)** with [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and **implemented**. Migration `20260908212048_AddSharedAuditFoundation` generated and applied in disposable PostgreSQL validation. Named objects below are the ratified and implemented inventory for `internal.shared_audit_events`.

## Primary key

| Physical name | Rule |
|---|---|
| `pk_shared_audit_events` | UUID primary key on `shared_audit_events.id` |

## Foreign keys

| Physical name | Reference |
|---|---|
| `fk_shared_audit_events_actor_employee` | `shared_audit_events.actor_employee_id` → `employees.id` **ON DELETE RESTRICT / NO ACTION** |

There is **no** foreign key on `resource_id` (opaque target UUID).

## Check constraints

| Physical name | Rule |
|---|---|
| `ck_shared_audit_events_outcome` | `outcome IN ('Succeeded', 'Denied')` for the currently ratified design version |
| `ck_shared_audit_events_module_code` | `btrim(module_code) <> ''` |
| `ck_shared_audit_events_action_code` | `btrim(action_code) <> ''` |
| `ck_shared_audit_events_resource_type` | `btrim(resource_type) <> ''` |
| `ck_shared_audit_events_snapshot_objects` | Exact expression below: each snapshot is SQL `NULL` or a JSON **object** |
| `ck_shared_audit_events_snapshot_schema_version` | Exact null-safe expression below: version is NULL iff both snapshots are NULL; otherwise version is NOT NULL and ≥ 1 |

Exact `ck_shared_audit_events_snapshot_objects` expression:

```sql
(before_snapshot IS NULL OR jsonb_typeof(before_snapshot) = 'object')
AND (after_snapshot IS NULL OR jsonb_typeof(after_snapshot) = 'object')
```

Exact `ck_shared_audit_events_snapshot_schema_version` expression (PostgreSQL CHECK-null-safe; requires an explicit `IS NOT NULL` so a present snapshot cannot pair with a null version):

```sql
(
    before_snapshot IS NULL
    AND after_snapshot IS NULL
    AND snapshot_schema_version IS NULL
)
OR
(
    (before_snapshot IS NOT NULL OR after_snapshot IS NOT NULL)
    AND snapshot_schema_version IS NOT NULL
    AND snapshot_schema_version >= 1
)
```

**Removed / not used:** there is **no** `ck_shared_audit_events_succeeded_snapshots` or `ck_shared_audit_events_denied_snapshots`. Snapshot presence is **not** tied to `outcome` at the table level. Future modules may emit Succeeded rows with one snapshot, both, or neither.

Profiles-specific rules (`ProfileSelfUpdated` / `ProfileCeoUpdated` require both Profiles-only snapshots; `ProfileUpdateDenied` requires both snapshots null) belong to the Shared Audit **application contract** and its tests, not generic PostgreSQL outcome CHECKs. Module-specific snapshot property allowlists (Profiles version `1`: only `professional_biography` and `work_phone`) are likewise application-enforced.

## Indexes

| Physical name | Rule |
|---|---|
| `ix_shared_audit_events_occurred_at` | `(occurred_at DESC)` |
| `ix_shared_audit_events_actor_occurred` | `(actor_employee_id, occurred_at DESC)` |
| `ix_shared_audit_events_resource` | `(resource_type, resource_id, occurred_at DESC)` where `resource_id IS NOT NULL` |
| `ix_shared_audit_events_correlation_id` | `(correlation_id)` non-unique |

## Append-only function and trigger

| Object | Rule |
|---|---|
| Function `internal.prevent_shared_audit_mutation()` | Rejects ordinary `UPDATE` and `DELETE` with stable SQLSTATE `55000` and an append-only message; created with a **fixed safe** `search_path` (for example `SET search_path = pg_catalog`); body uses schema-qualified catalog references only |
| Trigger `trg_shared_audit_events_append_only` | `BEFORE UPDATE OR DELETE ON internal.shared_audit_events FOR EACH ROW EXECUTE FUNCTION internal.prevent_shared_audit_mutation()` — **schema-qualified** function reference |

Hardening requirements (mandatory; not application-only):

- Reject **both** `UPDATE` and `DELETE`.
- Actor FK `fk_shared_audit_events_actor_employee` remains **RESTRICT / NO ACTION**; design must provide **no cascade path** that can delete audit history.
- PostgreSQL integration tests must prove direct `UPDATE` and `DELETE` fail while the trigger is enabled.
- Dropping or disabling the function/trigger is permitted **only** through an explicitly reviewed future migration, never by runtime code.
- Application `InternalSystemDbContext` must also reject tracked modification/deletion of shared audit entities. Runtime must not use table-owner/superuser credentials (same deployment rule as foundation audit triggers).

## Hard-delete policy

Tracked hard deletes of `shared_audit_events` are prohibited. No Profiles V1 audit-read or audit-delete endpoint.

---

# Profiles V1 constraints (owner-ratified (design); implemented)

Status: **owner-ratified (design)** with [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) (**Accepted / owner-ratified**) and **implemented**. Migration `20260908212823_AddEmployeeProfiles` generated and applied in disposable PostgreSQL validation. Named objects below are the ratified and implemented inventory for `internal.employee_profiles`.

## Primary key

| Physical name | Rule |
|---|---|
| `pk_employee_profiles` | UUID primary key on `employee_profiles.employee_id` (also the sole profile identity; one row per employee) |

## Foreign keys

| Physical name | Reference |
|---|---|
| `fk_employee_profiles_employee` | `employee_profiles.employee_id` → `employees.id` **ON DELETE RESTRICT / NO ACTION** |

Configured from the **central Persistence** integration boundary after contributors register entities. No `Profiles.Persistence` → `Organization.Domain` dependency.

## Check constraints

| Physical name | Rule |
|---|---|
| `ck_employee_profiles_biography_canonical` | `professional_biography IS NULL OR (professional_biography = btrim(professional_biography, E' \t\n\r') AND char_length(professional_biography) BETWEEN 1 AND 2000)` — stored form is post-canonical-trim; `char_length` equals Unicode scalar count (mirrors application `EnumerateRunes()` after the shared edge-trim) |
| `ck_employee_profiles_work_phone` | Exact expression below |

Exact ratified phone CHECK expression for migration SQL:

```sql
work_phone IS NULL
OR (
  work_phone = btrim(work_phone, E' \t\n\r')
  AND char_length(work_phone) BETWEEN 1 AND 32
  AND work_phone ~ '^\+?[0-9 ()-]+$'
  AND (position('+' in work_phone) = 0 OR position('+' in work_phone) = 1)
  AND position('+' in substr(work_phone, 2)) = 0
  AND char_length(regexp_replace(work_phone, '[^0-9]', '', 'g')) BETWEEN 7 AND 15
)
```

**Canonical edge-trim (Profiles biography and phone):** Parameterless .NET `Trim()` and PostgreSQL `btrim(value)` are **not** equivalent and must **not** be used as a cross-layer pair. Both layers remove only this identical edge set:

- U+0020 SPACE
- U+0009 CHARACTER TABULATION
- U+000A LINE FEED
- U+000D CARRIAGE RETURN

Application normalization:

```csharp
value.Trim(' ', '\t', '\n', '\r')
```

PostgreSQL canonical form / CHECK comparison:

```sql
btrim(value, E' \t\n\r')
```

After that trim, an empty result becomes SQL `NULL`. Stored non-null values must equal the canonical-trimmed form. Other Unicode whitespace (including U+00A0 NO-BREAK SPACE) is **not** edge-trimmed: in biography it is preserved and counted as content; in work phone it is rejected by the phone character-set CHECK.

**ASCII digit-class parity:** Count and match **ASCII digits `0-9` only**. Authorize only `Char.IsAsciiDigit` / `char.IsAsciiDigit` or direct comparison from `'0'` through `'9'`. **Prohibit** Regex `\d` and `Char.IsDigit` / `char.IsDigit` (and any other Unicode digit class). PostgreSQL uses `[0-9]` / `[^0-9]` in the same sense.

Empty strings are rejected by the length/`BETWEEN 1 AND …` limbs after application normalization to null. Application validators must mirror this charset, single-leading-plus, ASCII digit-count, and canonical edge-trim rules.

## Indexes

Primary key lookup covers `employee_id`. No additional unique indexes are required for V1. Supporting non-unique indexes are not required beyond the PK for the ratified directory join shape.

## Optimistic concurrency and deletion

`employee_profiles.row_version` is a UUID concurrency token renewed on each tracked insert/update. Tracked hard deletion of profile rows is prohibited. Deactivation retains the row; directory queries filter active employees only. No `updated_by_employee_id` column.

## Migration backfill note

`AddEmployeeProfiles` must insert one conforming row for every existing `employees` row before the migration completes.
