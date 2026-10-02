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
| `ck_employment_change_sets_operation_type` | Operation type is one of the locked Employment actions. Foundation (migrations 1–8) permits: Hire, Activate, Deactivate, Promote, Transfer, AssignRole, RevokeRole, CommitteeChange. [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) ratifies migration **9** `20260921153136_ExpandEmploymentPortalOperations` replacing this same named CHECK so it permits exactly twelve values: Hire, Activate, Deactivate, Reactivate, Promote, Transfer, RevokeDepartment, AssignRole, RevokeRole, CommitteeChange, UpdateEmployee, CeoHandover. |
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

---

# Calendar constraints (Accepted / owner-ratified; implemented)

Status: **Accepted / owner-ratified** with [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md). Calendar backend is **implemented** (migration `20260909194410_AddCalendarEntries`). Exact SQL is also in D-009 Appendix A; this inventory is the named constraint/index list for the implemented Calendar schema. Meeting Details backend is **implemented** (migration `20260910165614_AddMeetingDetails`); [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified**. Inventory: **5 / 5 / 1 / 1 / 1**. Recurrence remains deferred.

## Primary keys

| Physical name | Rule |
|---|---|
| `pk_calendar_entries` | UUID primary key on `calendar_entries.id` |
| `pk_calendar_entry_participants` | UUID primary key on `calendar_entry_participants.id` |
| `pk_calendar_external_participants` | UUID primary key on `calendar_external_participants.id` |

## Foreign keys

All Calendar foreign keys use **ON DELETE RESTRICT**.

| Physical name | Reference |
|---|---|
| `fk_calendar_entries_department` | `calendar_entries.department_id` → `departments.id` **ON DELETE RESTRICT** |
| `fk_calendar_entries_created_by` | `calendar_entries.created_by_employee_id` → `employees.id` **ON DELETE RESTRICT** |
| `fk_calendar_entries_cancelled_by` | `calendar_entries.cancelled_by_employee_id` → `employees.id` **ON DELETE RESTRICT** |
| `fk_calendar_entries_archived_by` | `calendar_entries.archived_by_employee_id` → `employees.id` **ON DELETE RESTRICT** |
| `fk_calendar_entry_participants_entry` | `calendar_entry_participants.calendar_entry_id` → `calendar_entries.id` **ON DELETE RESTRICT** |
| `fk_calendar_entry_participants_employee` | `calendar_entry_participants.employee_id` → `employees.id` **ON DELETE RESTRICT** |
| `fk_calendar_entry_participants_added_by` | `calendar_entry_participants.added_by_employee_id` → `employees.id` **ON DELETE RESTRICT** |
| `fk_calendar_external_participants_entry` | `calendar_external_participants.calendar_entry_id` → `calendar_entries.id` **ON DELETE RESTRICT** |

Configured from the **central Persistence** integration boundary after contributors register entities.

## Partial unique index

```sql
CREATE UNIQUE INDEX ux_calendar_entry_participants_active_pair
  ON internal.calendar_entry_participants (calendar_entry_id, employee_id)
  WHERE removed_at IS NULL;
```

This unique partial index is the sole active-pair index on `(calendar_entry_id, employee_id) WHERE removed_at IS NULL`. It enforces uniqueness and satisfies active-pair lookups; a separate non-unique `ix_calendar_entry_participants_active` on the same columns/filter is **not** created (PostgreSQL unique indexes serve ordinary lookups).

## Check constraints

| Physical name | Rule |
|---|---|
| `ck_calendar_entries_entry_type` | `entry_type` is one of the five locked Calendar types. |
| `ck_calendar_entries_status` | `status` is `Scheduled`, `Cancelled`, or `Archived`. |
| `ck_calendar_entries_location_type` | `location_type` is `Physical`, `Online`, `Hybrid`, or `Unspecified`. |
| `ck_calendar_entries_project_scope` | Project requires `Department` or `CompanyWide` scope; non-Project requires NULL scope. |
| `ck_calendar_entries_department_rules` | Type-specific `department_id` presence/absence, including Events UUID for EventDate. |
| `ck_calendar_entries_client_snapshot` | ClientMeeting requires canonical `client_name_snapshot`; other types forbid it. |
| `ck_calendar_entries_project_forced_shape` | Project forces all-day date range, Unspecified location, and null timed/location/client fields. |
| `ck_calendar_entries_all_day_xor_timed` | All-day uses dates and null timed fields; timed uses timestamps + TZ and null dates. |
| `ck_calendar_entries_date_order` | When both dates present, `end_date >= start_date`. |
| `ck_calendar_entries_time_order` | When both timestamps present, `ends_at > starts_at`. |
| `ck_calendar_entries_title_canonical` | Title is non-null, four-character edge-trimmed, length 1–200. |
| `ck_calendar_entries_description_canonical` | Description is null or four-character edge-trimmed length 1–4000. |
| `ck_calendar_entries_client_name_canonical` | Client snapshot is null or four-character edge-trimmed length 1–200. |
| `ck_calendar_entries_time_zone_canonical` | Time zone is null or four-character edge-trimmed length 1–64. |
| `ck_calendar_entries_location_text_canonical` | Location text is null or four-character edge-trimmed length 1–500. |
| `ck_calendar_entries_online_url_canonical` | Online URL is null or four-character edge-trimmed length 1–2000. |
| `ck_calendar_entries_location_fields` | Location type dictates required/forbidden `location_text` and `online_meeting_url`. |
| `ck_calendar_entries_cancel_pair` | Cancel actor and timestamp are both null or both non-null. |
| `ck_calendar_entries_archive_pair` | Archive actor and timestamp are both null or both non-null. |
| `ck_calendar_entries_status_attribution` | Status requires the matching cancel/archive attribution shape. |
| `ck_calendar_entries_timestamp_chronology` | `updated_at` / cancel / archive chronology relative to `created_at` and each other. |
| `ck_calendar_entry_participants_role` | Participant role is `Organizer` or `Attendee`. |
| `ck_calendar_entry_participants_removal_chronology` | When set, `removed_at >= added_at`. |
| `ck_calendar_external_participants_display_name_canonical` | Display name is non-null, four-character edge-trimmed, length 1–200. |
| `ck_calendar_external_participants_organization_canonical` | Organization is null or four-character edge-trimmed length 1–200. |
| `ck_calendar_external_participants_email_canonical` | Email is null or trim + length 1–320 + `email = lower(email)` only. |
| `ck_calendar_external_participants_removal_chronology` | When set, `removed_at >= created_at`. |

### Exact CHECK SQL (Accepted)

Exact SQL enumerated here and in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) Appendix A. Expressions are null-safe under PostgreSQL three-valued CHECK semantics.

