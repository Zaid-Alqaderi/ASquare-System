# D-013 — Task Management Physical and Behavior

- Status: **Accepted / owner-ratified** (backend **implemented**; automated validation complete; manual acceptance pending)
- Date: 2026-09-20
- Owner: Task Management
- Related: [D-002](D-002-ROLE-AND-COMMITTEE-SEPARATION.md), [D-004](D-004-INDEPENDENT-TASK-ASSIGNMENTS.md), [D-006](D-006-CEO-AUTHORITY-AND-PRIVACY.md), [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-012](D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md)

## Status and authority

This record is **Accepted / owner-ratified** and governs Task Management V1 product behavior, schema, authorization, privacy, audit, lifecycle, API, ownership, and migration ordering. Conflicting older Task Management wording in Wave-4 requirements, the logical canonical model, RBAC summaries, donor branch `origin/Omar`, or coordination notes is superseded by this record per the documentation authority order.

- Module root: `src/Modules/TaskManagement`
- Migration: `20260920005925_AddTaskManagement` (seventh after `20260918202831_AddVendorDirectory`)
- Inventory: **7 / 7 / 1 / 1 / 1**
- Donor attribution reference (not merged wholesale): commit `200ad37d18a6ea3627914ad1daa55482875ad130`, Omar Abualrub `<oabualrub77@gmail.com>`

| **Migration gate:** Migrations 1–6, their designers, and their migration bodies remain byte-for-byte unchanged. The model snapshot updates only through additive EF generation of migration 7. |
|---|

---

## TM-1 — Module and persistence boundaries

Task Management has exactly four module projects:

1. `A.Square.InternalSystem.TaskManagement.Api`
2. `A.Square.InternalSystem.TaskManagement.Application`
3. `A.Square.InternalSystem.TaskManagement.Domain`
4. `A.Square.InternalSystem.TaskManagement.Infrastructure`

There was originally no fifth Task Management Persistence project. **Amended by [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md) (Accepted / owner-ratified):** the module has a mapping-only `A.Square.InternalSystem.TaskManagement.Persistence` project that holds the EF mapping; no other decision in this record changes. Namespaces use `A.Square.InternalSystem.TaskManagement...` and do not contain `.Modules.`.

The Infrastructure project is configuration-only and contributes Task-owned EF mappings through `IInternalModelConfigurationContributor`. Central `A.Square.InternalSystem.Persistence` remains the sole writable persistence and migrations assembly and owns:

- Task Management query and command service implementations (or equivalent central Persistence adapters consistent with Vendor Directory)
- Task Management Shared Audit snapshot validation
- Cross-module foreign keys to `employees` and `departments`

Task Management Domain stores employee and department identifiers as scalar UUIDs and does not reference Organization Domain.

Request identity uses the current `IExternalRequestIdentityAccessor` and `ICurrentEmployeeContextResolver` / Development Identity seam. Per-module identity-handoff interfaces from the donor branch are rejected.

No frontend changes are authorized by this packet.

---

## TM-2 — Authorization

Every operation requires an authenticated, linked, **active** employee. Authorization uses trusted database relationships and stored resource context. It never trusts client-supplied role, department, committee, or scope claims. Administration Committee membership alone grants **no** Task Management authority and must never be inferred from the `Administration` role.

### Visibility predicate

An active caller may see a task when any one is true:

1. Caller has the active `CEO` role, or
2. Caller has an active global `Administration` role assignment, or
3. Caller has at least one assignment row on the task (current or historical, any status), or
4. Caller has an active `HeadOfDepartment` role whose `ScopeDepartmentId` is currently in the caller's Head scope **and** the task has at least one assignment whose **non-null** `assignee_department_id_snapshot` equals that scoped department.

