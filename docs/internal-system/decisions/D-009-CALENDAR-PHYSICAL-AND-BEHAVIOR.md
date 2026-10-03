# D-009 — Calendar Physical and Behavior

- Status: **Accepted / owner-ratified**
- Date: 2026-09-09
- Owners: Calendar
- Amended by: [D-048](D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md), which gives active global Administration holders create/view/manage authority for every Calendar type.

## Decision

This record is **Accepted / owner-ratified** and governs Calendar V1 physical model and behavior. Decisions **A–S** in this record are owner-ratified and binding for implementation.

Calendar backend implementation is **complete** under Checkpoint 5: production module under `src/Modules/Calendar`, central migration `20260909194410_AddCalendarEntries`, and migration inventory **4 / 4 / 1 / 1 / 1**. D-009 status remains **Accepted / owner-ratified**.

- Recurring series remain **deferred** from the Calendar increment.
- Meeting Details was subsequently ratified by [D-010](D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) and is **implemented** in the current branch increment under D-010 (MD-1 through MD-27). D-010 governs Meeting Details behavior; D-009’s Calendar decisions A–S remain unchanged and Meeting Details was not part of migration `20260909194410_AddCalendarEntries`.
- Shared Audit and Profiles V1 remain **implemented**.
- Do not weaken Profiles, Shared Audit, Organization, security, or architecture protections.

## Entry types

Calendar V1 supports exactly five `entry_type` values:

| `entry_type` | Role |
|---|---|
| `DepartmentMeeting` | Department-scoped meeting; eligible Meeting Details parent (Meeting Details governed by D-010) |
| `EventDate` | Events-department date/meeting marker; Meeting Details ineligible |
| `Project` | Date-range Calendar marker only — **not** a project-management feature or separate `projects` table |
| `ClientMeeting` | Confidential client meeting; eligible Meeting Details parent (Meeting Details governed by D-010) |
| `OnSiteMeeting` | Executive-managed on-site meeting; eligible Meeting Details parent (Meeting Details governed by D-010) |

Visibility is **type-derived**. Clients never select a visibility role. The `All` filter returns all and only entries visible to the caller.

### Project rules (forced shape)

`Project` is only a Calendar date-range entry:

- Exactly one scope: `Department` (required `department_id`) or `CompanyWide` (`department_id` null).
- Always `is_all_day = true`; inclusive `start_date` / `end_date`; equality means one day.
- `starts_at`, `ends_at`, and `time_zone_id` are null.
- `location_type = Unspecified`; `location_text`, `online_meeting_url`, and `client_name_snapshot` are null.
- No internal or external participant rows; participant properties forbidden even when empty arrays.
- No project status, budgets, members, files, tasks, progress tracking, or multi-department association.

## Authority and visibility matrix

Committee means active `ADMINISTRATION_COMMITTEE` membership only. Active global `Administration` role holders and the CEO have global Calendar create/view/manage authority under D-048. Administration authority is not inferred from committee membership. Authentication, validation, concurrency, and auditing remain mandatory.

| Type | Create | View | Manage |
|---|---|---|---|
| DepartmentMeeting | Matching Head of that department; Administration; CEO | All active employees | Creating Head **while still** Head of that department; Administration; CEO |
| EventDate | Events Head; Administration; CEO | All active employees | Active Events Head; Administration; CEO |
| Project | Head (own Department scope only); Administration + CEO (either scope) | Department: CEO + Administration + current active members of that department; CompanyWide: all active employees | Same as create |
| ClientMeeting | Active committee + Administration + CEO | **Active committee + Administration + CEO + active internal participants** (D-049) | **Administration OR CEO OR (original creator AND active committee)** (decision A, amended by D-048) |
| OnSiteMeeting | Administration; CEO | All active employees | Administration; CEO |

### ClientMeeting visibility (matrix-only)

- View authority is **CEO, active global Administration role holders, and active Administration Committee members only**.
- **Amended by D-049:** an active internal participant row grants that active employee view access. External participants do not authenticate and grant no internal access. Removed internal participants lose this grant.
- Hidden ClientMeetings must not leak through list, detail, counts, search, facets, IDs, participants, attribution, exports, pagination totals, `departmentId` narrowing, filters, or future Meeting Details.
- Hidden or nonexistent ClientMeeting returns an **identical 404**. Blind 404 probes write **no** denial audit (decision R).

### Restore authority

Restore requires **current** manage authority for that entry (decision B). Being the original archiver does not independently grant restore.

## Owner decisions A–S

