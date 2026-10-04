# D-010 — Meeting Details Physical and Behavior

- Status: **Accepted / owner-ratified**
- Date: 2026-09-10
- Owners: Meeting Details (dependent on Calendar)
- Related: [D-005](D-005-CALENDAR-AND-MEETING-VISIBILITY.md), [D-006](D-006-CEO-AUTHORITY-AND-PRIVACY.md), [D-009](D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)
- Amended by: [D-048](D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md), which grants active global Administration the same Calendar-derived Meeting Details authority as CEO.

## Status and authority

This record is **Accepted / owner-ratified**. Decisions **MD-1 through MD-27** govern Meeting Details V1 (product, schema, security, privacy, audit, lifecycle, and API). Conflicting older Meeting Details wording in Requirements, RBAC, Canonical, and feature coordination is superseded by this record per the documentation authority order.

- Profiles, Shared Audit, and Calendar backends are already **implemented**.
- Meeting Details backend is **implemented** under `src/Modules/MeetingDetails` with migration `20260910165614_AddMeetingDetails`.
- Inventory: **5 / 5 / 1 / 1 / 1**.

| **Migration gate:** Migration `20260910165614_AddMeetingDetails` (`AddMeetingDetails`) is generated and validated. Migrations 1–4 remain unchanged. Inventory: **5 / 5 / 1 / 1 / 1**. |
|---|

---

## MD-1 — Eligible parent types

Eligible Calendar `entry_type` values:

- `DepartmentMeeting`
- `ClientMeeting`
- `OnSiteMeeting`

Ineligible:

- `EventDate`
- `Project`

### Event / EventDate terminology

- **Event** is the human/product term for the Calendar entry type that is ineligible for Meeting Details.
- **`EventDate`** is the existing Calendar code, database, and API value.
- Meeting Details eligibility checks use **`EventDate`**.
- No Calendar type rename belongs in this Meeting Details increment.

Eligibility is based solely on the authoritative parent Calendar `entry_type` after parent visibility succeeds.

---

## MD-2 — Authorization matrix

View authority is always inherited from current authoritative Calendar parent visibility (production `WhereVisibleTo` semantics). Meeting Details does **not** store visibility or authorization state and never modifies Calendar-owned fields.

| Parent type | View details | Manage details |
|---|---|---|
| `DepartmentMeeting` | Anyone who may currently view the parent | **CEO**, active global **Administration**, or **any current active** `HeadOfDepartment` whose role scope department equals the parent entry's `department_id` |
| `ClientMeeting` | CEO, active global Administration, active Administration Committee member, or active internal participant (D-049) | **CEO**, active global **Administration**, or original creator **while** that creator remains an active Administration Committee member |
| `OnSiteMeeting` | Anyone who may currently view the parent | **CEO or active global Administration** |
| `EventDate` | Ineligible after visibility → HTTP 409 | N/A |
| `Project` | Ineligible after visibility → HTTP 409 | N/A |

### DepartmentMeeting manage (differs from Calendar entry manage)

- Creator status is **irrelevant** for Meeting Details manage.
- A former Head **loses** manage authority.
- A successor current active Head **gains** manage authority.
- Do **not** reuse `CalendarAuthorization.CanManage` for DepartmentMeeting details (Calendar manage remains creating-Head-while-still-Head).

### ClientMeeting

- ClientMeeting **view** authority is CEO, active global Administration, active Administration Committee, or an active internal participant under D-049 and the governing Calendar visibility matrix. Participant status alone never grants details-management authority.
- Internal participant status does **not** grant visibility.
- Loss of committee membership removes the creator’s view and manage authority. Creator manage authority while remaining an active committee member follows [D-009](D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) decision A; do **not** cite decision A as the original source of the CEO + committee **view** matrix.

### Action-item ownership

Assignment of `owner_employee_id` grants **no** Meeting Details or Calendar visibility.

---

## MD-3 / MD-26 — Calendar composition (no duplication)

Meeting Details must **not** store or duplicate:

- Meeting date/time, title, Calendar description, location, department, client fields, Calendar status, participants, or authorization state.