Head scope means departments present on the caller's **active** `HeadOfDepartment` role assignments. Historical Head scope does not grant visibility. Department visibility uses the assignment's **stored snapshot**, not the assignee's later department. A **null** snapshot grants no department-based visibility to any Head. Personal assignment visibility (limb 3) still applies when the Head is personally assigned, regardless of snapshot nullability.

### Create

An active caller may create a task when:

- Caller is CEO or global Administration, or
- Caller is a Head and **every** initial assignee is an active employee whose **current active department** belongs to the Head's active Head scope.

Create requires at least one distinct active assignee. Every assignee must be an active employee.

- CEO and global Administration may assign **any** active employee, including an employee with no active department.
- A Head may assign only an active employee who currently has an active department inside the Head's active Head scope. An employee without an active department cannot be assigned by a Head.
- Administration Committee membership alone grants no create or assignment authority.

On each assignment row, store `assignee_department_id_snapshot` as the assignee's current active department id when one exists; store **NULL** when the assignee legitimately has no active department. The snapshot is immutable for that assignment row; later department changes do not rewrite it.

| **Nullable snapshot note:** `assignee_department_id_snapshot` is nullable so Task Management preserves support for legitimate no-department employees (including global Administration-role employees) while retaining historical department context when an active department exists at assignment time. This does **not** narrow CEO/global Administration assignment eligibility. |
|---|

### Manage (update, replace, withdraw, archive, restore)

An active caller may manage when:

- Caller is CEO or global Administration, or
- Caller is a Head and **every** assignment on the task (including historical rows) has a **non-null** `assignee_department_id_snapshot` contained in the Head's active Head scope.

If any assignment snapshot is **null**, a Head cannot manage that task. CEO and global Administration can still manage it. A Head may view a cross-department task that touches the Head's scope but **cannot** manage it.

### Assignment workflow transitions

Only the assignment's `assignee_employee_id` may `accept`, `reject`, `start`, or `complete` that assignment.

### Cancel

Only the original `created_by_employee_id` or an active CEO may cancel. Global Administration may cancel only when that administrator is the original creator.

Cancel authority is **action-specific**: the original creator may cancel even when ordinary list/GET visibility would otherwise hide the task after later role or membership changes. Cancel evaluation therefore checks creator/CEO authority before applying the ordinary visibility 404 rule.

### HTTP and audit behavior

| Situation | Result |
|---|---|
| Unauthenticated | **401** |
| Authenticated but unlinked/inactive | **403** |
| List | Always evaluated under the visibility predicate; returns the caller's visible page (may be empty **200**). List never expands authorization. |
| Per-ID GET or mutation where caller has neither visibility nor action-specific cancel authority | Indistinguishable empty **404**; **no** denial audit |
| Visible actor lacks mutation authority | **403** plus one privacy-safe denial audit |
| Creator/CEO cancel of a task the actor cannot ordinarily see | Authorized cancel path (not 404); success audit on commit |
| Syntactically valid stale `rowVersion` | **409**; no partial write; **no** success or denial audit |
| Validation / body-parse failure after authorization | **400**; no denial audit |
| Invalid transition (domain) | **422**; no denial audit |

Authorization and visibility are evaluated before result payloads can disclose a task identifier, existence, count, or content. Strict JSON body parsing and field validation for mutations occur only after the caller is authorized for that action (or after action-specific cancel authority is established), so parse errors cannot distinguish hidden resources.

---

## TM-3 — API

Route group: `/api/v1/tasks` (minimal APIs; no MVC Controllers).