| ID | Topic | Brief rule |
|---|---|---|
| A | ClientMeeting manage after committee loss | Manage = `CEO OR active global Administration OR (creator AND active committee)`. After committee loss, a creator loses manage; they retain view only while still an active internal participant or through another view grant (D-049). |
| B | Restore Archived | Included in V1; requires current manage authority, not original-archiver identity. |
| C | Reopen Cancelled | Cancelled → Scheduled is **not** in V1. |
| D | Restore after cancel+archive | Archive may follow Cancelled. Restore → `Cancelled` if cancellation attribution retained; else → `Scheduled`. Clears archival attribution only. |
| E | All-day inclusivity | Inclusive `startDate`/`endDate` for all date-only ranges (including non-Project); equality = one day. |
| F | Timed duration | `endsAt > startsAt`; zero/negative duration → 400. |
| G | All-day time zone | All-day (and therefore Project) store `time_zone_id` NULL. |
| H | External participants | Allowed **only** on ClientMeeting; forbidden elsewhere. |
| I | Project participants | No internal or external participant rows. |
| J | EventDate participants | Optional internal participants; coordination metadata only; do not change visibility. |
| K | Creator Organizer | Server auto-adds creator as active Organizer for DepartmentMeeting, EventDate, ClientMeeting, OnSiteMeeting; Project has none. |
| L | External email visibility | Email returned only to authorized ClientMeeting viewers; never in list, unauthorized responses, logs, or Shared Audit. |
| M | External history | `calendar_external_participants.removed_at` nullable; soft-remove only; history retained. |
| N | Cancel reason | No cancellation-reason column in V1. |
| O | Participant API ownership | POST may seed participants; PATCH rejects participant properties; PUT replaces active sets with `rowVersion`; no dual PATCH/PUT path. |
| P | Clock | Injected `TimeProvider` only (`TimeProvider.System` in production); no direct `DateTimeOffset.UtcNow` in Calendar behavior. |
| Q | Time-zone package | No third-party TZ package; IANA-only validator; accept `Etc/UTC`; reject bare `UTC` and Windows-only IDs; stop if cross-OS IANA sets diverge. |
| R | Blind ClientMeeting probes | Identical 404 for hidden/missing; no denial audit on blind 404. |
| S | Update verb | Presence-aware PATCH; omit preserves; explicit null clears only nullable-permitted fields; unknown/immutable/participant → 400; body with only `rowVersion` → 400. |

## Physical schema

Schema: `internal`. UUID primary keys. Every Calendar foreign key uses `ON DELETE RESTRICT`. Soft lifecycle and soft-remove only on application paths — never physical deletion of business rows.

### `calendar_entries`

| Column | Type | Null |
|---|---|---|
| `id` | `uuid` | NOT NULL |
| `entry_type` | `varchar(32)` | NOT NULL |
| `title` | `varchar(200)` | NOT NULL |
| `description` | `varchar(4000)` | NULL |
| `project_scope` | `varchar(32)` | NULL |
| `department_id` | `uuid` | NULL |
| `client_name_snapshot` | `varchar(200)` | NULL |
| `is_all_day` | `boolean` | NOT NULL |
| `start_date` | `date` | NULL |
| `end_date` | `date` | NULL |
| `starts_at` | `timestamptz` | NULL |
| `ends_at` | `timestamptz` | NULL |
| `time_zone_id` | `varchar(64)` | NULL |
| `location_type` | `varchar(32)` | NOT NULL |
| `location_text` | `varchar(500)` | NULL |
| `online_meeting_url` | `varchar(2000)` | NULL |
| `status` | `varchar(32)` | NOT NULL |
| `created_by_employee_id` | `uuid` | NOT NULL |
| `cancelled_by_employee_id` | `uuid` | NULL |
| `cancelled_at` | `timestamptz` | NULL |
| `archived_by_employee_id` | `uuid` | NULL |
| `archived_at` | `timestamptz` | NULL |
| `created_at` | `timestamptz` | NOT NULL |
| `updated_at` | `timestamptz` | NOT NULL |
| `row_version` | `uuid` | NOT NULL |

Status values: `Scheduled` \| `Cancelled` \| `Archived`.

Location values: `Physical` \| `Online` \| `Hybrid` \| `Unspecified`.

Project scope values (Project only): `Department` \| `CompanyWide`.

Events department seed UUID used by EventDate CHECK: `10000000-0000-0000-0000-000000000003`.

### `calendar_entry_participants`

| Column | Type | Null |
|---|---|---|
| `id` | `uuid` | NOT NULL |
| `calendar_entry_id` | `uuid` | NOT NULL |
| `employee_id` | `uuid` | NOT NULL |
| `participant_role` | `varchar(32)` | NOT NULL |
| `added_by_employee_id` | `uuid` | NOT NULL |
| `added_at` | `timestamptz` | NOT NULL |
| `removed_at` | `timestamptz` | NULL |

Participant roles: `Organizer` \| `Attendee`.

### `calendar_external_participants`

| Column | Type | Null |
|---|---|---|
| `id` | `uuid` | NOT NULL |
| `calendar_entry_id` | `uuid` | NOT NULL |
| `display_name` | `varchar(200)` | NOT NULL |
| `organization_name` | `varchar(200)` | NULL |
| `email` | `varchar(320)` | NULL |
| `created_at` | `timestamptz` | NOT NULL |
| `removed_at` | `timestamptz` | NULL |

## Named constraints and indexes

Exact null-safe CHECK SQL, index DDL, and FK definitions are enumerated in [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](../DATABASE_CONSTRAINTS_AND_INDEXES.md) § Calendar (**Accepted / owner-ratified**). Appendix A of this decision repeats the CHECK expressions for implementation. The authoritative inventory of names for migration generation remains that constraints document.

