# Shared Foundation Physical Data Model

This model implements the locked logical foundation in the dedicated internal PostgreSQL database established by D-007. All tables use the `internal` schema, UUID primary keys, lowercase `snake_case`, `timestamptz` instants and restrictive historical foreign keys.

| **Packet status:** The 11-table shared foundation below remains **ratified and implemented**. Sections **Shared Audit physical model** and **Profiles V1 physical model** are **owner-ratified (design)** and **implemented** (migrations generated and applied in disposable PostgreSQL validation: `20260908212048_AddSharedAuditFoundation`, `20260908212823_AddEmployeeProfiles`). [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) is **Accepted / owner-ratified**: V1 biography/work-phone delivery scope; photograph and skills remain approved deferred future requirements. The **Calendar physical model** section is **Accepted / owner-ratified** per [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) and backend **implemented** (migration `20260909194410_AddCalendarEntries`). Meeting Details backend is **implemented**; [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (migration `20260910165614_AddMeetingDetails`). Vendor Directory physical and behavior design is **Accepted / owner-ratified** in [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md); backend is **implemented** (migration `20260918202831_AddVendorDirectory`). Task Management physical and behavior design is **Accepted / owner-ratified** in [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md); backend is **implemented** (migration `20260920005925_AddTaskManagement`). Files Repository / File Storage physical and behavior design is **Accepted / owner-ratified** in [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); backend is **implemented** (migration `20260920151313_AddFilesRepository`; automated validation complete; manual acceptance pending). Employment Portal V1 behavior and additive expansion of `ck_employment_change_sets_operation_type` are **Accepted / owner-ratified** in [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260921153136_ExpandEmploymentPortalOperations`). Inventory **9 / 9 / 1 / 1 / 1**. Recurrence remains deferred. |
|---|

The logical `Project` calendar-entry type is outside this 11-table shared physical foundation. It is a Calendar-owned date-range with exclusive Department or CompanyWide scope, not a separate `projects` table or project-management feature. It does not change `InitialInternalFoundation`. Calendar physical tables, PostgreSQL `date` mapping, constraints, indexes, ownership and migration ordering are **Accepted / owner-ratified** in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md); migration `20260909194410_AddCalendarEntries` is **implemented**.

```mermaid
erDiagram
    departments {
        uuid id PK
        varchar code
        varchar normalized_code UK
        varchar display_name
        boolean is_active
        timestamptz created_at
        timestamptz updated_at
        uuid row_version
    }
    employees {
        uuid id PK
        varchar employee_number UK
        varchar display_name
        varchar work_email
        varchar normalized_work_email UK
        varchar employment_status
        timestamptz hired_at
        timestamptz activated_at
        timestamptz deactivated_at
        uuid created_by_employee_id FK
        timestamptz created_at
        timestamptz updated_at
        uuid row_version
    }
    employee_identity_links {
        uuid id PK
        uuid employee_id FK
        varchar identity_provider
        varchar tenant_id
        varchar subject_id
        timestamptz linked_at
        timestamptz unlinked_at
        uuid linked_by_employee_id FK
    }
    employee_job_assignments {
        uuid id PK
        uuid employee_id FK
        varchar job_title
        timestamptz started_at
        timestamptz ended_at
        varchar change_reason
        uuid assigned_by_employee_id FK
        timestamptz created_at
    }
    employee_department_memberships {
        uuid id PK
        uuid employee_id FK
        uuid department_id FK
        timestamptz started_at
        timestamptz ended_at
        uuid assigned_by_employee_id FK
        varchar change_reason
        timestamptz created_at
    }
    roles {
        uuid id PK
        varchar code
        varchar normalized_code UK
        varchar display_name
    }
    employee_role_assignments {
        uuid id PK
        uuid employee_id FK
        uuid role_id FK
        uuid scope_department_id FK
        timestamptz started_at
        timestamptz ended_at
        uuid assigned_by_employee_id FK
        varchar reason
        timestamptz created_at
    }
    organizational_groups {
        uuid id PK
        varchar code
        varchar normalized_code UK
        varchar display_name
        boolean is_active
        timestamptz created_at
        timestamptz updated_at
        uuid row_version
    }
    organizational_group_memberships {
        uuid id PK
        uuid organizational_group_id FK
        uuid employee_id FK
        timestamptz started_at
        timestamptz ended_at
        uuid assigned_by_employee_id FK
        varchar reason
        timestamptz created_at
    }
    employee_status_history {
        uuid id PK
        uuid employee_id FK
        varchar previous_status
        varchar new_status
        varchar reason
        uuid changed_by_employee_id FK
        timestamptz changed_at
        uuid operation_id UK
    }
    employment_change_sets {
        uuid id PK
        uuid target_employee_id FK
        varchar operation_type
        uuid performed_by_employee_id FK
        varchar reason
        jsonb before_snapshot
        jsonb after_snapshot
        uuid correlation_id UK
        timestamptz performed_at
    }

    employees ||--o{ employees : created_by
    employees ||--o{ employee_identity_links : identity
    employees ||--o{ employee_job_assignments : title_history
    employees ||--o{ employee_department_memberships : department_history
    departments ||--o{ employee_department_memberships : memberships
    employees ||--o{ employee_role_assignments : role_history
    roles ||--o{ employee_role_assignments : grants
    departments ||--o{ employee_role_assignments : head_scope
    organizational_groups ||--o{ organizational_group_memberships : memberships
    employees ||--o{ organizational_group_memberships : group_history
    employees ||--o{ employee_status_history : status_history
    employees ||--o{ employment_change_sets : target
```

`employees` deliberately has no `job_title`; the only current title is the row in `employee_job_assignments` whose `ended_at` is null. An employee may have no active department only where policy permits, including global administrators, and the partial unique membership index permits at most one active department while retaining history. Two PostgreSQL statement-level triggers acquire one shared transaction advisory lock before role or membership rows are locked; a separate row-level trigger pair then enforces that every active Head scope matches and retains the employee's active department membership. RBAC role assignments and Administration Committee group memberships are separate tables and lifecycles.

Work-email and reference-code normalization is physical, not caller convention. The context derives `normalized_work_email` and every `normalized_code` as `upper(btrim(source_value))`; database checks reject direct writes that allow either value to drift. Uniqueness indexes use the normalized columns.

`employee_status_history.changed_by_employee_id` and `employment_change_sets.performed_by_employee_id` are required. Both audit tables are append-only in ordinary EF operations and through database triggers that reject direct `UPDATE` and `DELETE`. Employment snapshots are serialized server-side from the typed allowlist (`employee_number`, `display_name`, `work_email`, `employment_status`, lifecycle dates, `job_title`, `department_id`, `role_codes`, and `organizational_group_ids`); arbitrary caller JSON is not an application contract.

| **Employment Portal V1 ([D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), Accepted / owner-ratified):** Backend is **implemented**. Portal reuses these foundation tables and UUID `row_version` concurrency. Migration **9** `20260921153136_ExpandEmploymentPortalOperations` replaces only `ck_employment_change_sets_operation_type` to permit the twelve-value catalog (Hire, Activate, Deactivate, Reactivate, Promote, Transfer, RevokeDepartment, AssignRole, RevokeRole, CommitteeChange, UpdateEmployee, CeoHandover). Hire status history uses `PendingOnboarding → PendingOnboarding`. Successful Portal mutations write employment change sets (and status history when status changes) without duplicate Shared Audit success rows; active non-CEO denials write one privacy-safe Shared Audit denial only. |
|---|

## Stable reference identifiers

| Kind | Code | UUID |
|---|---|---|
| Department | `IT_SOLUTIONS` | `10000000-0000-0000-0000-000000000001` |
| Department | `MARKETING` | `10000000-0000-0000-0000-000000000002` |
| Department | `EVENTS` | `10000000-0000-0000-0000-000000000003` |
| Role | `Employee` | `20000000-0000-0000-0000-000000000001` |
| Role | `HeadOfDepartment` | `20000000-0000-0000-0000-000000000002` |
| Role | `Administration` | `20000000-0000-0000-0000-000000000003` |
| Role | `CEO` | `20000000-0000-0000-0000-000000000004` |
| Organizational group | `ADMINISTRATION_COMMITTEE` | `30000000-0000-0000-0000-000000000001` |

These published identifiers are compatibility contracts. Later migrations may add or retire reference rows but must never change or reuse an existing UUID. A code rename requires an explicit migration and compatibility adapter or alias where consumers still use the earlier code.

## Sole write owners (implemented foundation)

| Tables | Sole write owner |
|---|---|
| `departments`, `organizational_groups`, `organizational_group_memberships` | Shared Organization (Employment Portal may change Administration Committee membership only through an Organization-owned application contract per [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)) |
| `employees`, `employee_status_history`, `employee_job_assignments`, `employee_department_memberships`, `employee_role_assignments`, `employment_change_sets` | Employment Portal (logical production write owner; physical entities remain in Organization Domain; Bootstrap/D-011 remains a separate non-HTTP writer path) |
| `employee_identity_links` | Authentication integration |
| `roles` | Authorization foundation |

---

# Shared Audit physical model (owner-ratified (design); implemented)

Status: **owner-ratified (design)** and **implemented**. Migration `20260908212048_AddSharedAuditFoundation` generated and applied in disposable PostgreSQL validation.

## Purpose

Provide a reusable, append-only cross-module audit store so sensitive modules (Profiles first) can record actor, target, action, outcome, correlation, timestamp and allowlisted before/after snapshots **without** writing Employment-owned `employment_change_sets` or `employee_status_history`.

## Sole write owner and access

| Item | Rule |
|---|---|
| Table | `internal.shared_audit_events` |
| Sole write owner | **Shared Audit/Integration** |
| Module writes | **Contract only** via application abstraction (for example `ISharedAuditEventWriter`) implemented in central Persistence |
| Forbidden | Profiles (or any other module) writing Employment-owned audit/history tables for shared concerns |
| V1 read API | **No** Profiles audit-read endpoint in V1 |

## Entity-relationship

```mermaid
erDiagram
    employees {
        uuid id PK
    }
    shared_audit_events {
        uuid id PK
        timestamptz occurred_at
        uuid correlation_id
        uuid actor_employee_id FK
        varchar module_code
        varchar action_code
        varchar resource_type
        uuid resource_id
        varchar outcome
        jsonb before_snapshot
        jsonb after_snapshot
        int snapshot_schema_version
    }
    employees ||--o{ shared_audit_events : actor
```

`resource_id` is an **opaque UUID**. It has **no** foreign key to `employees`, `employee_profiles`, or any other business table, so Denied events may record a supplied route identifier without claiming the target exists.

## Column dictionary

| Column | PostgreSQL type | Null | Max / rule |
|---|---|---|---|
| `id` | `uuid` | NOT NULL | Primary key |
| `occurred_at` | `timestamptz` | NOT NULL | UTC event time |
| `correlation_id` | `uuid` | NOT NULL | **Server-generated operation/correlation UUID** (see below) |
| `actor_employee_id` | `uuid` | NOT NULL | Authenticated active actor; FK → `employees(id)` **ON DELETE RESTRICT / NO ACTION** |
| `module_code` | `varchar(64)` | NOT NULL | Stable producer code (Profiles V1: `Profiles`) |
| `action_code` | `varchar(128)` | NOT NULL | Stable action code (see Profiles mapping below) |
| `resource_type` | `varchar(128)` | NOT NULL | Profiles V1: `EmployeeProfile` |
| `resource_id` | `uuid` | NULL | Opaque resource id when applicable |
| `outcome` | `varchar(32)` | NOT NULL | `Succeeded` or `Denied` for the currently ratified design version |
| `before_snapshot` | `jsonb` | NULL | Server-built allowlisted snapshot; every non-null value must be a JSON **object** |
| `after_snapshot` | `jsonb` | NULL | Server-built allowlisted snapshot; every non-null value must be a JSON **object** |
| `snapshot_schema_version` | `integer` | NULL | **NULL** when both snapshots are NULL; **NOT NULL and ≥ 1** when either snapshot is present (null-safe CHECK in constraints document) |

### `correlation_id` semantics

`correlation_id` is a **server-generated operation/correlation UUID**:

- Generated independently of client-supplied headers
- Propagated through the request operation, application logs and the Shared Audit write
- Shared by a Profiles mutation and its corresponding audit event when both commit in one transaction
- **Not** the W3C Activity/`traceparent` TraceId, Cloudflare Ray ID, or any other external textual trace identifier

### Generic snapshot invariants (table-level)

These apply to every module using Shared Audit:

- `before_snapshot` and `after_snapshot` are independently nullable JSONB.
- Every non-null snapshot must be a JSON object (`jsonb_typeof = 'object'`).
- `snapshot_schema_version` is NULL iff both snapshots are NULL; otherwise it is **NOT NULL** and ≥ 1 (enforced with an explicit `IS NOT NULL` limb so PostgreSQL CHECK null-semantics cannot accept a present snapshot with a null version—see [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md)).
- **No** generic CHECK ties `outcome` to snapshot presence. Future successful create, archive, download or system actions may legitimately carry one snapshot, both, or neither.

Caller-supplied snapshot JSON is not an application contract. The Shared Audit writer serializes from typed allowlists only.

## Profiles V1 audit mapping (application-contract rules)

These rules are **Profiles action-contract** requirements enforced by the Shared Audit application writer and tests. They are **not** generic PostgreSQL outcome constraints.

| Scenario | `action_code` | `outcome` | `resource_id` | Snapshots / schema version |
|---|---|---|---|---|
| Successful self-edit (real mutation) | `ProfileSelfUpdated` | `Succeeded` | Target employee id | **Both** Profiles-only before/after required; `snapshot_schema_version = 1` |
| Successful CEO edit (real mutation) | `ProfileCeoUpdated` | `Succeeded` | Target employee id | **Both** Profiles-only before/after required; `snapshot_schema_version = 1` |
| Authenticated active non-CEO cross-edit attempt | `ProfileUpdateDenied` | `Denied` | **Supplied** route UUID (opaque) | **Both** snapshots NULL; `snapshot_schema_version` NULL |

Additional Profiles rules:

- Authorize CEO vs non-CEO **before** loading the target employee for cross-edit PATCH.
- Denied events must **not** claim the target exists.
- Anonymous, unlinked and inactive-caller failures are authentication-boundary concerns and are **not** persisted by Profiles into Shared Audit.
- Validation failures, malformed requests and concurrency conflicts use structured diagnostics only; they do **not** require Shared Audit rows for Profiles V1.
- No-op PATCH (normalized values equal stored values) returns success without mutation and **without** a Succeeded audit row.
- Successful mutation and audit insertion **must share one database transaction** (same unit of work / `SaveChanges`) and the **same** `correlation_id`.
- Profiles V1 snapshot schema version `1` allowlist only: `professional_biography`, `work_phone` (JSON null permitted). Never include roles, identity subjects, employment history, name, email, title, department, status or unrelated employee fields.

## Information minimization and retention

- Minimize every snapshot to the producing module’s allowlist.
- Retain append-only rows indefinitely for V1 (same posture as foundation employment audit). Operational purge/archive requires a later ratified policy and is out of Profiles V1 scope.
- Least-privilege runtime roles must not own the table or be able to disable append-only triggers.

## Hard-delete and immutability

Database enforcement is mandatory; application-layer restrictions alone are insufficient:

- Trigger function `internal.prevent_shared_audit_mutation()` uses a **fixed safe** `search_path` (for example `pg_catalog` only) and is invoked through a **schema-qualified** reference.
- Trigger `trg_shared_audit_events_append_only` rejects **both** `UPDATE` and `DELETE` on `internal.shared_audit_events`.
- Actor FK uses **RESTRICT / NO ACTION**; there must be **no cascade path** capable of deleting audit history when employees or other referenced rows change.
- Direct PostgreSQL integration tests must prove `UPDATE` and `DELETE` fail while the trigger remains enabled.
- Dropping or disabling the append-only function/trigger is allowed **only** through an explicitly reviewed future migration (for example table retirement), never by runtime application code.
- Application `InternalSystemDbContext` additionally rejects tracked modification/deletion of shared audit entities.
- No independent business API deletes audit rows.

## EF / ownership boundary

- Shared Audit Domain entity types must not create unauthorized module cycles.
- Actor FK to `employees` is configured at the **central Persistence integration boundary** after contributors register entities when a module mapping project cannot legally reference Organization Domain.
- Central Persistence remains the only writable persistence assembly and migrations assembly.

---

# Profiles V1 physical model (owner-ratified (design); implemented)

Status: **owner-ratified (design)** and **implemented**. Migration `20260908212823_AddEmployeeProfiles` generated and applied in disposable PostgreSQL validation. Photograph and skills are **deferred** by [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) (**Accepted / owner-ratified**); they remain approved product requirements for later additive delivery. Do **not** implement photograph or skills in Profiles V1.

## Sole write owner and access

| Item | Rule |
|---|---|
| Table | `internal.employee_profiles` |
| Sole write owner | **Profiles** |
| Employment Portal | Must **never** insert/update/delete `employee_profiles` directly |
| Provisioning | Future employee creation calls a **Profiles-owned** application contract inside the **same database transaction** as employee creation |
| Lazy create | **Forbidden** — no ensure-on-write upsert on PATCH |

## Entity-relationship

```mermaid
erDiagram
    employees {
        uuid id PK
    }
    employee_profiles {
        uuid employee_id PK_FK
        varchar professional_biography
        varchar work_phone
        timestamptz created_at
        timestamptz updated_at
        uuid row_version
    }
    employees ||--|| employee_profiles : profile
```

## Column dictionary

| Column | PostgreSQL type | Null | Max / rule |
|---|---|---|---|
| `employee_id` | `uuid` | NOT NULL | PK; FK → `employees(id)` **ON DELETE RESTRICT / NO ACTION**; exactly one profile row per employee |
| `professional_biography` | `varchar(2000)` | NULL | Max **2000 Unicode scalar values**; never empty string |
| `work_phone` | `varchar(32)` | NULL | Max stored length **32**; never empty string; phone rules below |
| `created_at` | `timestamptz` | NOT NULL | UTC |
| `updated_at` | `timestamptz` | NOT NULL | UTC |
| `row_version` | `uuid` | NOT NULL | Optimistic concurrency token |

**Explicitly absent in V1:**

- Photograph column / `profile_photo_file_object_id`
- `employee_profile_skills` table
- `updated_by_employee_id` (audit uses Shared Audit, not a profiles column)

## Normalization and validation (application and PostgreSQL)

### Professional biography

- Application edge-trim uses only `value.Trim(' ', '\t', '\n', '\r')` (U+0020, U+0009, U+000A, U+000D). Do **not** use parameterless .NET `Trim()`.
- After that trim, if the result is empty → SQL `NULL`.
- **Only** those four characters are removed from field edges. Other Unicode whitespace, including U+00A0 NO-BREAK SPACE, is **not** trimmed; in biography it is preserved and counted toward the Unicode scalar length.
- Stored non-null values must already be canonically trimmed; PostgreSQL requires `professional_biography = btrim(professional_biography, E' \t\n\r')`. Parameterless `btrim(value)` must **not** be treated as equivalent.
- Length measured as Unicode **scalar values** (Unicode code points): application uses .NET `Rune` enumeration (`EnumerateRunes()`) **after** the shared edge-trim; PostgreSQL uses `char_length(professional_biography)`, which for UTF-8 text counts code points equivalently.
- Do **not** use .NET `string.Length` (UTF-16 code units) or grapheme-cluster APIs for this rule.
- Non-null values must satisfy `1 ≤ scalar_count ≤ 2000`.

### Work phone

- Application edge-trim uses only `value.Trim(' ', '\t', '\n', '\r')`. Do **not** use parameterless .NET `Trim()`.
- After that trim, if the result is empty → SQL `NULL`.
- **Only** those four characters are removed from field edges. Other Unicode whitespace, including U+00A0 NO-BREAK SPACE, is **not** trimmed; in work phone it is **rejected** because it is outside the permitted phone character set (`0-9`, space U+0020, `-`, `(`, `)`, and optional leading `+`).
- Stored non-null values must already be canonically trimmed; PostgreSQL requires `work_phone = btrim(work_phone, E' \t\n\r')`. Parameterless `btrim(value)` must **not** be treated as equivalent.
- Max stored length 32 (application Rune/`char_length` ≤ 32 after canonical trim).
- Character set: optional single `+` **only as the first character**; remaining characters only ASCII digits `0-9`, spaces (U+0020), hyphens `-`, and parentheses `(` `)`.
- Non-null phone must contain between **7 and 15** ASCII digit characters (`0-9`), counted after removing non-digits via a `[0-9]`-equivalent class. Authorize only `Char.IsAsciiDigit` / `char.IsAsciiDigit` or direct comparison from `'0'` through `'9'`. **Prohibit** Regex `\d` and `Char.IsDigit` / `char.IsDigit`.
- Application validation and PostgreSQL `CHECK` must encode the same rules (see constraints document).

### PATCH document rules (design ratified; implemented)

Property categories evaluated **separately**:

| Category | Members | Role |
|---|---|---|
| Editable | `professionalBiography`, `workPhone` | Profiles-owned fields; optional individually |
| Required concurrency | `rowVersion` | Not editable; concurrency token only |
| Unknown / forbidden | Every other JSON member | Includes Employment-owned and directory fields |

**Syntactically valid `rowVersion`** means only:

1. The property is present
2. The value is non-null
3. The value is a well-formed UUID
4. The value is not the empty UUID (`00000000-0000-0000-0000-000000000000`)

Request-shape validation does **not** include matching the current stored token. A well-formed, nonempty UUID that does not match the current token is **stale** → **409**, never malformed or invalid request syntax → **400**.

A syntactically valid PATCH body must contain:

1. A **syntactically valid** `rowVersion`, and
2. **At least one editable** property (`professionalBiography` and/or `workPhone`).

#### Locked PATCH processing order

1. Authenticate and resolve the active employee.
2. Apply endpoint authorization.
3. For CEO cross-employee `PATCH /api/v1/profiles/{employeeId}`, reject a non-CEO with **403** before loading the target.
4. Validate request shape and `rowVersion` syntax:
   - Missing / null / malformed / empty UUID `rowVersion` → **400**
   - No editable property → **400**
   - Unknown or Employment-owned property → **400**
5. Load the authorized active target:
   - Missing or inactive target → **404**
6. Compare or apply the supplied concurrency token:
   - Well-formed, nonempty but stale `rowVersion` → **409**
7. Normalize the supplied editable values:
   - If unchanged, return **200** with unchanged `rowVersion` and no mutation / audit
8. Otherwise perform the atomic mutation and audit write.

| Body / outcome | Result |
|---|---|
| `{ "rowVersion": "..." }` only | **400** (no editable property) |
| `{}` | **400** |
| Neither `professionalBiography` nor `workPhone` present | **400** |
| Missing, null, malformed or empty UUID `rowVersion` | **400** (syntax) |
| Unknown JSON member | **400** (strict allowlist; never ignored) |
| Employment-owned / authoritative directory property (examples: `employeeId`, `employeeNumber`, `displayName`, `workEmail`, `department`, `departmentId`, `jobTitle`, `employmentStatus`, `roles`, identity information) | **400** — rejected, **never ignored** |
| Missing or inactive target (after authorized load) | **404** |
| Syntactically valid but stale `rowVersion` (does not match current token) | **409** (not 400) |
| Editable property present with JSON `null` | Clears that field to SQL `NULL` |
| Editable property omitted | Unchanged |
| At least one editable property present; after normalization its value(s) equal stored value(s) | **200** no-op: unchanged `rowVersion`, **no** mutation, **no** audit event |

Do **not** describe `rowVersion` as an editable property. No-op **200** applies only when at least one editable property was present and normalized submitted values already equal stored values. Distinctions: syntactic request validity → **400**; target availability → **404**; current-token mismatch → **409**.

## Lifecycle

- Migration `AddEmployeeProfiles` **backfills one row for every existing employee** (null bio/phone, timestamps, distinct initial `row_version` per row) so every employee has a real concurrency token before editing.
- Future employee creation provisions the profile through the Profiles-owned contract in the same transaction (commit or roll back together). No outbox for the current modular monolith.
- Deactivation retains the profile row; active-directory queries hide inactive employees.
- Profiles are not independently hard-deleted; tracked hard deletes are prohibited.

## Directory projection (physical query shape)

Active directory reads join:

- `employees` (`employment_status = Active`)
- `INNER JOIN employee_profiles`
- Active `employee_department_memberships` / `departments` (department may be null)
- Active `employee_job_assignments` for current title only

V1 API directory fields do **not** expose `employee_number`, roles, committee membership, identity subjects or employment history. List responses omit `row_version`; detail/`me`/successful update responses include `row_version`.

## EF / ownership boundary

- Profiles Domain stores `EmployeeId` as a scalar UUID and **must not** reference Organization Domain.
- Cross-module FK `employee_profiles.employee_id` → `employees.id` is configured in **central Persistence** after both entities are registered.
- **No** `Profiles.Persistence` → `Organization.Domain` project dependency.
- Central Persistence remains the only writable persistence boundary and migrations assembly.

## Ratified V1 HTTP contract (design ratified; implemented)

| Method | Route | Notes |
|---|---|---|
| `GET` | `/api/v1/profiles` | Paginated active directory |
| `GET` | `/api/v1/profiles/me` | Caller detail |
| `GET` | `/api/v1/profiles/{employeeId}` | Active target; else 404 |
| `PATCH` | `/api/v1/profiles/me` | Self-edit Profiles-owned fields |
| `PATCH` | `/api/v1/profiles/{employeeId}` | CEO only; authorize before target load |

Additional API rules:

- Presence-aware PATCH per the PATCH document rules and locked processing order above: editable = `professionalBiography` / `workPhone`; required concurrency = `rowVersion` (not editable); strict allowlist; Employment-owned/directory properties → **400** (never ignored).
- Syntactically valid PATCH body requires a **syntactically valid** `rowVersion` (present, non-null, well-formed UUID, not empty) **and** at least one editable property. `{ "rowVersion": "..." }` alone, `{}`, and bodies with neither editable field → **400**. Matching the current stored token is **not** part of request-shape validation.
- Explicit JSON `null` clears an editable field; omitted editable fields unchanged; no-op only when an editable property was present and normalized values equal stored → **200** with unchanged `rowVersion` and **no** audit event.
- No ETag/If-Match in V1.
- `page` default 1; `pageSize` default 25; maximum 100.
- `search` uses the **same** canonical edge-trim set (U+0020, U+0009, U+000A, U+000D) via application `Trim(' ', '\t', '\n', '\r')`. After trim: empty → no search filter; nonempty → maximum **100** Unicode scalar values. Other Unicode whitespace (including U+00A0) is preserved as search content. Escape `%`, `_`, and the selected escape character before literal `ILIKE`; SQL must use an explicit `ESCAPE` clause; search values remain parameters (never SQL interpolation).
- Optional `departmentId` filter; stable sort by display name then employee id.
- Status codes: unauthenticated → **401**; authenticated unlinked/inactive caller → **403**; non-CEO cross-edit → **403** before target loading; syntactic / allowlist / missing-editable failures → **400**; missing or inactive target → **404**; well-formed nonempty but stale `rowVersion` → **409** (never described as malformed or invalid syntax).

## Migration ordering (implemented)

1. `20260903050237_InitialInternalFoundation` (implemented)
2. `20260908212048_AddSharedAuditFoundation` (implemented)
3. `20260908212823_AddEmployeeProfiles` (implemented)

Inventory: **3** migrations, **3** designers, **1** model snapshot, **1** production `DbContext`, **1** central migration stream.

---

# Calendar physical model (Accepted / owner-ratified; implemented)

Status: **Accepted / owner-ratified** via [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md). Calendar backend is **implemented** (module under `src/Modules/Calendar`, migration `20260909194410_AddCalendarEntries`). Meeting Details backend is **implemented** (migration `20260910165614_AddMeetingDetails`). Inventory: **5 / 5 / 1 / 1 / 1**. Recurrence remains deferred.

## Sole write owner and access

| Item | Rule |
|---|---|
| Tables | `internal.calendar_entries`, `internal.calendar_entry_participants`, `internal.calendar_external_participants` |
| Sole write owner | **Calendar** |
| Other modules | Read via application contracts or foreign keys only; must **not** write Calendar tables directly |
| Meeting Details | **Implemented**; Accepted physical model in [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md); migration `20260910165614_AddMeetingDetails` |

## Entity-relationship

```mermaid
erDiagram
    employees {
        uuid id PK
    }
    departments {
        uuid id PK
    }
    calendar_entries {
        uuid id PK
        varchar entry_type
        varchar title
        varchar description
        varchar project_scope
        uuid department_id FK
        varchar client_name_snapshot
        boolean is_all_day
        date start_date
        date end_date
        timestamptz starts_at
        timestamptz ends_at
        varchar time_zone_id
        varchar location_type
        varchar location_text
        varchar online_meeting_url
        varchar status
        uuid created_by_employee_id FK
        uuid cancelled_by_employee_id FK
        timestamptz cancelled_at
        uuid archived_by_employee_id FK
        timestamptz archived_at
        timestamptz created_at
        timestamptz updated_at
        uuid row_version
    }
    calendar_entry_participants {
        uuid id PK
        uuid calendar_entry_id FK
        uuid employee_id FK
        varchar participant_role
        uuid added_by_employee_id FK
        timestamptz added_at
        timestamptz removed_at
    }
    calendar_external_participants {
        uuid id PK
        uuid calendar_entry_id FK
        varchar display_name
        varchar organization_name
        varchar email
        timestamptz created_at
        timestamptz removed_at
    }
    departments ||--o{ calendar_entries : department_scope
    employees ||--o{ calendar_entries : created_by
    employees ||--o{ calendar_entries : cancelled_by
    employees ||--o{ calendar_entries : archived_by
    calendar_entries ||--o{ calendar_entry_participants : internals
    employees ||--o{ calendar_entry_participants : participant
    employees ||--o{ calendar_entry_participants : added_by
    calendar_entries ||--o{ calendar_external_participants : externals
```

## Column dictionaries

### `calendar_entries`

| Column | PostgreSQL type | Null | Max / rule |
|---|---|---|---|
| `id` | `uuid` | NOT NULL | Primary key |
| `entry_type` | `varchar(32)` | NOT NULL | `DepartmentMeeting` \| `EventDate` \| `Project` \| `ClientMeeting` \| `OnSiteMeeting` |
| `title` | `varchar(200)` | NOT NULL | Canonical trim; length 1–200 |
| `description` | `varchar(4000)` | NULL | Canonical trim when present; length 1–4000 |
| `project_scope` | `varchar(32)` | NULL | Project only: `Department` \| `CompanyWide`; else NULL |
| `department_id` | `uuid` | NULL | Type-specific department rules (see CHECKs) |
| `client_name_snapshot` | `varchar(200)` | NULL | Required for ClientMeeting; else NULL |
| `is_all_day` | `boolean` | NOT NULL | All-day vs timed XOR with date/timestamp columns |
| `start_date` | `date` | NULL | Required when all-day; inclusive range with `end_date` |
| `end_date` | `date` | NULL | Required when all-day; `end_date >= start_date` |
| `starts_at` | `timestamptz` | NULL | Required when timed; UTC |
| `ends_at` | `timestamptz` | NULL | Required when timed; `ends_at > starts_at` |
| `time_zone_id` | `varchar(64)` | NULL | Required when timed; NULL when all-day / Project |
| `location_type` | `varchar(32)` | NOT NULL | `Physical` \| `Online` \| `Hybrid` \| `Unspecified` |
| `location_text` | `varchar(500)` | NULL | Per location-type field rules |
| `online_meeting_url` | `varchar(2000)` | NULL | Per location-type field rules |
| `status` | `varchar(32)` | NOT NULL | `Scheduled` \| `Cancelled` \| `Archived` |
| `created_by_employee_id` | `uuid` | NOT NULL | FK → `employees(id)` |
| `cancelled_by_employee_id` | `uuid` | NULL | Paired with `cancelled_at` |
| `cancelled_at` | `timestamptz` | NULL | Paired with `cancelled_by_employee_id` |
| `archived_by_employee_id` | `uuid` | NULL | Paired with `archived_at` |
| `archived_at` | `timestamptz` | NULL | Paired with `archived_by_employee_id` |
| `created_at` | `timestamptz` | NOT NULL | UTC |
| `updated_at` | `timestamptz` | NOT NULL | UTC |
| `row_version` | `uuid` | NOT NULL | Optimistic concurrency token |

Events department seed UUID used by EventDate CHECK: `10000000-0000-0000-0000-000000000003`.

### `calendar_entry_participants`

| Column | PostgreSQL type | Null | Max / rule |
|---|---|---|---|
| `id` | `uuid` | NOT NULL | Primary key |
| `calendar_entry_id` | `uuid` | NOT NULL | FK → `calendar_entries(id)` |
| `employee_id` | `uuid` | NOT NULL | FK → `employees(id)` |
| `participant_role` | `varchar(32)` | NOT NULL | `Organizer` \| `Attendee` |
| `added_by_employee_id` | `uuid` | NOT NULL | FK → `employees(id)` |
| `added_at` | `timestamptz` | NOT NULL | UTC |
| `removed_at` | `timestamptz` | NULL | Soft-remove only; history retained |

### `calendar_external_participants`

| Column | PostgreSQL type | Null | Max / rule |
|---|---|---|---|
| `id` | `uuid` | NOT NULL | Primary key |
| `calendar_entry_id` | `uuid` | NOT NULL | FK → `calendar_entries(id)` |
| `display_name` | `varchar(200)` | NOT NULL | Canonical trim; length 1–200 |
| `organization_name` | `varchar(200)` | NULL | Canonical trim when present; length 1–200 |
| `email` | `varchar(320)` | NULL | CHECK enforces trim, length 1–320, and `email = lower(email)` only; full syntax is application-owned |
| `created_at` | `timestamptz` | NOT NULL | UTC |
| `removed_at` | `timestamptz` | NULL | Soft-remove only; history retained |

## Project forced shape

`Project` is only a Calendar date-range entry — **not** a project-management feature or separate `projects` table:

- Exactly one scope: `Department` (required `department_id`) or `CompanyWide` (`department_id` null).
- Always `is_all_day = true`; inclusive `start_date` / `end_date`; equality means one day.
- `starts_at`, `ends_at`, and `time_zone_id` are null.
- `location_type = Unspecified`; `location_text`, `online_meeting_url`, and `client_name_snapshot` are null.
- No internal or external participant rows; participant properties forbidden even when empty arrays.
- No project status, budgets, members, files, tasks, progress tracking, or multi-department association.

## Hard-delete / soft-remove

- Soft lifecycle and soft-remove only on application paths — never physical deletion of Calendar business rows.
- Entry removal uses **status transitions** (cancel / archive); participant removal uses **`removed_at`**.
- Central `InternalSystemDbContext` must reject tracked `EntityState.Deleted` for `CalendarEntry`, `CalendarEntryParticipant`, and `CalendarExternalParticipant` (or retain a global delete guard that covers them).
- Services must **never** call `DbSet.Remove` / `RemoveRange` for these aggregates.
- Every Calendar FK uses **ON DELETE RESTRICT**.

## Cross-module FK placement

Calendar Domain stores foreign employee/department identifiers as scalar UUIDs and must not create unauthorized module cycles. Cross-module FKs from Calendar tables to `employees` and `departments` are configured in **central Persistence** after contributors register entities. Central Persistence remains the only writable persistence assembly and migrations assembly.

## Links

- Named constraints and indexes: [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md) § Calendar (**Accepted / owner-ratified**; implemented)
- Behavior and ratification: [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)

Migration `20260909194410_AddCalendarEntries` is **implemented** under Accepted D-009.

---

# Meeting Details physical model (Accepted / owner-ratified; implemented)

Status: **Accepted / owner-ratified** via [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). Meeting Details backend is **implemented** (module under `src/Modules/MeetingDetails`, migration `20260910165614_AddMeetingDetails`). Inventory: **5 / 5 / 1 / 1 / 1**. **Revision-history limitation (MD-16):** updating summary/notes overwrites live values; Shared Audit does not store raw text; V1 cannot reconstruct earlier summary/note versions.

## Sole write owner and access

| Item | Rule |
|---|---|
| Tables | `internal.meeting_details`, `internal.meeting_discussion_points`, `internal.meeting_decisions`, `internal.meeting_action_items` |
| Sole write owner | **Meeting Details** |
| Calendar | Owns parent entries; Meeting Details must not write Calendar tables or duplicate Calendar fields |
| Parent-access contract | `ICalendarMeetingDetailsParentAccess` in Calendar.Application; central Persistence implements it |
| Cross-module FKs | Central `CrossModuleRelationshipConfiguration`: details→calendar entry, recorded-by→employee, action owner→employee (all Restrict) |
| Same-module FKs | Meeting Details contributor: children→`meeting_details` |
| `recorded_by_employee_id` | Set once from authenticated POST actor; immutable thereafter; not a JSON input |
| Shared Audit outcomes (action contracts) | `MeetingDetailsCreated`/`MeetingDetailsUpdated` → `Succeeded`; `MeetingDetailsManageDenied` → `Denied` (not generic DB CHECKs) |

## Columns (summary)

Exact column types, nullability, CHECKs, indexes, soft-removal, API, locking, and audit are defined in [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). Migration `20260910165614_AddMeetingDetails` is **implemented**; do not modify migrations 1–4.

---

# Vendor Directory physical model (Accepted / owner-ratified; implemented)

Status: **Accepted / owner-ratified** via [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md). The backend is **implemented** under `src/Modules/VendorDirectory` (migration `20260918202831_AddVendorDirectory`). Inventory: **6 / 6 / 1 / 1 / 1**.

## Sole write owner and physical tables

Vendor Directory solely owns `internal.vendors`, `internal.vendor_contacts`, `internal.vendor_service_offerings`, and `internal.vendor_links`. Central Persistence owns command/query implementations, Shared Audit validation, migrations, and the two cross-module employee FKs. Its EF mappings live in the mapping-only `VendorDirectory.Persistence` project (D-016, accepted).

`vendors` stores `display_name` (255), `category` (128), `description` (4000), `address` (1000), `internal_notes` (4000), `status` (`Active` or `Inactive`), creation/update/archive attribution, and UUID `row_version`. Archive metadata is independent from business status and is pair-constrained.

Child limits are: contact `full_name`/`job_title` 255, email 320, phone 64; offering `service_name` 255 and description 4000; link type 64 and HTTPS URL 2048. Children use nullable `removed_at`; PUT omission soft-removes active children. Maximum active rows are 100 per child type. Vendors and children are never hard-deleted through application behavior.

Exact columns, constraints, indexes, FKs, lifecycle, API, authorization, concurrency, and minimized Shared Audit contracts are governed by D-012.

---

# Task Management physical model (Accepted / owner-ratified; implemented)

Status: **Accepted / owner-ratified** via [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md). Backend is **implemented** (migration `20260920005925_AddTaskManagement`). Inventory **7 / 7 / 1 / 1 / 1**.

## Sole write owner and physical tables

Task Management solely owns `internal.tasks`, `internal.task_assignments`, and `internal.task_assignment_status_history`. Central Persistence owns command/query implementations, Shared Audit validation, migrations, and cross-module employee/department foreign keys. Its EF mappings live in the mapping-only `TaskManagement.Persistence` project (D-016, accepted). Module root: `src/Modules/TaskManagement` (Api, Application, Domain, Infrastructure, Persistence).

`tasks` stores required `title` (255), optional `description` (4000), `priority`, `deadline_at` (`timestamptz`), required IANA `time_zone_id` (128), creation/update/cancel/archive attribution (paired cancel and archive actors), and UUID `row_version`. Derived workflow/timeline statuses are not persisted.

`task_assignments` stores independent assignment lifecycles with nullable `assignee_department_id_snapshot` (immutable historical context when present; NULL for legitimate no-department assignees), UUID `row_version`, rejection/withdrawal/replacement metadata, and a partial unique unresolved-assignee index.

`task_assignment_status_history` is append-only with UUID `operation_id` idempotency and UUID `version_before` / `version_after` tokens (no numeric increments).

Exact columns, constraints, indexes, FKs, lifecycle, API, authorization, concurrency, and minimized Shared Audit contracts are governed by D-013.

---

# Files Repository and File Storage physical model (Accepted / owner-ratified; backend implemented)

Status: **Accepted / owner-ratified** via [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md). Backend is **implemented** (migration `20260920151313_AddFilesRepository`). Automated validation complete. Manual acceptance pending. Inventory **8 / 8 / 1 / 1 / 1**.

## Sole write owners and physical tables

- **File Storage foundation** solely owns `internal.stored_file_objects` (private object metadata; no file bytes in PostgreSQL).
- **Files Repository** solely owns `internal.repository_files`, `internal.repository_file_versions`, and `internal.repository_file_access_audit_events`.
- Central Persistence owns command/query implementations (when implemented), Shared Audit validation, migrations, and cross-module employee / stored-object FKs.
- Module root (to implement): `src/Modules/FilesRepository` (Api, Application, Domain, Infrastructure). File Storage foundation ownership is ratified; its concrete module is **not** implemented by the documentation phase.

`repository_files` stores company-wide logical files with immutable `owner_employee_id`, display/description metadata, paired archive attribution, UUID `row_version`, and a composite current-version FK to a version of the same logical file. V1 has **no** per-file visibility columns.

`repository_file_versions` are immutable, uniquely numbered per file, and each references exactly one stored object (`stored_file_object_id` UNIQUE). `repository_file_access_audit_events` are append-only download outcomes.

Exact columns, constraints, indexes, FKs, lifecycle, API, authorization, storage providers, allow-list, scanning, concurrency, Shared Audit, and access-audit contracts are governed by D-014.

---

# Reports and Private Notes physical model (Accepted / implemented)

Status: **Accepted / owner-directed** via [D-047](decisions/D-047-REPORTS-AND-PRIVATE-NOTES.md); migration `20261002025953_AddReportsAndPrivateNotes`.

- `internal.reports`: UUID PK/author, normalized title/body, status, submission number, lifecycle timestamps, UUID row version.
- `internal.report_recipients`: immutable submission assignment plus mutable one-time decision/comment/review timestamp; one reviewer per report submission.
- `internal.report_attachments`: report/stored-object/uploader references, original filename and upload timestamp; stored object is unique.
- `internal.personal_notes`: UUID PK/owner, normalized title/body, created/updated/archive timestamps and UUID row version.

Reports owns the first three tables; Notes owns `personal_notes`; File Storage owns referenced `stored_file_objects`. Central Persistence owns cross-module employee/stored-object FKs. Exact columns and behavior are in D-047 and [REPORTS_AND_PRIVATE_NOTES.md](REPORTS_AND_PRIVATE_NOTES.md).