| Method | Route | Behavior |
|---|---|---|
| `GET` | `/api/v1/tasks` | Paginated visible list |
| `GET` | `/api/v1/tasks/{taskId}` | Visible task detail |
| `POST` | `/api/v1/tasks` | Create task with initial assignments |
| `PATCH` | `/api/v1/tasks/{taskId}` | Update shared task fields |
| `POST` | `/api/v1/tasks/{taskId}/cancel` | Cancel whole task |
| `POST` | `/api/v1/tasks/{taskId}/archive` | Archive terminal task |
| `POST` | `/api/v1/tasks/{taskId}/restore` | Restore archive metadata |
| `POST` | `/api/v1/tasks/{taskId}/assignments/{assignmentId}/accept` | Assignee accept |
| `POST` | `/api/v1/tasks/{taskId}/assignments/{assignmentId}/reject` | Assignee reject |
| `POST` | `/api/v1/tasks/{taskId}/assignments/{assignmentId}/start` | Assignee start |
| `POST` | `/api/v1/tasks/{taskId}/assignments/{assignmentId}/complete` | Assignee complete |
| `POST` | `/api/v1/tasks/{taskId}/assignments/{assignmentId}/replace` | Manager replace |
| `POST` | `/api/v1/tasks/{taskId}/assignments/{assignmentId}/withdraw` | Manager withdraw |

No hard-delete endpoint exists in V1. No independent child collection routes exist.

Headers:

- `X-Correlation-Id`: optional UUID; server generates one when absent
- `X-Operation-Id`: required non-empty UUID for accept/reject/start/complete/replace/withdraw

### List query contract

`GET /api/v1/tasks` supports:

| Parameter | Default / limit | Rule |
|---|---|---|
| `page` | default `1` | Integer ≥ 1; invalid → **400** |
| `pageSize` | default `50`, maximum `100` | Integer 1–100; invalid → **400** |
| `includeArchived` | default `false` | Any active employee may request `true`; visibility predicate still applies and never expands |
| `priority` | optional | Exact enum; invalid → **400** |
| `timelineStatus` | optional | Exact derived enum; invalid → **400** |
| `assignmentStatus` | optional | Matches when **at least one** assignment has the status; invalid → **400** |
| `assigneeEmployeeId` | optional | UUID; matches preserved assignments including historical, regardless of snapshot nullability; invalid → **400** |
| `departmentId` | optional | UUID; matches only **non-null** `assignee_department_id_snapshot` values; tasks whose relevant assignments have null snapshots do not match; invalid → **400** |
| `deadlineFrom` | optional | Inclusive RFC 3339 offset-aware instant; invalid → **400** |
| `deadlineTo` | optional | Inclusive RFC 3339 offset-aware instant; invalid → **400** |

Additional list rules:

- Filters never expand authorization visibility; they only narrow the already-visible set.
- If both `deadlineFrom` and `deadlineTo` are supplied, require `deadlineFrom <= deadlineTo`; otherwise **400**.
- Deterministic order: `deadline_at` ascending, then task `id` ascending.
- Response envelope (Vendor Directory-consistent): `items`, `page`, `pageSize`, `totalCount`.

### Mutation bodies

Strict JSON allowlists (unknown properties rejected). Concurrency token field name: `rowVersion` (UUID string). Reject requests omit unknown fields and require `reason`. Replace requires `newAssigneeEmployeeId`.

---

## TM-4 — Lifecycle and derived status

### Assignment statuses

Exact stored values:

`PendingAcceptance`, `Accepted`, `InProgress`, `Completed`, `Rejected`, `Withdrawn`, `Replaced`

### Allowed transitions

| From | To | Actor | Notes |
|---|---|---|---|
| `PendingAcceptance` | `Accepted` | Assignee | Sets `accepted_at` |
| `PendingAcceptance` | `Rejected` | Assignee | Requires nonempty reason; sets `rejected_at` / `rejection_reason` |
| `Accepted` | `InProgress` | Assignee | Sets `started_at` |
| `InProgress` | `Completed` | Assignee | Sets `completed_at`; **no reopen** in V1 |
| Non-terminal | `Withdrawn` | Manager (manage authority) | Forbidden when this is the final unresolved assignment |
| Non-terminal | `Replaced` | Manager (manage authority) | Atomically inserts replacement assignment; may replace the final unresolved assignment |

Non-terminal means status is not `Completed`, `Withdrawn`, or `Replaced`.