### Primary keys

- `pk_calendar_entries`
- `pk_calendar_entry_participants`
- `pk_calendar_external_participants`

### Foreign keys (all `ON DELETE RESTRICT`)

- `fk_calendar_entries_department`
- `fk_calendar_entries_created_by`
- `fk_calendar_entries_cancelled_by`
- `fk_calendar_entries_archived_by`
- `fk_calendar_entry_participants_entry`
- `fk_calendar_entry_participants_employee`
- `fk_calendar_entry_participants_added_by`
- `fk_calendar_external_participants_entry`

### Partial unique index

- `ux_calendar_entry_participants_active_pair` — unique (`calendar_entry_id`, `employee_id`) where `removed_at IS NULL`; also satisfies active-pair lookups (no separate non-unique `ix_calendar_entry_participants_active`)

### CHECK constraints (`calendar_entries`)

- `ck_calendar_entries_entry_type`
- `ck_calendar_entries_status`
- `ck_calendar_entries_location_type`
- `ck_calendar_entries_project_scope`
- `ck_calendar_entries_department_rules`
- `ck_calendar_entries_client_snapshot`
- `ck_calendar_entries_project_forced_shape`
- `ck_calendar_entries_all_day_xor_timed`
- `ck_calendar_entries_date_order`
- `ck_calendar_entries_time_order`
- `ck_calendar_entries_title_canonical`
- `ck_calendar_entries_description_canonical`
- `ck_calendar_entries_client_name_canonical`
- `ck_calendar_entries_time_zone_canonical`
- `ck_calendar_entries_location_text_canonical`
- `ck_calendar_entries_online_url_canonical`
- `ck_calendar_entries_location_fields`
- `ck_calendar_entries_cancel_pair`
- `ck_calendar_entries_archive_pair`
- `ck_calendar_entries_status_attribution`
- `ck_calendar_entries_timestamp_chronology`

### CHECK constraints (participants)

- `ck_calendar_entry_participants_role`
- `ck_calendar_entry_participants_removal_chronology`
- `ck_calendar_external_participants_display_name_canonical`
- `ck_calendar_external_participants_organization_canonical`
- `ck_calendar_external_participants_email_canonical` — trim, length 1–320, and `email = lower(email)` **only**; full email syntax is application-owned
- `ck_calendar_external_participants_removal_chronology`

### Query indexes

- `ix_calendar_entries_visibility_type_status`
- `ix_calendar_entries_all_day_range`
- `ix_calendar_entries_timed_range`
- `ix_calendar_entries_department_all_day`
- `ix_calendar_entries_department_timed`
- `ix_calendar_entries_project_scope`
- `ix_calendar_entries_creator_client`
- Active internal participant pair lookups are served by `ux_calendar_entry_participants_active_pair` (same columns/filter); a separate non-unique `ix_calendar_entry_participants_active` is **not** created
- `ix_calendar_external_participants_active`

No PostgreSQL extensions for V1 search. **No triggers in V1** for Calendar cross-row rules.

## Application-owned cross-row enforcement boundary

The following invariants **cannot** be expressed as single-row CHECKs and are **application-owned** in V1:

| Invariant | V1 enforcement |
|---|---|
| Internal participants forbidden for `Project` | Calendar command services only |
| External participants only for `ClientMeeting` | Calendar command services only |
| Scheduled meeting-like retains ≥1 active Organizer | Application-owned with parent `row_version` |
| Newly added internal participant must be Active employee | Application-owned |

**Honest boundary:**

- Enforced only through Calendar command services on the central writable Persistence application boundary.
- Participant FKs and row CHECKs do **not** prevent a privileged direct SQL writer from violating these cross-row rules.
- Direct PostgreSQL tests verify constraints that actually exist (row CHECKs, FKs, partial uniques). Service/API tests verify application-owned rules.
- Ordinary module code must not receive privileged SQL access that bypasses the boundary.
- Future DB-trigger enforcement requires a **reviewed migration** and must not be silently added during implementation.
- **No V1 triggers** for these rules.

Meaningful-content rejection for required free-text (e.g. U+00A0-only after four-character trim) is also application-owned. Structured email, URL, and IANA validators are application-owned beyond what CHECKs enforce.

## Hard-delete guard

Extend (or retain coverage of) the central [`InternalSystemDbContext`](../../../src/Infrastructure/A.Square.InternalSystem.Persistence/InternalSystemDbContext.cs) hard-delete protection so tracked `EntityState.Deleted` is rejected for:

- `CalendarEntry`
- `CalendarEntryParticipant`
- `CalendarExternalParticipant`

If the guard already rejects **all** tracked deletes globally, keep that behavior and prove Calendar types participate via architecture/unit tests. Do **not** weaken the guard.

Calendar removal operations must use:

- entry **status transitions** (cancel / archive), or
- participant **`removed_at` soft-removal**

They must **never** call `DbSet.Remove`, `RemoveRange`, or convert soft removal into physical deletion.