#### `calendar_entries`

```sql
ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_entry_type
  CHECK (
    entry_type IS NOT NULL
    AND entry_type IN (
      'DepartmentMeeting',
      'EventDate',
      'Project',
      'ClientMeeting',
      'OnSiteMeeting'
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_status
  CHECK (
    status IS NOT NULL
    AND status IN ('Scheduled', 'Cancelled', 'Archived')
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_location_type
  CHECK (
    location_type IS NOT NULL
    AND location_type IN ('Physical', 'Online', 'Hybrid', 'Unspecified')
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_project_scope
  CHECK (
    (
      entry_type = 'Project'
      AND project_scope IS NOT NULL
      AND project_scope IN ('Department', 'CompanyWide')
    )
    OR
    (
      entry_type IS DISTINCT FROM 'Project'
      AND project_scope IS NULL
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_department_rules
  CHECK (
    (
      entry_type = 'DepartmentMeeting'
      AND department_id IS NOT NULL
    )
    OR
    (
      entry_type = 'EventDate'
      AND department_id IS NOT NULL
      AND department_id = '10000000-0000-0000-0000-000000000003'::uuid
    )
    OR
    (
      entry_type = 'Project'
      AND project_scope = 'Department'
      AND department_id IS NOT NULL
    )
    OR
    (
      entry_type = 'Project'
      AND project_scope = 'CompanyWide'
      AND department_id IS NULL
    )
    OR
    (
      entry_type = 'ClientMeeting'
      AND department_id IS NULL
    )
    OR
    (
      entry_type = 'OnSiteMeeting'
      AND department_id IS NULL
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_client_snapshot
  CHECK (
    (
      entry_type = 'ClientMeeting'
      AND client_name_snapshot IS NOT NULL
      AND client_name_snapshot = btrim(client_name_snapshot, E' \t\n\r')
      AND char_length(client_name_snapshot) BETWEEN 1 AND 200
    )
    OR
    (
      entry_type IS DISTINCT FROM 'ClientMeeting'
      AND client_name_snapshot IS NULL
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_project_forced_shape
  CHECK (
    entry_type IS DISTINCT FROM 'Project'
    OR
    (
      entry_type = 'Project'
      AND is_all_day IS NOT NULL
      AND is_all_day = true
      AND start_date IS NOT NULL
      AND end_date IS NOT NULL
      AND starts_at IS NULL
      AND ends_at IS NULL
      AND time_zone_id IS NULL
      AND location_type = 'Unspecified'
      AND location_text IS NULL
      AND online_meeting_url IS NULL
      AND client_name_snapshot IS NULL
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_all_day_xor_timed
  CHECK (
    (
      is_all_day IS NOT NULL
      AND is_all_day = true
      AND start_date IS NOT NULL
      AND end_date IS NOT NULL
      AND starts_at IS NULL
      AND ends_at IS NULL
      AND time_zone_id IS NULL
    )
    OR
    (
      is_all_day IS NOT NULL
      AND is_all_day = false
      AND entry_type IS DISTINCT FROM 'Project'
      AND start_date IS NULL
      AND end_date IS NULL
      AND starts_at IS NOT NULL
      AND ends_at IS NOT NULL
      AND time_zone_id IS NOT NULL
      AND time_zone_id = btrim(time_zone_id, E' \t\n\r')
      AND char_length(time_zone_id) BETWEEN 1 AND 64
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_date_order
  CHECK (
    start_date IS NULL
    OR end_date IS NULL
    OR end_date >= start_date
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_time_order
  CHECK (
    starts_at IS NULL
    OR ends_at IS NULL
    OR ends_at > starts_at
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_title_canonical
  CHECK (
    title IS NOT NULL
    AND title = btrim(title, E' \t\n\r')
    AND char_length(title) BETWEEN 1 AND 200
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_description_canonical
  CHECK (
    description IS NULL
    OR
    (
      description = btrim(description, E' \t\n\r')
      AND char_length(description) BETWEEN 1 AND 4000
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_client_name_canonical
  CHECK (
    client_name_snapshot IS NULL
    OR
    (
      client_name_snapshot = btrim(client_name_snapshot, E' \t\n\r')
      AND char_length(client_name_snapshot) BETWEEN 1 AND 200
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_time_zone_canonical
  CHECK (
    time_zone_id IS NULL
    OR
    (
      time_zone_id = btrim(time_zone_id, E' \t\n\r')
      AND char_length(time_zone_id) BETWEEN 1 AND 64
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_location_text_canonical
  CHECK (
    location_text IS NULL
    OR
    (
      location_text = btrim(location_text, E' \t\n\r')
      AND char_length(location_text) BETWEEN 1 AND 500
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_online_url_canonical
  CHECK (
    online_meeting_url IS NULL
    OR
    (
      online_meeting_url = btrim(online_meeting_url, E' \t\n\r')
      AND char_length(online_meeting_url) BETWEEN 1 AND 2000
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_location_fields
  CHECK (
    (
      location_type = 'Physical'
      AND location_text IS NOT NULL
      AND location_text = btrim(location_text, E' \t\n\r')
      AND char_length(location_text) BETWEEN 1 AND 500
      AND online_meeting_url IS NULL
    )
    OR
    (
      location_type = 'Online'
      AND online_meeting_url IS NOT NULL
      AND online_meeting_url = btrim(online_meeting_url, E' \t\n\r')
      AND char_length(online_meeting_url) BETWEEN 1 AND 2000
      AND location_text IS NULL
    )
    OR
    (
      location_type = 'Hybrid'
      AND location_text IS NOT NULL
      AND location_text = btrim(location_text, E' \t\n\r')
      AND char_length(location_text) BETWEEN 1 AND 500
      AND online_meeting_url IS NOT NULL
      AND online_meeting_url = btrim(online_meeting_url, E' \t\n\r')
      AND char_length(online_meeting_url) BETWEEN 1 AND 2000
    )
    OR
    (
      location_type = 'Unspecified'
      AND location_text IS NULL
      AND online_meeting_url IS NULL
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_cancel_pair
  CHECK (
    (
      cancelled_by_employee_id IS NULL
      AND cancelled_at IS NULL
    )
    OR
    (
      cancelled_by_employee_id IS NOT NULL
      AND cancelled_at IS NOT NULL
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_archive_pair
  CHECK (
    (
      archived_by_employee_id IS NULL
      AND archived_at IS NULL
    )
    OR
    (
      archived_by_employee_id IS NOT NULL
      AND archived_at IS NOT NULL
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_status_attribution
  CHECK (
    (
      status = 'Scheduled'
      AND cancelled_by_employee_id IS NULL
      AND cancelled_at IS NULL
      AND archived_by_employee_id IS NULL
      AND archived_at IS NULL
    )
    OR
    (
      status = 'Cancelled'
      AND cancelled_by_employee_id IS NOT NULL
      AND cancelled_at IS NOT NULL
      AND archived_by_employee_id IS NULL
      AND archived_at IS NULL
    )
    OR
    (
      status = 'Archived'
      AND archived_by_employee_id IS NOT NULL
      AND archived_at IS NOT NULL
      AND (
        (
          cancelled_by_employee_id IS NULL
          AND cancelled_at IS NULL
        )
        OR
        (
          cancelled_by_employee_id IS NOT NULL
          AND cancelled_at IS NOT NULL
        )
      )
    )
  );

ALTER TABLE internal.calendar_entries
  ADD CONSTRAINT ck_calendar_entries_timestamp_chronology
  CHECK (
    created_at IS NOT NULL
    AND updated_at IS NOT NULL
    AND updated_at >= created_at
    AND (
      cancelled_at IS NULL
      OR cancelled_at >= created_at
    )
    AND (
      archived_at IS NULL
      OR archived_at >= created_at
    )
    AND (
      cancelled_at IS NULL
      OR archived_at IS NULL
      OR archived_at >= cancelled_at
    )
    AND (
      cancelled_at IS NULL
      OR updated_at >= cancelled_at
    )
    AND (
      archived_at IS NULL
      OR updated_at >= archived_at
    )
  );
```