Compose approved parent metadata through the Calendar-owned read contract documented in **MD-20** (`ICalendarMeetingDetailsParentAccess`). Calendar.Application owns the interface; central Persistence implements it.

Every successful GET/POST/PATCH response **must** include a read-only `parent` object with exactly:

| Field | Timed (`isAllDay = false`) | All-day (`isAllDay = true`) |
|---|---|---|
| `title` | populated | populated |
| `entryType` | populated | populated |
| `status` | populated | populated |
| `isAllDay` | `false` | `true` |
| `startDate` | **null** | populated |
| `endDate` | **null** | populated |
| `startsAt` | populated | **null** |
| `endsAt` | populated | **null** |
| `timeZoneId` | populated | **null** |

Timed/all-day null behavior must match Calendar exactly.

The HTTP `parent` object must **not** include: Calendar description, client fields, department (`departmentId`), location or meeting link, participants, creator (`createdByEmployeeId`), role or committee information.

Employee response fields are ids only (`recordedByEmployeeId`, optional `ownerEmployeeId`). No names, emails, Profiles DTOs, roles, or departments.

---

## MD-4 — Lifecycle

- Meeting Details is **not** provisioned when a Calendar entry is created.
- Create and update are allowed **only** while the eligible parent status is `Scheduled`.
- Details remain **readable** whenever the parent remains visible, including when `Cancelled` or `Archived`.
- Details are **immutable** while the parent is `Cancelled` or `Archived`.
- Restoring a Calendar entry does **not** mutate details rows.
- If restore returns the parent to `Scheduled`, details become writable again under manage rules.
- No separate Completed status; scheduled time past/current/future is **not** an edit gate.
- No delete route.
- Parent-status conflict during a mutation → **409**.

---

## MD-5 / MD-18 — Responses and non-disclosure

| Situation | Response |
|---|---|
| Hidden or nonexistent parent | Identical empty **404**; no details query; no ManageDenied; no body parse |
| Visible ineligible (`EventDate` / `Project`) | **409** with fixed detail: `Parent calendar entry is not eligible for meeting details.` (no ManageDenied) |
| Visible manage denial (eligible parent) | **403** + exactly one `MeetingDetailsManageDenied` **before** body parse |
| Eligible parent, no details row, valid GET/PATCH | **404** |
| Duplicate POST when details exist | **409** |
| Malformed PATCH against visible/manageable/`Scheduled` parent | **400** **before** details existence lookup (processing order) |

---

## MD-6 — API routes

Exactly these routes (no others in V1):

- `GET /api/v1/calendar/{calendarEntryId}/details`
- `POST /api/v1/calendar/{calendarEntryId}/details`
- `PATCH /api/v1/calendar/{calendarEntryId}/details`

No independent list, search, lookup-by-details-id, child-resource, delete, attendance, attachment, or Task endpoint.

### Strict JSON (top-level)

- Property allowlists only; unknown, duplicate, or wrongly cased properties → **400**.
- Calendar-owned or Employment-owned properties rejected.
- POST body allowlist: `summary`, `additionalNotes`, `discussionPoints`, `decisions`, `actionItems` (individually optional; aggregate non-empty rule applies).
- `recordedByEmployeeId` is **not** accepted in POST or PATCH JSON.
- PATCH: body `rowVersion` required; at least one editable field present; scalar omitted → preserve; scalar `null` → clear; collection omitted → preserve; collection present → full active-collection replace; empty array clears that collection subject to non-empty aggregate rule.

### Nested child request allowlists (POST and every supplied PATCH replacement collection)

Ordinal, case-sensitive allowlists only. Array order is the only mutation ordering input.

| Child array | Allowed nested properties |
|---|---|
| `discussionPoints[]` | `content` only |
| `decisions[]` | `content` only |
| `actionItems[]` | `description`, `ownerEmployeeId`, `dueDate` |

Reject with **400** when a nested object contains any of:

- Unknown nested properties
- Duplicate nested properties
- Wrongly cased names
- `id`, `displayOrder`, `createdAt`, `removedAt`
- Calendar, Employment, role, participant, or audit fields