- PostgreSQL/persistence tests: attempted tracked deletion fails and rows remain intact.
- Direct privileged SQL remains outside the application guard and is limited to reviewed migrations/administration.
- Migration `Down` may drop new schema objects as an explicitly invoked rollback; that is **not** an application hard-delete path.
- FKs remain `ON DELETE RESTRICT`.

## Participants — identity, history, and limits

### Type gates

| Type | Internals | Externals |
|---|---|---|
| DepartmentMeeting | Optional on create; PUT allowed while Scheduled | Property forbidden on POST; PUT must send `[]` |
| EventDate | Optional | Property forbidden on POST; PUT `[]` |
| Project | Both properties **forbidden even when empty** | Same |
| ClientMeeting | Optional | Optional |
| OnSiteMeeting | Optional | Property forbidden on POST; PUT `[]` |

### Active-set limits

- **200** active internal participants **including** the server-added creator Organizer.
- Therefore **POST create** may contain at most **199** other employees in `internalParticipants`.
- **PUT** may contain at most **200** internals (complete active set, including Organizer(s)).
- **100** active external participants.
- Limit checks run after duplicate detection and canonicalization, before database mutation.
- Boundary tests: create 199 accept / 200 reject; PUT internals 200 accept / 201 reject; externals 100 accept / 101 reject.

### Creator / Organizer

- POST: server inserts creator as active Organizer for non-Project meeting-like types; request must **omit** creator from `internalParticipants` (include → 400).
- Missing participant arrays on create default to empty, then server adds creator where allowed.
- Auto-Organizer is a creation rule, not permanent authority; later PUT may demote creator only if another active Organizer remains.
- Scheduled DepartmentMeeting / EventDate / ClientMeeting / OnSiteMeeting must retain ≥1 non-removed Organizer.
- PATCH entry and PUT participants: **Scheduled only** (else 409).

### Internal identity and history

- Active-set identity = `employeeId`; duplicates in one request → 400.
- Unchanged employee+role → retain same participant-row `id`.
- Role change → soft-remove old + insert new `id`.
- Omitted active employee → soft-remove.
- New add must be currently Active.
- Response includes participant-row `id`, `employeeId`, display name, role.
- No participant row grants entry visibility.

### External identity and history

PUT item shape:

```json
{
  "externalParticipantId": "<uuid or null/omitted for new>",
  "displayName": "Client Name",
  "organizationName": null,
  "email": null
}
```

- PUT requires both arrays non-null (full replacement) plus `rowVersion`.
- Existing `externalParticipantId` must be active on **this** entry; unknown/removed/cross-entry/duplicate IDs → 400 without revealing another entry.
- Null/omitted ID → new server UUID.
- Unchanged canonical values → retain row/ID; changed → soft-remove + new ID.
- Omitted actives → soft-remove.
- Duplicate canonical tuples (display + org + lowercase email) in one request → 400.
- Equality/no-op is order-insensitive.
- Detail includes `externalParticipantId`; email only for authorized ClientMeeting viewers (L).

### Ordering

- Internal: Organizer before Attendee, then `employeeId` ASC, then participant-row `id` ASC.
- External: `displayName` ASC (ordinal), then `externalParticipantId` ASC.
- Audit `active_participants` arrays use this order (array order is contractual).

## Lifecycle and restore (B / C / D)

```text
Scheduled → Cancelled
Scheduled → Archived
Cancelled → Archived
Archived (no cancel attrs) → Scheduled   (restore)
Archived (with cancel attrs) → Cancelled (restore)
Cancelled → Scheduled                    FORBIDDEN (C)
Hard delete                              FORBIDDEN
```

Illegal transitions → **409**. No cancel-reason column (N).

Idempotent lifecycle → **200** without audit / token rotate only when `rowVersion` matches **and** status already equals target **and** attribution would not change. Stale → **409 before** no-op.

Attribution pairs:

- Cancel pair and archive pair are each both-null or both-non-null.
- Scheduled: both pairs null.
- Cancelled: cancel pair non-null; archive pair null.
- Archived: archive pair non-null; cancel pair wholly null or wholly non-null.
- Restore clears archival attribution; preserves valid cancellation attribution when present (D).

## API routes and contracts

Base path: `/api/v1/calendar`. Body `rowVersion` only for concurrency. Duplicate/unknown JSON properties → 400 (ordinal names).

### Routes

| Method | Route |
|---|---|
| GET | `/api/v1/calendar` |
| GET | `/api/v1/calendar/{id}` |
| POST | `/api/v1/calendar` |
| PATCH | `/api/v1/calendar/{id}` |
| POST | `/api/v1/calendar/{id}/cancel` |
| POST | `/api/v1/calendar/{id}/archive` |
| POST | `/api/v1/calendar/{id}/restore` |
| PUT | `/api/v1/calendar/{id}/participants` |

### Processing order

**Common:** Authenticate → resolve active employee → 401/403 per Host conventions.

**Create:** Strict parse → authorize create → **403 + CreateDenied** if unauthorized but syntactically valid → validate references/semantics → atomic create+participants+audit → 201.