#### Participant CHECKs

```sql
ALTER TABLE internal.calendar_entry_participants
  ADD CONSTRAINT ck_calendar_entry_participants_role
  CHECK (
    participant_role IS NOT NULL
    AND participant_role IN ('Organizer', 'Attendee')
  );

ALTER TABLE internal.calendar_entry_participants
  ADD CONSTRAINT ck_calendar_entry_participants_removal_chronology
  CHECK (
    removed_at IS NULL
    OR
    (
      removed_at IS NOT NULL
      AND added_at IS NOT NULL
      AND removed_at >= added_at
    )
  );

ALTER TABLE internal.calendar_external_participants
  ADD CONSTRAINT ck_calendar_external_participants_display_name_canonical
  CHECK (
    display_name IS NOT NULL
    AND display_name = btrim(display_name, E' \t\n\r')
    AND char_length(display_name) BETWEEN 1 AND 200
  );

ALTER TABLE internal.calendar_external_participants
  ADD CONSTRAINT ck_calendar_external_participants_organization_canonical
  CHECK (
    organization_name IS NULL
    OR
    (
      organization_name = btrim(organization_name, E' \t\n\r')
      AND char_length(organization_name) BETWEEN 1 AND 200
    )
  );

ALTER TABLE internal.calendar_external_participants
  ADD CONSTRAINT ck_calendar_external_participants_email_canonical
  CHECK (
    email IS NULL
    OR
    (
      email = btrim(email, E' \t\n\r')
      AND char_length(email) BETWEEN 1 AND 320
      AND email = lower(email)
    )
  );

ALTER TABLE internal.calendar_external_participants
  ADD CONSTRAINT ck_calendar_external_participants_removal_chronology
  CHECK (
    removed_at IS NULL
    OR
    (
      removed_at IS NOT NULL
      AND created_at IS NOT NULL
      AND removed_at >= created_at
    )
  );
```