Clients do **not** submit child ids or `displayOrder` as mutation identifiers. Array position assigns contiguous zero-based `display_order`.

### PATCH `rowVersion` syntax and concurrency

- `rowVersion` is **required** in every PATCH body.
- It must be a JSON **string**, non-null, a well-formed UUID, and **must not** be the empty UUID `00000000-0000-0000-0000-000000000000`.
- Missing, null, non-string, malformed, or empty UUID → **400**.
- A syntactically valid but stale token → **409**.
- Concurrency is checked **before** no-op evaluation.
- Stale plus value-equivalent request → **409** (never treated as no-op).
- Matching-version value-equivalent request → **200**, unchanged `rowVersion`, **no** audit.
- Syntax validity is distinct from matching the current stored token.

---

## Exact response contract

Every successful response includes:

- `calendarEntryId`
- `id` (meeting details id)
- `summary`
- `additionalNotes`
- Active ordered `discussionPoints` (`id`, `content`, `displayOrder`)
- Active ordered `decisions` (`id`, `content`, `displayOrder`)
- Active ordered `actionItems` (`id`, `description`, `ownerEmployeeId`, `dueDate`, `displayOrder`)
- `recordedByEmployeeId`
- `createdAt`
- `updatedAt`
- `rowVersion`
- Mandatory `parent` (MD-26)

---

## MD-7 / MD-8 / MD-10 / MD-25 — Aggregate rules

- One Meeting Details aggregate per eligible Calendar entry.
- One concurrency token on `meeting_details` only; children have no independent concurrency tokens or mutation endpoints.
- After normalization, an entirely empty aggregate is invalid (**400**). At least one of: non-null summary, non-null additional notes, ≥1 active discussion point, ≥1 active decision, ≥1 active action item.
- Maximum **100** active rows per child collection; 101 → **400**.
- Non-null summary or additional notes must contain ≥1 Unicode scalar that is not Unicode whitespace (U+00A0-only → **400**). Optional summary/notes that are empty after the exact four-code-point edge trim (MD-9) normalize to null.

---

## Physical schema

Schema: `internal`. Sole write owner: Meeting Details module. Soft-removal on children. No Calendar field duplication.

### `internal.meeting_details`

| Column | Type | Null | Notes |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `calendar_entry_id` | `uuid` | NO | UNIQUE; cross-module FK → `calendar_entries.id` Restrict |
| `summary` | `varchar(4000)` | YES | |
| `additional_notes` | `varchar(4000)` | YES | |
| `recorded_by_employee_id` | `uuid` | NO | Cross-module FK → `employees.id` Restrict; set once on create from the authenticated POST actor; **immutable thereafter**; not accepted in POST/PATCH JSON; preserved if that employee later becomes inactive; returned only as `recordedByEmployeeId` (no employee display data) |
| `created_at` | `timestamptz` | NO | UTC |
| `updated_at` | `timestamptz` | NO | UTC; `updated_at >= created_at` |
| `row_version` | `uuid` | NO | Optimistic concurrency token |

### `internal.meeting_discussion_points` / `internal.meeting_decisions`

| Column | Type | Null |
|---|---|---|
| `id` | `uuid` | NO PK |
| `meeting_details_id` | `uuid` | NO; same-module FK Restrict |
| `content` | `varchar(2000)` | NO |
| `display_order` | `int` | NO |
| `created_at` | `timestamptz` | NO |
| `removed_at` | `timestamptz` | YES |

### `internal.meeting_action_items`

| Column | Type | Null |
|---|---|---|
| `id` | `uuid` | NO PK |
| `meeting_details_id` | `uuid` | NO; same-module FK Restrict |
| `description` | `varchar(2000)` | NO |
| `owner_employee_id` | `uuid` | YES; cross-module FK → `employees.id` Restrict |
| `due_date` | `date` | YES |
| `display_order` | `int` | NO |
| `created_at` | `timestamptz` | NO |
| `removed_at` | `timestamptz` | YES |

### Absent / deferred (V1)