**Existing entry:** Visibility predicate in SQL → identical 404 for missing/hidden → manage check for mutations → 403 + ManageDenied if visible but unauthorized → parse/validate → `rowVersion` compare (409 before no-op) → no-op or mutate+audit.

### POST create — property contract summary

**Common required:** `entryType`, `title`, `isAllDay`, `locationType`.

**Common optional:** `description` (nullable).

**Time shape:**

- `isAllDay = true`: `startDate` + `endDate` required; `startsAt`, `endsAt`, `timeZoneId` **forbidden even when null**.
- `isAllDay = false`: `startsAt` + `endsAt` + `timeZoneId` required; `startDate`, `endDate` **forbidden even when null**.
- Project requires `isAllDay = true`.

**Location shape:**

- Physical: `locationText` required; `onlineMeetingUrl` forbidden.
- Online: `onlineMeetingUrl` required; `locationText` forbidden.
- Hybrid: both required.
- Unspecified: both forbidden.
- Project requires `locationType = Unspecified`.

**Every type-inapplicable property → 400 even when null.**

| Type | Distinct rules |
|---|---|
| DepartmentMeeting | `departmentId` required; `projectScope` / `clientNameSnapshot` / `externalParticipants` forbidden; `internalParticipants` optional |
| EventDate | `departmentId` **forbidden** (server assigns Events UUID); `projectScope` / `clientNameSnapshot` / `externalParticipants` forbidden; `internalParticipants` optional |
| Project | `projectScope` required; `departmentId` required if Department, **forbidden** if CompanyWide; `clientNameSnapshot` forbidden; both participant properties **forbidden even when `[]`**; forced all-day + Unspecified |
| ClientMeeting | `clientNameSnapshot` required; `departmentId` / `projectScope` forbidden; both participant arrays optional |
| OnSiteMeeting | `departmentId` / `projectScope` / `clientNameSnapshot` / `externalParticipants` forbidden; `internalParticipants` optional |

Creator must not appear in `internalParticipants` when that property is allowed.

### PATCH — contract summary (Scheduled only)

- **Required:** `rowVersion` + at least one mutable property (body with only `rowVersion` → 400).
- **Always mutable while Scheduled:** `title`, `description`.
- **Project additional:** `startDate`, `endDate` only among time fields; cannot change `isAllDay` or location fields.
- **ClientMeeting additional:** `clientNameSnapshot`; non-Project time/location rules.
- **Non-Project additional:** `isAllDay`, applicable date/timestamp/TZ fields, `locationType`, `locationText`, `onlineMeetingUrl`.
- **Always immutable (400 even if null):** `entryType`, `projectScope`, `departmentId`, `createdByEmployeeId`, status/lifecycle attribution, participant properties, Employment/directory/audit properties.
- Time/location PATCH merges with stored values, validates the complete resulting shape, and clears obsolete stored representation fields server-side when switching representation or location type.
- Type-inapplicable properties → 400 even when null. Stale concurrency → 409 before no-op.

### Lifecycle and PUT bodies

- Cancel / archive / restore: `{ "rowVersion" }` only.
- PUT participants: both arrays required non-null + `rowVersion`; Project → 400; non-ClientMeeting externals must be `[]`.

### Response DTO envelope and JSON null convention

**Paginated envelope:**

```json
{
  "items": [],
  "page": 1,
  "pageSize": 25,
  "totalCount": 0
}
```

**JSON null convention (locked):** every type-inapplicable nullable field **serializes as explicit JSON `null`** (never silently omitted). Same convention for list, detail, and tests.

**List item fields:** `id`, `entryType`, `title`, `projectScope`, `department` (`{ "id", "name" }` or null), `clientNameSnapshot`, `isAllDay`, `startDate`, `endDate`, `startsAt`, `endsAt`, `timeZoneId`, `locationType`, `status`.

**List omits:** `rowVersion`, description, location text, online URL, participants, external email, audit/lifecycle actor details.

**Detail adds:** `description`, `locationText`, `onlineMeetingUrl`, `rowVersion`, `createdAt`, `updatedAt`, `createdBy`, `cancelledBy`/`cancelledAt`, `archivedBy`/`archivedAt`, active `internalParticipants`, active `externalParticipants` (email only when authorized ClientMeeting viewer).

Never return employee number, job-assignment history, roles, committee status, identity data, or audit rows.

### String canonicalization

Trim alphabet only U+0020, U+0009, U+000A, U+000D from both edges. CHECK `btrim(..., E' \t\n\r')` enforces only those four at stored edges. Other Unicode whitespace (including U+00A0) is preserved in free-text unless a structured validator rejects it. Nullable free text → null only when empty after four-char trim. Meaningful-content for required free-text: after trim, ≥1 non-whitespace Unicode scalar. App scalar counts = PostgreSQL `char_length`.

Limits: title 200; description 4000; client 200; location 500; URL 2000; external display 200; org 200; email 320; TZ 64; search 100.

## Query parsing, filters, range, phase, and sort

Product filter / status / phase values are **case-sensitive** exact strings. Unknown enum values → **400** (never silent fallback).