## Query indexes

```sql
CREATE INDEX ix_calendar_entries_visibility_type_status
  ON internal.calendar_entries (entry_type, status, id);

CREATE INDEX ix_calendar_entries_all_day_range
  ON internal.calendar_entries (start_date, end_date)
  WHERE is_all_day = true;

CREATE INDEX ix_calendar_entries_timed_range
  ON internal.calendar_entries (starts_at, ends_at)
  WHERE is_all_day = false;

CREATE INDEX ix_calendar_entries_department_all_day
  ON internal.calendar_entries (department_id, start_date, end_date)
  WHERE department_id IS NOT NULL AND is_all_day = true;

CREATE INDEX ix_calendar_entries_department_timed
  ON internal.calendar_entries (department_id, starts_at, ends_at)
  WHERE department_id IS NOT NULL AND is_all_day = false;

CREATE INDEX ix_calendar_entries_project_scope
  ON internal.calendar_entries (project_scope, department_id, status)
  WHERE entry_type = 'Project';

CREATE INDEX ix_calendar_entries_creator_client
  ON internal.calendar_entries (created_by_employee_id)
  WHERE entry_type = 'ClientMeeting';

-- Active internal participant pair lookups use ux_calendar_entry_participants_active_pair
-- (same columns/filter). Do not also create non-unique ix_calendar_entry_participants_active.

CREATE INDEX ix_calendar_external_participants_active
  ON internal.calendar_external_participants (calendar_entry_id)
  WHERE removed_at IS NULL;
```