- Calendar data duplication; `updated_by_employee_id`; `removed_by_employee_id`
- Action-item status/completion; `linked_task_id`; automatic Task creation; Task module dependency
- Attendance; attachments; separate revision tables; delete route

### MD-21 — Parent eligibility integrity

- FK proves the Calendar parent **exists**, not that it is an eligible type.
- Parent eligibility is **application-owned** inside the locking mutation transaction.
- PostgreSQL CHECK constraints must not contain subqueries.
- Privileged direct SQL could attach details to an ineligible type in V1.
- Do **not** claim database enforcement of eligible type that does not exist.

---

## Cross-module ownership

Central [`CrossModuleRelationshipConfiguration`](../../../src/Infrastructure/A.Square.InternalSystem.Persistence/CrossModuleRelationshipConfiguration.cs) owns **all** cross-module FKs after contributors register entity metadata:

1. `meeting_details.calendar_entry_id` → `calendar_entries.id` — `fk_meeting_details_calendar_entry`
2. `meeting_details.recorded_by_employee_id` → `employees.id` — `fk_meeting_details_recorded_by_employee`
3. `meeting_action_items.owner_employee_id` → `employees.id` — `fk_meeting_action_items_owner_employee`

All use **ON DELETE RESTRICT** / NO ACTION.

The Meeting Details model contributor owns:

- Table mappings
- Same-module child FKs to `meeting_details`
- CHECK constraints
- Ratified indexes
- Concurrency configuration

It must **not** configure the Calendar parent FK or employee FKs.

Meeting Details Domain must not depend on Calendar.Domain or Organization.Domain (scalar identifiers only). Meeting Details Application may consume the narrow Calendar.Application parent-access contract only (MD-20). Calendar.Application must not reference Meeting Details. No Domain-to-Domain dependency.

---

## MD-20 — Calendar parent-access contract