| Param | Allowed / format | Default when omitted |
|---|---|---|
| `filter` | `All`, `DepartmentMeetings`, `Events`, `Projects`, `ClientMeetings`, `OnSiteMeetings` | `All` |
| `status` | `Scheduled`, `Cancelled`, `Archived`, `Any` | `Scheduled` |
| `timePhase` | omit, or `Upcoming`, or `Past` | omit (no phase filter) |
| `from`, `to` | exact ISO `yyyy-MM-dd` date-only | omit |
| `departmentId` | nonempty UUID | omit |
| `page` | base-10 integer ≥ 1 | `1` |
| `pageSize` | base-10 integer 1–100 | `25` |
| `search` | optional string | omit / empty → no search |

**Parsing failures → 400** (do not execute Calendar data query): overflow, invalid signs, decimals, whitespace-padded numerics; malformed/impossible/empty dates; empty or malformed `departmentId`; unknown enums (wrong case counts); **repeated scalar** query parameters (including repeated `search`); checked pagination arithmetic.

### `departmentId` filter

Narrows the already-authorized visible set only; grants **no** additional visibility. Entries with `department_id IS NULL` do not match. Valid UUID with no matching department or no visible entries → **200** empty result (not 404).

### Search

Search `title` for every caller-visible entry; also `client_name_snapshot` only on already-visible ClientMeeting rows. Do not search description, participant names, external email, location, or hidden rows. Four-char trim; empty → no filter; max 100 scalars; escape `\`, `%`, `_`; `ILIKE ... ESCAPE '\'`.

### Range

Either bound or both; `from > to` → 400. All-day: `start_date <= to` when `to` set; `end_date >= from` when `from` set. Timed half-open UTC: `from` → date `00:00:00Z` inclusive; inclusive `to` → next UTC date `00:00:00Z` exclusive. Timed overlap: `starts_at < toExclusive`; `ends_at > fromInclusive`.

### Time phase

Single `now = TimeProvider.GetUtcNow()`; `today` = UTC date of `now`.

| Phase | Timed | All-day |
|---|---|---|
| Upcoming | `ends_at > now` | `end_date >= today` |
| Past | `ends_at <= now` | `end_date < today` |

Exhaustive and non-overlapping.

### Sort (explicit UTC)

Effective start in one set-based server-side `ORDER BY` (no session-TZ dependence; no in-memory merge/sort):

- timed → `starts_at`
- all-day → equivalent to `start_date::timestamp AT TIME ZONE 'UTC'`

Do **not** claim bare `start_date::timestamptz` is UTC. Require generated-SQL inspection proving explicit UTC. Tests must run with **≥2 PostgreSQL session time zones** and return identical order. Tie-break: `id` ASC. If EF/Npgsql cannot translate the required UTC expression, **stop** for owner review — never fall back to client evaluation.

## Shared Audit

| Constant | Value |
|---|---|
| `ModuleCode` | `Calendar` |
| `ResourceType` | `CalendarEntry` |
| `SnapshotSchemaVersion` | `1` |

### Action codes

- `CalendarEntryCreated`
- `CalendarEntryCreateDenied`
- `CalendarEntryUpdated`
- `CalendarEntryCancelled`
- `CalendarEntryArchived`
- `CalendarEntryRestored`
- `CalendarParticipantsChanged`
- `CalendarEntryManageDenied`

Denied: null snapshots, null schema version; create-denied `resource_id` null; manage-denied opaque entry id. No audit on 401 / inactive 403 / 400 / 409 / no-op / hidden 404 (R). Correlation: server UUID. Audit failure rolls back mutation.

**JSONB note:** Exact **object key sets and values** are contractual. **JSON object property order is not contractual** after JSONB round-trip. Tests compare object keys as **sets** and verify exact values. `changed_fields` array order and `active_participants` array order **remain deterministic and asserted**.

### Safe entry snapshot key set

Required keys: `entry_type`, `title`, `project_scope`, `department_id`, `client_name_snapshot`, `is_all_day`, `start_date`, `end_date`, `starts_at`, `ends_at`, `time_zone_id`, `location_type`, `status`, `created_by_employee_id`, `cancelled_by_employee_id`, `cancelled_at`, `archived_by_employee_id`, `archived_at`, `has_description`, `has_location_text`, `has_online_meeting_url`.

Never store description text, location text, URLs, URL query strings, external emails, or employee names.

### Lifecycle snapshot key set

`entry_type`, `title`, `status`, `created_by_employee_id`, `cancelled_by_employee_id`, `cancelled_at`, `archived_by_employee_id`, `archived_at`, `has_description`, `has_location_text`, `has_online_meeting_url`.

### Per-action snapshots

| Action | before | after |
|---|---|---|
| `CalendarEntryCreated` | null | Safe entry key set **plus** `active_participants` (includes auto-Organizer) |
| `CalendarEntryUpdated` | safe entry key set | safe entry key set **plus** `changed_fields` |
| `CalendarEntryCancelled` / `Archived` / `Restored` | lifecycle key set | lifecycle key set |
| `CalendarParticipantsChanged` | `{ "active_participants": [...] }` | `{ "active_participants": [...] }` |