No PostgreSQL extensions for V1 search. **No triggers in V1** for Calendar cross-row rules.

## Application-owned cross-row honesty

The following invariants **cannot** be expressed as single-row CHECKs and are **application-owned** in V1 (not database constraints):

| Invariant | V1 enforcement |
|---|---|
| Internal participants forbidden for `Project` | Calendar command services only |
| External participants only for `ClientMeeting` | Calendar command services only |
| Scheduled meeting-like retains ≥1 active Organizer | Application-owned with parent `row_version` |
| Newly added internal participant must be Active employee | Application-owned |

Honest boundary:

- Enforced only through Calendar command services on the central writable Persistence application boundary.
- Participant FKs and row CHECKs do **not** prevent a privileged direct SQL writer from violating these cross-row rules.
- Direct PostgreSQL tests verify constraints that actually exist (row CHECKs, FKs, partial uniques). Service/API tests verify application-owned rules.
- Ordinary module code must not receive privileged SQL access that bypasses the boundary.
- Future DB-trigger enforcement requires a **reviewed migration** and must not be silently added during implementation.
- **No V1 triggers** for these rules.

Full external-email syntax beyond trim/length/lower is also application-owned.

## Hard-delete policy

- Extend (or retain coverage of) the central `InternalSystemDbContext` hard-delete protection so tracked `EntityState.Deleted` is rejected for `CalendarEntry`, `CalendarEntryParticipant`, and `CalendarExternalParticipant`.
- Calendar removal operations must use entry **status transitions** (cancel / archive) or participant **`removed_at` soft-removal**.
- They must **never** call `DbSet.Remove`, `RemoveRange`, or convert soft removal into physical deletion.
- PostgreSQL/persistence tests: attempted tracked deletion fails and rows remain intact.
- FKs remain **ON DELETE RESTRICT**.
- Migration `Down` may drop new schema objects as an explicitly invoked rollback; that is **not** an application hard-delete path.

---

# Meeting Details constraints (Accepted / owner-ratified)

Status: **Accepted / owner-ratified** via [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). Meeting Details backend is **implemented** (migration `20260910165614_AddMeetingDetails`). Exact CHECK SQL (using `btrim(value, E' \t\n\r')` for the four-code-point edge-trim alphabet), PK/unique/partial-unique names, FK names, suppressed convention indexes, and application-owned rules are listed in D-010. Inventory: **5 / 5 / 1 / 1 / 1**. **Revision-history limitation (MD-16):** updating summary/notes overwrites live values; Shared Audit does not store raw text; V1 cannot reconstruct earlier summary/note versions.

---

# Vendor Directory constraints and indexes (Accepted / owner-ratified; implemented)

Status: **Accepted / owner-ratified** via [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md). Backend is **implemented** (migration `20260918202831_AddVendorDirectory`). Inventory: **6 / 6 / 1 / 1 / 1**.

