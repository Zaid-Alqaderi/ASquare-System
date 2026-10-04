# Reports and Private Notes

Implementation reference for [D-047](decisions/D-047-REPORTS-AND-PRIVATE-NOTES.md), as amended by [D-048](decisions/D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md).

## User experience

- `/work/reports` is available to every active employee. It contains My reports, an authority-sensitive Review inbox, the report editor, submission/review history, and private attachment upload/download.
- `/work/notes` is available to every active employee. It contains personal create/edit/archive/restore workflows. Notes never appear in another user's list or detail response.
- Both workspaces appear under Work in the sidebar and as dashboard cards. The Reports card displays the caller's pending review count only when the caller can review.

## Report routing and lifecycle

| Author authority | Recipients resolved at submission time |
|---|---|
| Employee | Active Head of the author's active department |
| Head of Department | Active global Administration role holders and active CEO |
| Global Administration role or Administration Committee member | Active CEO |
| CEO | Active global Administration holders, then active Heads, then regular active Employees |

The lifecycle is `Draft → Submitted → Approved` or `Submitted → Returned → Submitted`. Draft and Returned content/attachments are author-editable. Submitted and Approved content is immutable. Returning requires a comment and immediately reopens the report. For CEO-authored reports, every recipient in the current stage must approve before the report advances to the next populated stage. Each submission or downward-stage advance increments `submission_number` and appends new recipient rows; prior decisions remain queryable in detail history.

Visibility is author, any assigned current/historical recipient, or CEO. Review authority is narrower: only the current pending recipient row permits a decision. The server resolves authority and routing from active Organization data.

## HTTP API

### Reports

- `GET /api/v1/reports/capabilities`
- `GET /api/v1/reports?view=mine|inbox&status=...&page=...&pageSize=...`
- `POST /api/v1/reports` — `{ title, body }`
- `GET /api/v1/reports/{id}`
- `PATCH /api/v1/reports/{id}` — `{ rowVersion, title, body }`
- `POST /api/v1/reports/{id}/submit` — `{ rowVersion }`
- `POST /api/v1/reports/{id}/review` — `{ rowVersion, decision, comment? }`
- `POST /api/v1/reports/{id}/attachments` — multipart `file`, `rowVersion`
- `GET /api/v1/reports/{id}/attachments/{attachmentId}/download`

### Notes

- `GET /api/v1/notes?includeArchived=...&page=...&pageSize=...`
- `POST /api/v1/notes` — `{ title, body }`
- `GET /api/v1/notes/{id}`
- `PATCH /api/v1/notes/{id}` — `{ rowVersion, title, body }`
- `POST /api/v1/notes/{id}/archive` — `{ rowVersion }`
- `POST /api/v1/notes/{id}/restore` — `{ rowVersion }`

All endpoints require an authenticated, linked, active employee. Unknown or inaccessible owner-private resources return 404. Stale row versions return 409; invalid lifecycle transitions return 422.

## Persistence and ownership

Migration `20261002025953_AddReportsAndPrivateNotes` adds `internal.reports`, `internal.report_recipients`, `internal.report_attachments`, and `internal.personal_notes`. Additive migration `20261002193015_ExtendReportRecipientCascade` permits the `Employee` recipient stage. Identifiers are UUIDs, instants are `timestamptz`, historical foreign keys are restrictive, and editable roots use UUID row versions. Named constraints enforce normalized nonblank text, status catalogs, submission numbers, decision/review pairs, chronology, and one reviewer per submission. Named indexes support author lists, reviewer inboxes, note owner/archive lists, attachment ordering, and unique stored-object use.

Reports owns its three business tables; Notes owns `personal_notes`; File Storage owns `stored_file_objects`. Report upload reuses the repository upload policy, scanner, object store, stored-object registration, clean-only download, and compensating object deletion. Object keys are private `reports/{reportId}/{attachmentId}` keys, not Files Repository entries.

Successful mutations append privacy-safe Shared Audit events without report bodies, comments, note text, filenames, or content snapshots.

## Validation

- Architecture tests pin the contributor catalog, central migration stream, table count, and module boundaries.
- Functional tests cover owner-only notes, archive/restore, stale concurrency, cross-user denial, upward routing, cross-department denial, return/resubmit/approve history, and the CEO-to-Administration-to-Heads-to-Employees cascade.
- PostgreSQL integration assertions pin the four tables and their critical named keys, checks, indexes, and foreign keys.
- `dotnet build A.Square.InternalSystem.slnx`, the .NET test suites, `npm test`, and `npm run build` are the release verification commands.