Unresolved (blocks duplicate assignee uniqueness and “final withdraw” rule): `PendingAcceptance`, `Accepted`, `InProgress`, `Rejected`.

Active for overall completion derivation (donor-compatible): status is not `Withdrawn` and not `Replaced`.

### Derived task workflow status (not persisted)

Computed at read time:

1. `Cancelled` if `cancelled_at` is set
2. Else `Completed` if every active assignment is `Completed`
3. Else `Rejected` if any active assignment is `Rejected`
4. Else `InProgress` if any active assignment is `InProgress`
5. Else `Accepted` if any active assignment is `Accepted`
6. Else `PendingAcceptance`

A task cannot be treated as completed while an unresolved `Rejected` assignment remains.

### Derived timeline status (not persisted)

Per assignment and overall:

| Condition | Timeline status |
|---|---|
| Incomplete before deadline | `OnTrack` |
| Incomplete after deadline | `Overdue` |
| Completed on or before deadline | `CompletedOnTime` |
| Completed after deadline | `CompletedLate` |

Overall `CompletedOnTime` only when every active assignment completed and every `completed_at <= deadline_at`. Timeline values are never user-selected or stored as authoritative columns.

### Task cancel / archive / restore

- Cancel sets paired cancellation metadata; does not hard-delete assignments or history; does not cascade status changes onto assignments.
- A task whose active assignments are all `Completed` cannot be cancelled.
- Repeating cancel when the task is already cancelled and the client supplies the **current** `rowVersion` is an idempotent **200** no-op: no `row_version` rotation, no `updated_at` or cancellation-metadata change, no history row, no audit event. A stale token that is not an idempotent retry remains **409** under normal concurrency rules.
- Archive is allowed only when the task is **Cancelled** or **fully Completed** (derived workflow `Completed`).
- Archive and restore require manage authority.
- Restore clears archive metadata (`archived_at`, `archived_by_employee_id`) and returns the task to the same terminal Cancelled or Completed state; it does **not** reopen assignments.
- Repeating archive when already archived, or restore when not archived, is an idempotent **200** no-op: no `row_version` rotation, no timestamp change, no history row, no audit event.
- Archived tasks are excluded from default lists; `includeArchived=true` may return them subject to the same visibility predicate.
- Archived tasks cannot be updated, cancelled, or transitioned until restored (except idempotent archive no-op and authorized restore).

### Replace and withdraw integrity

- Withdraw of the final unresolved assignment is **forbidden** (**422**).
- Replace of the final unresolved assignment is **allowed** and must insert the replacement assignment in the same transaction before/as the prior row becomes `Replaced`, so the task never lacks an assignment row and never lacks an unresolved-or-terminal continuity violation of “no empty assignment set”.
- Replacement assignee must differ, must be active, must not already hold an unresolved assignment on the task, and must satisfy the same assignment-eligibility rules as create (CEO/global Administration: any active employee; Head: active employee currently in Head scope, which implies a non-null current department). The replacement row stores a nullable department snapshot under the same immutable snapshot rules as create.
- `replacement_assignment_id` must reference the new row and must not equal the replaced row's own id.

---

## TM-5 — Deadlines, time zones, and text normalization

### Deadline

- `deadlineAt` is required.
- Must be an offset-aware RFC 3339 instant; offset-less values are rejected (**400**).
- Normalize to UTC for storage without host-local conversion and without shifting by `timeZoneId`.
- Past deadlines are allowed (overdue and imported tasks).

### Time zone

- `timeZoneId` is required.
- Must be a valid IANA identifier (application-validated).
- Max length **128** after normalization.
- Display/context metadata only; it must not alter the stored UTC instant.

### Title and description

| Field | Required | Max length | Normalization |
|---|---|---|---|
| `title` | Yes | 255 | Trim ASCII/Unicode whitespace edges; reject empty; reject any `char.IsControl` |
| `description` | No | 4000 | Null when omitted/blank after trim; otherwise same trim/control rules as title |