**`changed_fields`:** approved codes only, sorted ascending ordinal: `title`, `description`, `client_name_snapshot`, `is_all_day`, `start_date`, `end_date`, `starts_at`, `ends_at`, `time_zone_id`, `location_type`, `location_text`, `online_meeting_url`. Include when normalized value changed, including redacted-only edits — never the text.

Minimized participant audit items: internals include `participant_id`, `kind: "Internal"`, `participant_role`; externals include `participant_id`, `kind: "External"` and **omit** `participant_role`. No names, employee IDs, emails, organizations.

## Time, URL, and platform rules

### Timed JSON input (RFC 3339)

Timed JSON input requires RFC 3339 with **`Z` or explicit numeric UTC offset**. Reject offset-less local timestamps. Parse as `DateTimeOffset`; normalize to UTC; respond as UTC `Z`.

### IANA time zones (Q)

Accept only recognized IANA identifiers; accept `Etc/UTC`; reject bare `UTC` and Windows-only IDs. No third-party package. Prove identical acceptance on genuine Windows and Linux. If cross-OS IANA sets diverge, stop and request package approval.

### Clock (P)

Injected `TimeProvider` only. One `GetUtcNow()` per query for phase filters.

### Online meeting URL

When present:

1. Four-character edge trim.
2. Validate absolute HTTPS URI: absolute; scheme exactly `https` (case-insensitive); nonempty host; no user-info; no control characters; no U+00A0/other whitespace in structured URL; reject `http`, relative, malformed, `javascript:`, non-HTTPS → **400**.
3. Construct validated `System.Uri`.
4. Store and return canonical `AbsoluteUri`.
5. Equality and no-op use the canonical value, not original input.
6. Recalculate Unicode-scalar count after canonicalization; if canonical exceeds **2,000** → **400** before persistence.
7. Shared Audit stores only `has_online_meeting_url`, never the URL or query string.

## Exact external-email grammar (V1)

PostgreSQL CHECK enforces trim + length + `email = lower(email)` **only**. Full syntax is **application-owned**.

### Normalization pipeline

1. Four-character edge trim (`' ','\t','\n','\r'`).
2. Empty after trim → store/treat as **null** (no further validation).
3. Reject if any character has code point `> 0x7F` (ASCII only).
4. Convert to lowercase with ordinal/invariant ASCII lowercasing (`ToLowerInvariant`).
5. Stored form must equal that lowercase result.

### Structural rules (application-owned)

