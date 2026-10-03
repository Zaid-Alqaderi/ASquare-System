# D-047 — Reports and Private Notes

- Status: **Accepted / owner-directed implementation**
- Date: 2026-10-02
- Owner: Reports (report, recipient and attachment tables); Notes (personal-note table); File Storage (`stored_file_objects`)
- Related: [D-006](D-006-CEO-AUTHORITY-AND-PRIVACY.md), [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-014](D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md), [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md)
- Amended by: [D-048](D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md), which supersedes the CEO terminal-submission rule and adds downward cascade recipients.

## Context and owner direction

The owner directed two dedicated-internal features:

1. Reports that an employee submits upward through the company hierarchy, with review and private file attachments.
2. Private personal notes visible only to their owner.

The owner confirmed this hierarchy and lifecycle on 2026-10-02:

- Employee → active Head of the employee's active department.
- Head → active global `Administration` role holders plus the active CEO.
- Administration or another Administration Committee member → active CEO.
- Reviewers approve or return with a comment.
- Draft and returned reports are editable; submitted and approved reports are immutable.
- Notes are owner-only and support archive/restore and optimistic concurrency.

## Decision

### Reports behavior

- Every active employee may create and submit a draft. CEO-authored reports use the downward cascade defined by D-048.
- A report has a required title (1–255 Unicode scalar values) and body (1–20,000 Unicode scalar values), canonical-edge trimmed.
- Submission resolves recipients from current trusted Organization data. Client-selected recipients, roles, departments and scopes are forbidden.
- A regular employee requires an active department and one active matching Head. A Head submits to every active global Administration holder and the active CEO. An Administration holder or non-Head Administration Committee member submits to the active CEO.
- Each submission creates immutable recipient/history rows with an incremented submission number. Earlier reviews are retained.
- Any assigned reviewer may return the report; the report becomes `Returned` immediately. A return comment is required.
- Approval is complete only after every assigned recipient for the current submission approves. Approval comments are optional.
- The author may edit only `Draft` or `Returned` reports. Reviewers may review only a current `Submitted` report assigned to them. CEO may view every report but reviews only reports assigned through the hierarchy.
- Authors and assigned reviewers may view a report. The CEO has the ordinary business-authority view override. Unauthorized direct identifiers return indistinguishable `404`.
- UUID `row_version` protects report edits, submission, attachment addition and review. Stale tokens return `409`.
- Reports are retained; there is no hard-delete endpoint.

### Report attachments

- Attachments are private report resources, not Files Repository files.
- Reports owns `report_attachments`; File Storage remains the sole writer of `stored_file_objects`.
- Attachments may be added only by the author while the report is `Draft` or `Returned`.
- The existing File Storage/Files Repository upload policy applies: private storage, 100 MiB maximum, explicit extension/MIME allow-list, signature checks, SHA-256, malware scan, Clean-only availability, backend streaming, no public/SAS URLs, and compensating object deletion on database failure.
- Any caller authorized to view the report may download its clean attachments. Storage coordinates, SHA-256 and provider credentials are never returned.

### Private Notes behavior

- Every active employee may create, list, view, edit, archive and restore only their own notes.
- A note has a required title (1–255 Unicode scalar values), required body (1–20,000 Unicode scalar values), timestamps, archive metadata and UUID `row_version`.
- Owner scope is always derived from the authenticated employee. Supplying or filtering by another owner is unsupported.
- Missing and other-owner identifiers are indistinguishable `404`. CEO, roles, committee membership and permissions do not override note privacy.
- Archive is soft; default lists exclude archived notes and `includeArchived=true` includes only the caller's own archived notes.
- There is no hard-delete endpoint.

## API