| **Deliberate deviation from donor/Wave-4:** Description is optional. Donor required nonempty description and checked `length(description) > 0`. |
|---|

### Rejection reason

- Required on reject transition.
- Max length **4000**.
- Same trim/control normalization as description text.
- Stored only on the assignment / history reason fields; **never** copied into Shared Audit snapshots.

### Priority

Exact stored strings: `Low`, `Normal`, `High`, `Urgent`.

---

## TM-6 — Concurrency and idempotency

- `tasks.row_version` and `task_assignments.row_version` are UUID concurrency tokens.
- Clients supply the expected token; stale tokens yield **409**.
- Successful task-level mutations (`update`, `cancel`, non-noop `archive`, non-noop `restore`) rotate **only** `tasks.row_version`.
- Successful assignment transitions rotate **only** the affected assignment's `row_version`. Replace rotates the replaced assignment's token and assigns a new UUID token to the inserted replacement.
- Idempotent archive/restore no-ops do not rotate tokens.
- `task_assignment_status_history.version_before` / `version_after` store the exact UUID tokens before and after the transition. Numeric increment semantics are forbidden.

### `operation_id` behavior

For accept/reject/start/complete/replace/withdraw:

1. Missing/empty `X-Operation-Id` → **400**.
2. Existing history row for the same `(task_assignment_id, operation_id)` whose `new_status` equals the requested transition → idempotent success: return current task snapshot; **no** duplicate history, **no** token rotation, **no** audit event.
3. Existing history row for the same `(task_assignment_id, operation_id)` whose `new_status` differs from the requested transition → **409**; no write; no audit.
4. Otherwise perform the transition in one transaction with history + Shared Audit success event.

---

## TM-7 — Physical schema

Schema: `internal`. Sole write owner: Task Management.

Derived workflow/timeline statuses are **not** persisted.

### `internal.tasks`

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `title` | `varchar(255)` | NO | Nonempty after trim |
| `description` | `varchar(4000)` | YES | Optional; nonempty when present |
| `priority` | `varchar(16)` | NO | `Low` / `Normal` / `High` / `Urgent` |
| `deadline_at` | `timestamptz` | NO | UTC instant |
| `time_zone_id` | `varchar(128)` | NO | Nonempty; IANA (app-validated) |
| `created_by_employee_id` | `uuid` | NO | FK → `employees.id`, Restrict |
| `created_at` | `timestamptz` | NO | UTC |
| `updated_at` | `timestamptz` | NO | `updated_at >= created_at` |
| `cancelled_at` | `timestamptz` | YES | Paired with cancel actor |
| `cancelled_by_employee_id` | `uuid` | YES | FK → `employees.id`, Restrict; paired with cancel time |
| `archived_at` | `timestamptz` | YES | Paired with archive actor |
| `archived_by_employee_id` | `uuid` | YES | FK → `employees.id`, Restrict; paired with archive time |
| `row_version` | `uuid` | NO | Optimistic-concurrency token |

### `internal.task_assignments`

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `task_id` | `uuid` | NO | FK → `tasks.id`, Restrict |
| `assignee_employee_id` | `uuid` | NO | FK → `employees.id`, Restrict |
| `assignee_department_id_snapshot` | `uuid` | YES | Nullable immutable historical snapshot; when non-null, FK → `departments.id`, Restrict |
| `status` | `varchar(24)` | NO | Assignment status enum strings |
| `assigned_by_employee_id` | `uuid` | NO | FK → `employees.id`, Restrict |
| `assigned_at` | `timestamptz` | NO | UTC |
| `accepted_at` | `timestamptz` | YES | Required coherence when Accepted+ |
| `started_at` | `timestamptz` | YES | Required coherence when InProgress+ |
| `completed_at` | `timestamptz` | YES | Required when Completed |
| `rejected_at` | `timestamptz` | YES | Required when Rejected |
| `rejection_reason` | `varchar(4000)` | YES | Required nonempty when Rejected |
| `withdrawn_at` | `timestamptz` | YES | Required when Withdrawn |
| `withdrawn_by_employee_id` | `uuid` | YES | FK → `employees.id`, Restrict; required when Withdrawn |
| `replacement_assignment_id` | `uuid` | YES | Self-FK → `task_assignments.id`, Restrict; required when Replaced; not self |
| `row_version` | `uuid` | NO | Optimistic-concurrency token |