- Exactly one `@`.
- Nonempty local and domain portions.
- Local portion length ≤ **64**; total length ≤ **320**.
- Local portion is **dot-atom only**:
  - Allowlisted atom characters after lowercasing: `a-z`, `0-9`, and `!#$%&'*+/=?^_`{|}~-`.
  - No leading `.`, no trailing `.`, no consecutive `..`.
- Domain is dot-separated DNS labels; **at least two** labels.
- Each label length 1–63.
- Each label: lowercase ASCII letters, digits, or internal hyphens only; cannot start or end with `-`.
- Reject display-name forms, comments, quoted local parts, IP literals, interior whitespace, Unicode address characters, and parser-dependent alternatives.

**Authority:** Do **not** use `\w`, `\d`, culture-sensitive regex, or a permissive mail-address parser (`MailAddress`, etc.) as the authority.

### Grammar

```text
AtomChar = [a-z0-9!#$%&'*+/=?^_`{|}~-]
Local    = AtomChar+(\.AtomChar+)*
Label    = [a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?
Domain   = Label(\.Label)+
Full     = ^Local@Domain$
```

### Algorithm

1. Trim → empty ⇒ null.
2. If any non-ASCII ⇒ 400.
3. `lower = value.ToLowerInvariant()`.
4. If `lower.Length > 320` ⇒ 400.
5. Split on `@` into exactly two parts; else 400.
6. If `local.Length` is 0 or `> 64` ⇒ 400.
7. Match `local` against `^AtomChar+(\.AtomChar+)*$` with `RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture` (or equivalent character-by-character walk).
8. Match `domain` against `^Label(\.Label)+$` with the same options; each label length ≤ 63 (bounded by the Label pattern).
9. Persist `lower`.

Duplicate external comparison uses canonical lowercase email + canonical display + organization names.

## Concurrency and no-op

- Guid `row_version` rotates on real mutate only.
- Validate → token compare → **409 if stale** → no-op detect → mutate.
- Stale + value-equivalent body → **409** (stale evaluated before no-op).
- Value-equivalent replacement with matching token → **200** without rotating token or writing audit.
- Entry + participants + audit one `SaveChangesAsync`; audit failure rolls back.
- Parent token serializes concurrent participant PUTs with last-Organizer guard.
- Hard delete: never `Remove`/`RemoveRange` on Calendar aggregates; soft-remove / status only; central DbContext delete guard covers the three Calendar aggregates.

## Migration gate

After this decision is **Accepted / owner-ratified** (and the Calendar physical/constraints packet is ratified):

1. `InitialInternalFoundation` — unchanged
2. `AddSharedAuditFoundation` — unchanged
3. `AddEmployeeProfiles` — unchanged
4. **`20260909194410_AddCalendarEntries`** — **implemented** — tables, exact CHECKs (including chronology + email lower), indexes, FKs

Post-migration inventory: **4 migrations / 4 designers / 1 snapshot / 1 DbContext / 1 central stream**.

Do **not** rewrite or regenerate existing migrations or designers. Apply only to disposable test/smoke-test PostgreSQL containers. No silent triggers.

## Validation gates summary

Implementation after ratification must cover:

- Every create/view/manage matrix cell; Head/Events/committee loss; active internal participants gain ClientMeeting view but not manage; removed participants and unrelated employees remain hidden; identical 404; no hidden data in totals/filters/search/`departmentId`/pagination/participants.
- Every type-specific POST property rule; every PATCH representation/location transition; type-inapplicable null properties → 400; exact list/detail DTO allowlists and JSON-null convention.
- Hard-delete guard coverage for Calendar types; tracked `Deleted` fails; services never `Remove`/`RemoveRange`.
- URL HTTPS accept and reject matrix; canonical `AbsoluteUri` no-op; post-canonical 2000 cap; audit omits URL.
- Email grammar every positive/negative boundary; PG CHECK trim/length/lower only; app syntax ownership not mislabeled as DB constraint.
- Case-sensitive query parsing; repeated scalars → 400; range/phase; **explicit UTC sort under ≥2 session time zones**; generated SQL inspection.
- Participant role-change history; limits 199/200 create, 200/201 PUT, 100/101 externals; order-insensitive no-op; PUT/PATCH only Scheduled.
- Audit key **sets** and values; JSONB object-order independence; deterministic `changed_fields` / `active_participants` array order; rollback on audit failure.
- Chronology CHECK boundaries; direct PG only for real CHECKs/FKs/uniques; service/API for application-owned cross-row rules.
- Platform: RFC 3339 parser; IANA Windows+Linux; FK RESTRICT; fresh + upgrade migrate; pending-model; Host 401; forged headers; MTP full solution; Release zero warnings; format + Git whitespace; NuGet vuln; frontend-source integrity; disposable cleanup; **PostgreSQL suite ×3** before commit gate.

## Consequences

- Calendar physical tables, CHECKs, indexes, FKs, API contracts, audit codes, and enforcement-boundary honesty in this record remain the ratified target; Calendar backend implementation is **complete**.
- Migration `20260909194410_AddCalendarEntries` is **implemented** under Accepted / owner-ratified status.
- Recurrence remains deferred from Calendar V1.
- Meeting Details is governed by Accepted D-010 and is **implemented** in the current branch increment; it was not part of the Calendar migration `20260909194410_AddCalendarEntries`. D-009 Calendar decisions A–S are unchanged.
- Agents must not silently add Calendar triggers or rewrite published migration history. Participant-derived ClientMeeting visibility is limited to active internal participant rows under D-049.
- Architecture migration-count tests for the Calendar increment used inventory **4 / 4 / 1 / 1 / 1**; Shared Audit writer includes a Calendar branch without breaking Profiles. Meeting Details adds a later central migration under D-010.

## Deferred items

- Recurring series
- Tasks auto-creation from Calendar/action items
- Calendar sync; Google/Microsoft connectors; notifications; ICS
- Frontend Calendar UI
- Real Cloudflare Access adapter ownership (remains another contributor)
- Cancellation-reason column
- Third-party time-zone packages
- Silent DB triggers for application-owned cross-row rules
- Hard delete of Calendar aggregates
- Public-site overlap (none authorized)

## Links

- [`PHYSICAL_DATA_MODEL.md`](../PHYSICAL_DATA_MODEL.md) — Calendar physical section (Accepted / owner-ratified; implemented)
- [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](../DATABASE_CONSTRAINTS_AND_INDEXES.md) — Calendar constraints/indexes section (Accepted / owner-ratified; implemented); exact CHECK SQL inventory
- [`MODULE_OWNERSHIP.md`](../MODULE_OWNERSHIP.md) — Calendar table write ownership
- [`MIGRATION_STRATEGY.md`](../MIGRATION_STRATEGY.md) — additive `20260909194410_AddCalendarEntries` ordering (implemented)
- [`IMPLEMENTATION_SEQUENCE.md`](../IMPLEMENTATION_SEQUENCE.md) — Calendar checkpoint after Profiles (implemented)
- [D-005 Calendar and Meeting visibility](D-005-CALENDAR-AND-MEETING-VISIBILITY.md)
- [D-007 Internal database and migration boundary](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md)
- [D-008 Profiles V1 photograph and skills deferral](D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md)
- [`features/06-calendar/README.md`](../../../features/06-calendar/README.md) — coordination only; normative rules remain this decision and Locked docs

---

## Appendix A — Exact CHECK SQL (Accepted)

Exact SQL enumerated here and in [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](../DATABASE_CONSTRAINTS_AND_INDEXES.md) § Calendar (**Accepted / owner-ratified**). Expressions are null-safe under PostgreSQL three-valued CHECK semantics.

### `calendar_entries`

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

### Participant CHECKs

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