## Primary keys and foreign keys

- Primary keys: `pk_vendors`, `pk_vendor_contacts`, `pk_vendor_service_offerings`, `pk_vendor_links`.
- Central Restrict FKs: `fk_vendors_created_by`, `fk_vendors_archived_by`.
- Vendor-owned Restrict FKs: `fk_vendor_contacts_vendor`, `fk_vendor_service_offerings_vendor`, `fk_vendor_links_vendor`.

## CHECK constraints

- Vendors: `ck_vendors_status`, `ck_vendors_display_name_nonempty`, `ck_vendors_category_nonempty`, `ck_vendors_archive_pair`, `ck_vendors_timestamp_chronology`.
- Contacts: `ck_vendor_contacts_full_name_nonempty`, `ck_vendor_contacts_timestamp_chronology`.
- Offerings: `ck_vendor_service_offerings_service_name_nonempty`.
- Links: `ck_vendor_links_link_type_nonempty`, `ck_vendor_links_https_url` (`url ~* '^https://'`).

## Unique and supporting indexes

- `ux_vendor_contacts_primary_per_vendor`: UNIQUE (`vendor_id`) WHERE `is_primary = true AND removed_at IS NULL`.
- `ix_vendors_status_category_display_name`: (`status`, `category`, `display_name`).
- `ix_vendors_archived_at`: (`archived_at`).
- `ix_vendor_contacts_active_vendor_id`, `ix_vendor_service_offerings_active_vendor_id`, and `ix_vendor_links_active_vendor_id`: (`vendor_id`) WHERE `removed_at IS NULL`.

UUID `vendors.row_version` protects the aggregate. PUT omission soft-removes children through `removed_at`; no Vendor Directory application path uses `EntityState.Deleted`. Exact expressions and behavior are governed by D-012.

---

# Task Management constraints and indexes (Accepted / owner-ratified; implemented)

Status: **Accepted / owner-ratified** via [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md). Backend is **implemented** (migration `20260920005925_AddTaskManagement`). Inventory **7 / 7 / 1 / 1 / 1**.

## Primary keys and foreign keys

- Primary keys: `pk_tasks`, `pk_task_assignments`, `pk_task_assignment_status_history`.
- Central Restrict FKs: `fk_tasks_created_by`, `fk_tasks_cancelled_by`, `fk_tasks_archived_by`, `fk_task_assignments_assignee`, `fk_task_assignments_assigned_by`, `fk_task_assignments_withdrawn_by`, `fk_task_assignments_department_snapshot` (nullable; enforced when non-null), `fk_task_assignment_status_history_changed_by`.
- Task-owned Restrict FKs: `fk_task_assignments_task`, `fk_task_assignments_replacement`, `fk_task_assignment_status_history_assignment`.

## CHECK constraints

- Tasks: `ck_tasks_title_nonempty`, `ck_tasks_description_nonempty_when_present`, `ck_tasks_priority`, `ck_tasks_time_zone_id_nonempty`, `ck_tasks_cancel_pair`, `ck_tasks_archive_pair`, `ck_tasks_timestamp_chronology`.
- Assignments: `ck_task_assignments_status`, `ck_task_assignments_rejection`, `ck_task_assignments_withdrawal`, `ck_task_assignments_replacement`, `ck_task_assignments_completed`.
- History: `ck_task_assignment_status_history_transition`, `ck_task_assignment_status_history_rejection_reason`.

## Unique and supporting indexes

- `ux_task_assignments_unresolved_assignee`: UNIQUE (`task_id`, `assignee_employee_id`) WHERE status in PendingAcceptance/Accepted/InProgress/Rejected.
- `ux_task_assignment_status_history_operation`: UNIQUE (`task_assignment_id`, `operation_id`).
- Supporting: `ix_tasks_deadline_at`, `ix_tasks_archived_at_updated_at`, `ix_tasks_created_by_archived_at`, `ix_tasks_archived_by_employee_id`, `ix_tasks_cancelled_by_employee_id`, `ix_task_assignments_assignee_status`, `ix_task_assignments_department_status`, `ix_task_assignments_task_status`, `ix_task_assignments_assigned_by_employee_id`, `ix_task_assignments_withdrawn_by_employee_id`, `ix_task_assignments_replacement_assignment_id`, `ix_task_assignment_status_history_changed_at`, `ix_task_assignment_status_history_changed_by_employee_id`.