### `internal.task_assignment_status_history`

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `task_assignment_id` | `uuid` | NO | FK → `task_assignments.id`, Restrict |
| `previous_status` | `varchar(24)` | NO | Status enum |
| `new_status` | `varchar(24)` | NO | Status enum; ≠ previous |
| `changed_by_employee_id` | `uuid` | NO | FK → `employees.id`, Restrict |
| `reason` | `varchar(4000)` | YES | Required nonempty when `new_status = 'Rejected'` |
| `operation_id` | `uuid` | NO | Idempotency key |
| `version_before` | `uuid` | NO | Exact prior assignment `row_version` |
| `version_after` | `uuid` | NO | Exact new assignment `row_version`; ≠ before |
| `changed_at` | `timestamptz` | NO | UTC |

History is append-only. Application SaveChanges must reject Modified/Deleted history entries. Prefer a database trigger or equivalent guard consistent with other append-only internal tables if implemented during migration work; behavior remains mandatory even if enforced only in the central DbContext guard initially.

Every task must retain at least one assignment row for its lifetime (no hard delete of assignments). Create inserts one or more assignments in the same transaction as the task.

---

## TM-8 — Exact constraints, indexes, and foreign keys

### Primary keys

- `pk_tasks`
- `pk_task_assignments`
- `pk_task_assignment_status_history`

### CHECK constraints

| Name | Rule |
|---|---|
| `ck_tasks_title_nonempty` | `length(btrim(title)) > 0` |
| `ck_tasks_description_nonempty_when_present` | `description IS NULL OR length(btrim(description)) > 0` |
| `ck_tasks_priority` | `priority IN ('Low', 'Normal', 'High', 'Urgent')` |
| `ck_tasks_time_zone_id_nonempty` | `length(btrim(time_zone_id)) > 0` |
| `ck_tasks_cancel_pair` | `(cancelled_at IS NULL AND cancelled_by_employee_id IS NULL) OR (cancelled_at IS NOT NULL AND cancelled_by_employee_id IS NOT NULL)` |
| `ck_tasks_archive_pair` | `(archived_at IS NULL AND archived_by_employee_id IS NULL) OR (archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)` |
| `ck_tasks_timestamp_chronology` | `updated_at >= created_at AND (cancelled_at IS NULL OR cancelled_at >= created_at) AND (archived_at IS NULL OR archived_at >= created_at) AND (archived_at IS NULL OR updated_at >= archived_at)` |
| `ck_task_assignments_status` | `status IN ('PendingAcceptance', 'Accepted', 'InProgress', 'Completed', 'Rejected', 'Withdrawn', 'Replaced')` |
| `ck_task_assignments_rejection` | `status <> 'Rejected' OR (rejected_at IS NOT NULL AND length(btrim(coalesce(rejection_reason, ''))) > 0)` |
| `ck_task_assignments_withdrawal` | `status <> 'Withdrawn' OR (withdrawn_at IS NOT NULL AND withdrawn_by_employee_id IS NOT NULL)` |
| `ck_task_assignments_replacement` | `status <> 'Replaced' OR (replacement_assignment_id IS NOT NULL AND replacement_assignment_id <> id)` |
| `ck_task_assignments_completed` | `status <> 'Completed' OR completed_at IS NOT NULL` |
| `ck_task_assignment_status_history_transition` | `previous_status <> new_status AND version_before <> version_after` |
| `ck_task_assignment_status_history_rejection_reason` | `new_status <> 'Rejected' OR length(btrim(coalesce(reason, ''))) > 0` |