| Item | Rule |
|---|---|
| Interface name | `ICalendarMeetingDetailsParentAccess` (final C# naming may vary without changing behavior) |
| Owner / location | **Calendar.Application** |
| Implementation | **Central Persistence** |
| Consumer | MeetingDetails.Application may reference Calendar.Application for this contract only |
| Forbidden | Calendar.Application → MeetingDetails; MeetingDetails.Domain → Calendar.Domain or Organization.Domain |
| Cross-module FKs | Remain centrally configured (unchanged ownership rule) |

### Methods

Both accept `calendarEntryId`, the current authenticated employee authorization context, and a cancellation token.

1. **Non-locking visible-parent read** (`GetVisibleParentAsync`) — for GET. Returns the contract-internal parent DTO when the entry is visible; otherwise no row (identical empty 404 to callers).
2. **Visibility-qualified locking-parent read** (`LockVisibleParentForMutationAsync`) — for POST/PATCH within an ambient transaction. Executes a visibility-qualified query **before** `FOR UPDATE`; **never** locks by ID and authorizes afterward. Returns the same contract-internal DTO shape, or no row when hidden/nonexistent.

MD-19 visibility-qualified locking **must** be performed through this contract. The contract must reuse Calendar’s authoritative production visibility predicate (`WhereVisibleTo` semantics). It must **not** expose Calendar entities or a generic Calendar `CanManage` result.

### Contract-internal parent DTO

| Field | Role |
|---|---|
| `calendarEntryId` | Identity |
| `entryType` | Eligibility / audit metadata |
| `status` | Lifecycle gate |
| `departmentId` | **Contract-internal authorization only** (DepartmentMeeting current-Head manage) |
| `createdByEmployeeId` | **Contract-internal authorization only** (ClientMeeting creator manage) |
| `title` | HTTP `parent` composition |
| `isAllDay` | HTTP `parent` composition |
| `startDate` | HTTP `parent` composition |
| `endDate` | HTTP `parent` composition |
| `startsAt` | HTTP `parent` composition |
| `endsAt` | HTTP `parent` composition |
| `timeZoneId` | HTTP `parent` composition |

`departmentId` and `createdByEmployeeId` are **contract-internal** authorization fields. They **must not** appear in the MD-26 HTTP `parent` response. HTTP `parent` contains only its already-specified allowlist (MD-26).

Architecture, locking, API, and tests after ratification must prove: visibility predicates precede `FOR UPDATE` on the mutation path; hidden parents are neither returned nor locked; HTTP responses never include department or creator fields.

---

## MD-11 / MD-12 / MD-13 — Child replacement and history

- Supplied PATCH collection replaces the entire **active** collection for that child type.
- Omitted collection is preserved.
- Empty array clears that collection subject to aggregate non-empty validation.
- Request array position assigns contiguous zero-based `display_order`.
- Nested child request allowlists apply (MD-6); clients do not submit child IDs or `displayOrder` as mutation identifiers.
- Replacement soft-removes currently active rows (`removed_at = now`) and inserts new rows with server-generated UUIDs.
- Active: `removed_at IS NULL`. Removed: `removed_at IS NOT NULL`.
- Historical removed rows remain stored with their text; V1 responses exclude them.
- No `removed_by_employee_id` (actor via Shared Audit).
- No hard-delete API.
- EF `InternalSystemDbContext` hard-delete guard rejects `EntityState.Deleted`.
- Direct privileged SQL deletion is **not** prevented by a Meeting-Details-specific database trigger; do not overclaim.

### MD-16 — Revision-history limitation

- Live `summary` / `additional_notes` are overwritten on update.
- Shared Audit records that content changed but does **not** store raw text; V1 cannot reconstruct earlier summary/note versions.
- Soft-removed children preserve historical text in their own rows.
- No separate revision tables or revision-read API.

---

## Validation (MD-9 / MD-10 / MD-25)

| Field | Unicode scalar maximum |
|---|---|
| Summary | 4,000 |
| Additional notes | 4,000 |
| Discussion-point content | 2,000 |
| Decision content | 2,000 |
| Action-item description | 2,000 |

### Exact edge-trim alphabet (canonicalization)

The trimming alphabet contains **exactly four** Unicode code points:

- U+0020 SPACE
- U+0009 CHARACTER TABULATION (TAB)
- U+000A LINE FEED
- U+000D CARRIAGE RETURN

Remove **any number** of consecutive occurrences of those code points from both ends. This does **not** mean that only four total characters may be removed.

- Application equivalent: `value.Trim(' ', '\t', '\n', '\r')`
- PostgreSQL equivalent: `btrim(value, E' \t\n\r')`
- Parameterless `Trim()` and parameterless `btrim(value)` are **forbidden** for this canonicalization.
- Other Unicode whitespace is preserved unless rejected by the separate meaningful-content rule.

- Optional summary/notes empty after canonical trim → null.
- Required child text empty after trim → **400**.
- Interior tab, LF, and CR preserved.
- Other Unicode control characters rejected.
- Other Unicode whitespace preserved within otherwise meaningful content.
- Non-null optional and required text must contain ≥1 non-whitespace Unicode scalar; U+00A0-only rejected.
- No automatic CRLF-to-LF rewrite.
- Application Rune counting must match PostgreSQL `char_length`.

### Action items (MD-14) — owner and due date

- `ownerEmployeeId` may be **omitted** or JSON **null** (no owner).
- A non-null value must be a JSON **string** containing a well-formed UUID that is **not** the empty UUID `00000000-0000-0000-0000-000000000000`.
- Non-string, malformed, or empty UUID → **400** with the same fixed detail used for missing/inactive owners: `Action-item owner must reference an active employee.`
- Syntactically valid UUID that is missing or inactive at write time → the **same** fixed **400** detail (do not disclose missing versus inactive).
- Owner need not be a Calendar participant; later inactivity preserves the historical FK; assignment grants no visibility.
- `dueDate`: JSON string or null; exact format `YYYY-MM-DD`; culture-independent full-date parse; no timestamp/offset/timezone/locale forms; past dates valid; PostgreSQL type `date`.
- No status, completion, Task link, or automatic Task creation.

---

## Exact CHECK SQL

```sql
ALTER TABLE internal.meeting_details
  ADD CONSTRAINT ck_meeting_details_summary_canonical
  CHECK (
    summary IS NULL
    OR (
      summary = btrim(summary, E' \t\n\r')
      AND char_length(summary) BETWEEN 1 AND 4000
    )
  );

ALTER TABLE internal.meeting_details
  ADD CONSTRAINT ck_meeting_details_additional_notes_canonical
  CHECK (
    additional_notes IS NULL
    OR (
      additional_notes = btrim(additional_notes, E' \t\n\r')
      AND char_length(additional_notes) BETWEEN 1 AND 4000
    )
  );

ALTER TABLE internal.meeting_details
  ADD CONSTRAINT ck_meeting_details_updated_at_order
  CHECK (updated_at >= created_at);

ALTER TABLE internal.meeting_discussion_points
  ADD CONSTRAINT ck_meeting_discussion_points_content_canonical
  CHECK (
    content = btrim(content, E' \t\n\r')
    AND char_length(content) BETWEEN 1 AND 2000
  );

ALTER TABLE internal.meeting_discussion_points
  ADD CONSTRAINT ck_meeting_discussion_points_display_order_nonnegative
  CHECK (display_order >= 0);

ALTER TABLE internal.meeting_discussion_points
  ADD CONSTRAINT ck_meeting_discussion_points_removed_at_order
  CHECK (removed_at IS NULL OR removed_at >= created_at);

ALTER TABLE internal.meeting_decisions
  ADD CONSTRAINT ck_meeting_decisions_content_canonical
  CHECK (
    content = btrim(content, E' \t\n\r')
    AND char_length(content) BETWEEN 1 AND 2000
  );

ALTER TABLE internal.meeting_decisions
  ADD CONSTRAINT ck_meeting_decisions_display_order_nonnegative
  CHECK (display_order >= 0);

ALTER TABLE internal.meeting_decisions
  ADD CONSTRAINT ck_meeting_decisions_removed_at_order
  CHECK (removed_at IS NULL OR removed_at >= created_at);

ALTER TABLE internal.meeting_action_items
  ADD CONSTRAINT ck_meeting_action_items_description_canonical
  CHECK (
    description = btrim(description, E' \t\n\r')
    AND char_length(description) BETWEEN 1 AND 2000
  );

ALTER TABLE internal.meeting_action_items
  ADD CONSTRAINT ck_meeting_action_items_display_order_nonnegative
  CHECK (display_order >= 0);

ALTER TABLE internal.meeting_action_items
  ADD CONSTRAINT ck_meeting_action_items_removed_at_order
  CHECK (removed_at IS NULL OR removed_at >= created_at);
```

`created_at` and `updated_at` are both NOT NULL, so PostgreSQL UNKNOWN cannot bypass `ck_meeting_details_updated_at_order`.

### Application-owned (not enforced by these CHECKs)

- Meaningful-content / whitespace-only rejection (including U+00A0-only)
- Control-character rejection beyond trim alphabet
- Aggregate non-empty rule; child collection caps (100)
- Parent eligibility type; parent `Scheduled` gate; owner UUID syntax and active-at-write
- Visibility, manage authority, and non-disclosure

---

## Exact index and FK inventory

### Primary keys

- `pk_meeting_details`
- `pk_meeting_discussion_points`
- `pk_meeting_decisions`
- `pk_meeting_action_items`

### Unique / partial unique

- `uq_meeting_details_calendar_entry_id` UNIQUE (`calendar_entry_id`)
- `ux_meeting_discussion_points_active_order` UNIQUE (`meeting_details_id`, `display_order`) WHERE `removed_at IS NULL`
- `ux_meeting_decisions_active_order` UNIQUE (`meeting_details_id`, `display_order`) WHERE `removed_at IS NULL`
- `ux_meeting_action_items_active_order` UNIQUE (`meeting_details_id`, `display_order`) WHERE `removed_at IS NULL`

No redundant standalone `(meeting_details_id)` indexes; the partial unique leading column supports active-child load.

### Foreign keys

| Name | From → To | Owner |
|---|---|---|
| `fk_meeting_details_calendar_entry` | `meeting_details.calendar_entry_id` → `calendar_entries.id` | Central CrossModule |
| `fk_meeting_details_recorded_by_employee` | `meeting_details.recorded_by_employee_id` → `employees.id` | Central CrossModule |
| `fk_meeting_action_items_owner_employee` | `meeting_action_items.owner_employee_id` → `employees.id` | Central CrossModule |
| `fk_meeting_discussion_points_meeting_details` | discussion → details | Meeting Details contributor |
| `fk_meeting_decisions_meeting_details` | decisions → details | Meeting Details contributor |
| `fk_meeting_action_items_meeting_details` | action items → details | Meeting Details contributor |

No standalone recorded-by or owner FK indexes. EF convention indexes outside this ratified inventory must be suppressed (extend the existing ForeignKeyIndexConvention replacement pattern).

---

## MD-19 — Locking and non-disclosure

Mutation locking **must** go through the MD-20 visibility-qualified locking method. The locking read must qualify visibility before acquiring the row lock:

```sql
SELECT <approved parent metadata fields>
FROM internal.calendar_entries AS ce
WHERE ce.id = @calendarEntryId
  AND <exact Calendar production visibility predicate>
FOR UPDATE;
```

- Reuse the same authoritative visibility semantics as Calendar production `WhereVisibleTo` (via MD-20).
- **Never** lock by ID first and authorize later.
- Hidden and nonexistent parents return **no row** and acquire **no** target row lock.
- Eligibility, manage, and status are evaluated only after the visibility-qualified lock succeeds (using contract-internal `departmentId` / `createdByEmployeeId` as needed; those fields are never returned in HTTP `parent`).
- Lock order: Calendar parent first, then `meeting_details` by `calendar_entry_id`.
- Meeting Details writes **no** Calendar-owned field.
- Organization membership / role / committee rows are **not** locked; request-time Organization authorization has a documented residual TOCTOU.
- Isolation: `ReadCommitted`.
- If visibility-qualified locking cannot be implemented safely without violating non-disclosure, implementation must **stop**.

Denial-audit for visible manage denial uses a separate short transaction after rolling back the mutation transaction (Calendar ManageDenied pattern).

---

## Route-processing order

Parent reads use the MD-20 contract (non-locking for GET; locking for POST/PATCH).

### GET

1. Resolve active caller (401 / 403).
2. Visibility-qualified parent lookup via MD-20 non-locking method.
3. Hidden/nonexistent → identical empty 404.
4. Visible ineligible → 409 fixed detail.
5. Load active Meeting Details aggregate.
6. Missing → 404.
7. 200 with mandatory HTTP `parent` (MD-26 subset of contract DTO).

### POST

1. Resolve active caller.
2. Begin transaction; visibility-qualified parent `FOR UPDATE` via MD-20 locking method.
3. No row → 404.
4. Ineligible → 409.
5. Manage authority (using contract-internal fields as required).
6. Deny → ManageDenied then 403 **before body parse**.
7. Parent not `Scheduled` → 409.
8. Strict body parse and validation (including nested child allowlists).
9. Existing details → 409.
10. Insert aggregate (`recorded_by_employee_id` = authenticated POST actor) + active children + Shared Audit; one `SaveChangesAsync`; commit; 201 + Location.

### PATCH

1–7. Same as POST through Scheduled gate (deny before parse).
8. Strict presence-aware parse (**400** before details existence check), including nested child allowlists and `rowVersion` syntax (**400** if missing/null/non-string/malformed/empty UUID).
9. Load/lock details; missing → **404**.
10–11. Stale `rowVersion` → **409** before no-op evaluation.
12–14. Normalize; enforce limits and non-empty; value-equivalent no-op → 200 same token, no audit.
15–17. Soft-replace / apply; audit; one `SaveChangesAsync`; commit; 200.

---

## Shared Audit (MD-17 / MD-27)

Actions and exact `outcome` values (action-contract rules enforced by the Shared Audit application writer; **not** generic Shared Audit database CHECK constraints tying outcome to snapshots):

| Action | `outcome` |
|---|---|
| `MeetingDetailsCreated` | `Succeeded` |
| `MeetingDetailsUpdated` | `Succeeded` |
| `MeetingDetailsManageDenied` | `Denied` |

For all:

- `module_code = MeetingDetails`
- `resource_type = MeetingDetails`
- `resource_id = calendar_entry_id` (opaque public API key; details row may not yet exist on deny)
- Server-generated correlation UUID

| Action | `outcome` | Before | After | Snapshot schema version |
|---|---|---|---|---|
| Create | `Succeeded` | null | state metadata only (**no** `changed_fields`) | 1 |
| Update | `Succeeded` | state metadata only | state metadata **plus** required `changed_fields` | 1 |
| ManageDenied | `Denied` | null | null | **null** |

State metadata keys:

- `calendar_entry_id`
- `meeting_details_id`
- `entry_type`
- `has_summary`
- `has_additional_notes`
- `discussion_point_count`
- `decision_count`
- `action_item_count`
- `recorded_by_employee_id`

Update `changed_fields`: required, non-empty, unique, ordinally sorted; codes limited to `summary`, `additional_notes`, `discussion_points`, `decisions`, `action_items`.

Forbidden: raw summary/notes/child text, content hashes, Calendar client data, participants, employee display data.

No-op: no audit row. Mutation plus audit uses **one** final `SaveChangesAsync`. Writer must reject misplaced, missing, empty, duplicate, or unsorted `changed_fields`.

---

## One-save soft-replacement feasibility gate

Implementation must prove against PostgreSQL that replacing a nonempty active collection with another nonempty collection reusing zero-based display-order positions:

- Soft-removes old active rows and inserts new rows starting at zero.
- Never violates the partial unique active-order index.
- Uses exactly **one** final `SaveChangesAsync`.
- Commits audit atomically with replacement; audit failure rolls back both sides.
- Leaves historical rows; API returns only new active rows.

If EF command ordering requires a second save or violates the partial unique index, implementation must **stop** for architectural review — do not silently add a second save or weaken the contract.

---

## Migration status

- Migration `20260910165614_AddMeetingDetails` (`AddMeetingDetails`) is generated and validated.
- Do not modify `InitialInternalFoundation`, `AddSharedAuditFoundation`, `AddEmployeeProfiles`, or `AddCalendarEntries`.
- Inventory: **5 / 5 / 1 / 1 / 1**.

---

## Owner decision inventory (MD-1 … MD-27)

| ID | Topic |
|---|---|
| MD-1 | Eligible / ineligible parent types; Event ↔ EventDate |
| MD-2 | Authorization matrix (DepartmentMeeting current Head) |
| MD-3 | No Calendar field duplication |
| MD-4 | Lifecycle vs Calendar status |
| MD-5 | Missing / ineligible / hidden responses |
| MD-6 | Nested routes only; nested child allowlists; PATCH `rowVersion` syntax |
| MD-7 | Aggregate shape and single concurrency token |
| MD-8 | Non-empty aggregate |
| MD-9 | Text limits and exact four-code-point edge trim |
| MD-10 | Child collection caps (100) |
| MD-11 | PATCH / collection semantics |
| MD-12 | Array-position ordering; no client child ids |
| MD-13 | Soft-removal history |
| MD-14 | Action items (`due_date`, owner UUID syntax, no Task link) |
| MD-15 | Employee ids only in responses |
| MD-16 | Revision-history limitation |
| MD-17 / MD-27 | Shared Audit actions, `outcome`, and snapshot placement |
| MD-18 | ManageDenied behavior |
| MD-19 | Visibility-qualified locking via MD-20 |
| MD-20 | Calendar parent-access contract |
| MD-21 | Application-owned eligibility |
| MD-22 | Physical schema; immutable `recorded_by_employee_id` |
| MD-23 | CHECK / index / FK inventory |
| MD-24 | Route-processing order |
| MD-25 | Meaningful optional text |
| MD-26 | Exact mandatory HTTP `parent` response |
| MD-27 | Exact update audit `changed_fields` placement |

**This record is Accepted / owner-ratified.** Meeting Details backend is **implemented**.