UUID `row_version` tokens protect tasks and assignments independently. `assignee_department_id_snapshot` is nullable; the department FK applies only when non-null. History is append-only. Exact expressions and behavior are governed by D-013.

---

# Files Repository and File Storage constraints and indexes (Accepted / owner-ratified; backend implemented)

Status: **Accepted / owner-ratified** via [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md). Backend is **implemented** (migration `20260920151313_AddFilesRepository`). Inventory **8 / 8 / 1 / 1 / 1**. Automated validation complete. Manual acceptance pending.

## Primary keys and foreign keys

- Primary keys: `pk_stored_file_objects`, `pk_repository_files`, `pk_repository_file_versions`, `pk_repository_file_access_audit_events`.
- Central Restrict FKs: `fk_repository_files_owner`, `fk_repository_files_archived_by`, `fk_repository_file_versions_stored_object`, `fk_repository_file_versions_uploaded_by`, `fk_repository_file_access_audit_actor`.
- Files Repository–owned Restrict FKs: `fk_repository_files_current_version` (composite same-file current version), `fk_repository_file_versions_file`, `fk_repository_file_access_audit_file`, `fk_repository_file_access_audit_version`.

## CHECK constraints

- Stored objects: `ck_stored_file_objects_size_bytes`, `ck_stored_file_objects_content_type`, `ck_stored_file_objects_container`, `ck_stored_file_objects_blob_key`, `ck_stored_file_objects_sha256`, `ck_stored_file_objects_scan_status`, `ck_stored_file_objects_scan_pair`.
- Repository files: `ck_repository_files_display_name`, `ck_repository_files_description`, `ck_repository_files_archive_pair`, `ck_repository_files_timestamp_chronology`.
- Versions: `ck_repository_file_versions_number`, `ck_repository_file_versions_original_name`.
- Access audit: `ck_repository_file_access_audit_outcome`.

## Unique and supporting indexes

- `ak_repository_file_versions_file_id`: UNIQUE (`repository_file_id`, `id`).
- `ux_repository_file_versions_number`: UNIQUE (`repository_file_id`, `version_number`).
- `ux_repository_file_versions_stored_object`: UNIQUE (`stored_file_object_id`).
- Supporting: `ix_repository_files_archived_at_updated_at`, `ix_repository_files_owner_archived_at`, `ix_repository_file_versions_file_uploaded_at`, `ix_repository_file_access_audit_file_accessed_at`, `ix_repository_file_access_audit_actor_accessed_at`, `ix_stored_file_objects_sha256_hash`, plus ratified EF FK supporting indexes listed in D-014.

UUID `repository_files.row_version` protects the logical file. Versions and access-audit rows are immutable/append-only. Exact expressions and behavior are governed by D-014.

# Reports and Private Notes constraints and indexes

- PKs: `pk_reports`, `pk_report_recipients`, `pk_report_attachments`, `pk_personal_notes`.
- Restrictive FKs: `fk_reports_author_employee`, `fk_report_recipients_report`, `fk_report_recipients_reviewer_employee`, `fk_report_attachments_report`, `fk_report_attachments_stored_file_object`, `fk_report_attachments_uploaded_by_employee`, `fk_personal_notes_owner_employee`.
- Checks: normalized title/body constraints, `ck_reports_status`, `ck_reports_submission_number`, `ck_reports_chronology`, recipient kind/decision/submission/comment/review-pair constraints, attachment original-name constraint, and note chronology.
- Unique indexes: `ux_report_recipients_submission_reviewer`, `ux_report_attachments_stored_object`.
- Supporting indexes: `ix_reports_author_updated_at`, `ix_reports_status_updated_at`, `ix_report_recipients_reviewer_decision_assigned_at`, `ix_report_attachments_report_uploaded_at`, uploader FK support, and `ix_personal_notes_owner_archived_updated_at`.

Exact expressions are ratified in [D-047](decisions/D-047-REPORTS-AND-PRIVATE-NOTES.md) and materialized by migration `20261002025953_AddReportsAndPrivateNotes`.