Application-owned coherence (not all expressible as single-row CHECKs): accepted/started timestamp progression; archive only when Cancelled or fully Completed; withdraw-not-last-unresolved; Head assignees must have a current active department in Head scope (CEO/global Administration may assign no-department employees with NULL snapshot); IANA `time_zone_id` validity; no empty assignment set across the task lifetime. No CHECK forces `assignee_department_id_snapshot` to be non-null.

### Unique and supporting indexes

| Name | Definition |
|---|---|
| `ux_task_assignments_unresolved_assignee` | UNIQUE (`task_id`, `assignee_employee_id`) WHERE `status IN ('PendingAcceptance', 'Accepted', 'InProgress', 'Rejected')` |
| `ux_task_assignment_status_history_operation` | UNIQUE (`task_assignment_id`, `operation_id`) |
| `ix_tasks_deadline_at` | (`deadline_at`) |
| `ix_tasks_archived_at_updated_at` | (`archived_at`, `updated_at`) |
| `ix_tasks_created_by_archived_at` | (`created_by_employee_id`, `archived_at`) |
| `ix_tasks_archived_by_employee_id` | (`archived_by_employee_id`) — EF FK supporting index |
| `ix_tasks_cancelled_by_employee_id` | (`cancelled_by_employee_id`) — EF FK supporting index |
| `ix_task_assignments_assignee_status` | (`assignee_employee_id`, `status`) |
| `ix_task_assignments_department_status` | (`assignee_department_id_snapshot`, `status`) — nullable snapshot column; PostgreSQL index entries omit NULL keys in the usual way; department filters match only non-null snapshots |
| `ix_task_assignments_task_status` | (`task_id`, `status`) |
| `ix_task_assignments_assigned_by_employee_id` | (`assigned_by_employee_id`) — EF FK supporting index |
| `ix_task_assignments_withdrawn_by_employee_id` | (`withdrawn_by_employee_id`) — EF FK supporting index |
| `ix_task_assignments_replacement_assignment_id` | (`replacement_assignment_id`) — EF FK supporting index |
| `ix_task_assignment_status_history_changed_at` | (`task_assignment_id`, `changed_at`) |
| `ix_task_assignment_status_history_changed_by_employee_id` | (`changed_by_employee_id`) — EF FK supporting index |

### Foreign keys

Every FK uses **ON DELETE RESTRICT / NO ACTION**. No cascade deletes of workforce or history.

| Name | From → To | Owner |
|---|---|---|
| `fk_tasks_created_by` | `tasks.created_by_employee_id` → `employees.id` | Central cross-module configuration |
| `fk_tasks_cancelled_by` | `tasks.cancelled_by_employee_id` → `employees.id` | Central cross-module configuration |
| `fk_tasks_archived_by` | `tasks.archived_by_employee_id` → `employees.id` | Central cross-module configuration |
| `fk_task_assignments_task` | `task_assignments.task_id` → `tasks.id` | Task Management contributor |
| `fk_task_assignments_assignee` | `task_assignments.assignee_employee_id` → `employees.id` | Central cross-module configuration |
| `fk_task_assignments_assigned_by` | `task_assignments.assigned_by_employee_id` → `employees.id` | Central cross-module configuration |
| `fk_task_assignments_withdrawn_by` | `task_assignments.withdrawn_by_employee_id` → `employees.id` | Central cross-module configuration |
| `fk_task_assignments_department_snapshot` | `task_assignments.assignee_department_id_snapshot` → `departments.id` (nullable FK; enforced when non-null) | Central cross-module configuration |
| `fk_task_assignments_replacement` | `task_assignments.replacement_assignment_id` → `task_assignments.id` | Task Management contributor |
| `fk_task_assignment_status_history_assignment` | `task_assignment_status_history.task_assignment_id` → `task_assignments.id` | Task Management contributor |
| `fk_task_assignment_status_history_changed_by` | `task_assignment_status_history.changed_by_employee_id` → `employees.id` | Central cross-module configuration |