Reports route group: `/api/v1/reports`.

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/capabilities` | Caller UI capabilities (`canCreate`, `canSubmit`, `canReview`) |
| `GET` | `?view=mine|inbox&status=&page=&pageSize=` | Author outbox or assigned-review inbox |
| `POST` | `/` | Create draft |
| `GET` | `/{reportId}` | Authorized detail with immutable recipient/review history and attachments |
| `PATCH` | `/{reportId}` | Author edits draft/returned report |
| `POST` | `/{reportId}/submit` | Resolve hierarchy and submit/resubmit |
| `POST` | `/{reportId}/review` | Assigned reviewer approves or returns |
| `POST` | `/{reportId}/attachments` | Multipart author upload (`file`, `rowVersion`) |
| `GET` | `/{reportId}/attachments/{attachmentId}/download` | Authorized private stream |

Notes route group: `/api/v1/notes`.

| Method | Route | Purpose |
|---|---|---|
| `GET` | `?includeArchived=&page=&pageSize=` | Owner-only list |
| `POST` | `/` | Create note |
| `GET` | `/{noteId}` | Owner-only detail |
| `PATCH` | `/{noteId}` | Owner-only update |
| `POST` | `/{noteId}/archive` | Soft archive |
| `POST` | `/{noteId}/restore` | Restore |

All JSON mutation bodies are strict allow-lists. Report create accepts `title`, `body`; update accepts `rowVersion`, `title`, `body`; submit accepts `rowVersion`; review accepts `rowVersion`, `decision`, `comment`. Notes create accepts `title`, `body`; update accepts `rowVersion`, `title`, `body`; lifecycle accepts `rowVersion`.

## Physical model (`internal` schema)

### `reports`

| Column | Type | Rule |
|---|---|---|
| `id` | `uuid` | PK |
| `author_employee_id` | `uuid` | FK → employees, RESTRICT |
| `title` | `varchar(255)` | Canonical trimmed, nonempty |
| `body` | `varchar(20000)` | Canonical trimmed, nonempty |
| `status` | `varchar(16)` | `Draft`, `Submitted`, `Returned`, `Approved` |
| `submission_number` | `integer` | `>= 0`; Draft starts at zero |
| `created_at`, `updated_at` | `timestamptz` | UTC; chronological |
| `submitted_at`, `completed_at` | `timestamptz` null | Lifecycle-consistent |
| `row_version` | `uuid` | Optimistic concurrency |

Indexes: `ix_reports_author_updated_at`, `ix_reports_status_updated_at`.

### `report_recipients`

| Column | Type | Rule |
|---|---|---|
| `id` | `uuid` | PK |
| `report_id` | `uuid` | FK → reports, RESTRICT |
| `submission_number` | `integer` | `> 0` |
| `reviewer_employee_id` | `uuid` | FK → employees, RESTRICT |
| `recipient_kind` | `varchar(24)` | `DepartmentHead`, `Administration`, `CEO`, `Employee` |
| `decision` | `varchar(16)` | `Pending`, `Approved`, `Returned` |
| `comment` | `varchar(4000)` null | Required for Returned |
| `assigned_at`, `reviewed_at` | `timestamptz` | UTC; reviewed pair matches decision |

Unique: `ux_report_recipients_submission_reviewer` (`report_id`, `submission_number`, `reviewer_employee_id`). Index: `ix_report_recipients_reviewer_decision_assigned_at`.

### `report_attachments`

| Column | Type | Rule |
|---|---|---|
| `id` | `uuid` | PK |
| `report_id` | `uuid` | FK → reports, RESTRICT |
| `stored_file_object_id` | `uuid` | FK → stored_file_objects, RESTRICT; unique |
| `original_file_name` | `varchar(255)` | Validated metadata only |
| `uploaded_by_employee_id` | `uuid` | FK → employees, RESTRICT |
| `uploaded_at` | `timestamptz` | UTC |

Indexes: `ix_report_attachments_report_uploaded_at`; unique `ux_report_attachments_stored_object`.

### `personal_notes`

| Column | Type | Rule |
|---|---|---|
| `id` | `uuid` | PK |
| `owner_employee_id` | `uuid` | FK → employees, RESTRICT |
| `title` | `varchar(255)` | Canonical trimmed, nonempty |
| `body` | `varchar(20000)` | Canonical trimmed, nonempty |
| `created_at`, `updated_at` | `timestamptz` | UTC; chronological |
| `archived_at` | `timestamptz` null | Soft archive |
| `row_version` | `uuid` | Optimistic concurrency |

Index: `ix_personal_notes_owner_archived_updated_at` (`owner_employee_id`, `archived_at`, `updated_at DESC`).

## Ownership, audit and migration

- Reports solely writes `reports`, `report_recipients`, and `report_attachments`.
- Notes solely writes `personal_notes`.
- File Storage solely writes `stored_file_objects`; Reports uses its application contract.
- Shared Audit records report create/edit/submit/review/attachment operations and note create/edit/archive/restore. These events carry module, action and resource identifiers without before/after snapshots, so report/note bodies, titles, comments, filenames, hashes and storage coordinates never enter the audit payload.
- Central Persistence owns cross-module FKs and implements the command/query services. Mapping-only `Reports.Persistence` and `Notes.Persistence` contributors follow D-016.
- One additive migration, `AddReportsAndPrivateNotes`, follows `20261002020128_AddCareersManagementPermission`. No earlier migration is modified.

## Frontend

- Routes: `/work/reports` and `/work/notes`.
- Both appear for every active employee in the Work navigation and dashboard.
- Reports shows a review inbox only when capabilities report `canReview`; CEO submissions start the downward cascade defined by D-048.
- Notes never exposes another employee selector or owner identifier.