---

## TM-9 — Shared Audit privacy

All Task Management audit events use:

- `module_code = TaskManagement`
- Snapshot schema version `1` for successful events with snapshots
- Denial events use null before/after snapshots and null schema version

### Success action codes

| Action | Typical resource |
|---|---|
| `TaskCreated` | task |
| `TaskUpdated` | task |
| `TaskCancelled` | task |
| `TaskArchived` | task |
| `TaskRestored` | task |
| `TaskAssignmentAccepted` | assignment |
| `TaskAssignmentRejected` | assignment |
| `TaskAssignmentStarted` | assignment |
| `TaskAssignmentCompleted` | assignment |
| `TaskAssignmentWithdrawn` | assignment |
| `TaskAssignmentReplaced` | assignment |

### Visible-denial action codes

| Action | When |
|---|---|
| `TaskCreateDenied` | Visible unauthorized create |
| `TaskManageDenied` | Visible unauthorized update/replace/withdraw/archive/restore |
| `TaskCancelDenied` | Visible unauthorized cancel |
| `TaskAssignmentTransitionDenied` | Visible unauthorized accept/reject/start/complete |

### Allowed snapshot fields

Resource IDs; employee and department IDs; priority/status codes; `deadline_at`; `time_zone_id`; booleans such as `has_description`; counts (for example assignee counts); sorted `changed_fields` names; archive/cancellation metadata; version/schema metadata.

### Forbidden snapshot content

Task title; task description; rejection reason text; human-readable employee names; emails; phone numbers; unrelated workforce profile data.

### No-audit outcomes

- Hidden indistinguishable **404** probes
- Validation failures
- Stale **409** concurrency conflicts
- Idempotent archive/restore no-ops
- Idempotent repeated cancel when already cancelled with the current `rowVersion`
- Idempotent repeated `operation_id` retries that perform no transition

Successful mutation and Shared Audit append commit in the same database transaction.

---

## TM-10 — Migration policy

Approved additive order:

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify)
2. `20260908212048_AddSharedAuditFoundation` (implemented; do not modify)
3. `20260908212823_AddEmployeeProfiles` (implemented; do not modify)
4. `20260909194410_AddCalendarEntries` (implemented; do not modify)
5. `20260910165614_AddMeetingDetails` (implemented; do not modify)
6. `20260918202831_AddVendorDirectory` (implemented; do not modify)
7. `20260920005925_AddTaskManagement` (implemented; do not modify migrations 1–6)

Inventory: **7 / 7 / 1 / 1 / 1**. No Meeting Details `linked_task_id` or unrelated schema is included.

---

## Owner decision inventory

| ID | Topic |
|---|---|
| TM-1 | Four-project module and central Persistence boundaries |
| TM-2 | Active-caller authority, Head OR personal visibility, disclosure, cancel exception |
| TM-3 | Route group, endpoints, list filters, pagination envelope |
| TM-4 | Assignment transitions, derived statuses, archive/restore terminal rules, idempotent repeat cancel |
| TM-5 | Deadlines, IANA time zones, text limits, optional description |
| TM-6 | UUID concurrency, operation_id idempotency and conflict |
| TM-7 | Three-table physical schema |
| TM-8 | Exact CHECK, PK, index (including EF FK supporting indexes), and FK names |
| TM-9 | Shared Audit actions and privacy-safe snapshots |
| TM-10 | Seventh migration `20260920005925_AddTaskManagement`; migrations 1–6 frozen |

**This record is Accepted / owner-ratified. Backend is implemented; automated validation complete; manual acceptance pending.**
