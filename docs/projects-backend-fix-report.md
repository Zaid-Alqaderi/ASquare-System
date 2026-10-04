# Projects module — backend completion & bug fixes

Branch `integration/internal-system`. Nothing committed. Backend Host restarted fresh at the end and left running
on `:8080`.

## Root cause of "This item no longer exists or is not visible to you"

Another concurrent session had already built most of the Projects Application/Api layer (`IProjectsQueryService`/
`IProjectsCommandService`, `DatabaseProjectsQueryService`/`CommandService`, all the per-project endpoints) while I
was doing the earlier frontend/scripts work — but **`GET /api/v1/projects` (the list endpoint) was never added**.
`/work/projects` calls exactly that, got a routing 404, and the frontend's generic 404 handler produced the message
you saw. Confirmed before touching anything: `curl http://localhost:8080/api/v1/projects` → 404. After the fix,
same call → 401 (reaches auth, as it should) unauthenticated, `200` with real data authenticated.

## What was added

- **`GET /api/v1/projects`**, end to end: `ProjectListQuery`/`ProjectListResultDto` (Projects.Application),
  the route + query-string parsing (Projects.Api), and `DatabaseProjectsQueryService.ListAsync` — CEO/global
  Administration see every project, everyone else only the ones they hold an active membership on. Also extended
  `ProjectSummaryDto` with `departmentId`/`createdBy`/`archivedAt` (the columns from the `AddProjectOwnershipAndArchiving`
  migration, missing from the DTO), and added real initials computation (`ProjectPersonRefDto.Initials` was always
  `null` before).
- **Cross-module read for Board/Calendar tabs**: `TaskDetailDto`/`TaskListQuery`/`TaskCreateDocument` gained
  `ProjectId`/`ColumnId`/`Position` (all additive, defaulted, so nothing existing broke), and `RepositoryFileListQuery`/
  `RepositoryFileDetailDto` gained `ProjectId`, both mirroring the domain columns that already existed. `GET /api/v1/tasks`
  and `GET /api/v1/files` both take a `projectId` filter now.
- **A real authorization gap, fixed**: a project member with no personal task assignment could not see their
  project's other tasks through TaskManagement's own visibility rule (personal assignment, department-head scope,
  or CEO/Administration only — nothing project-aware). Extended `DatabaseTaskManagementQueryService.ListAsync`
  (only when a `projectId` filter is given) and `GetByIdAsync` with an additional grant: an active member of that
  project sees the whole board, not just their own cards. Scoped narrowly — an unfiltered task list never widens.
  Covered by a new automated test (below), not just manual verification.
- **Audit trail** (AGENTS.md §5: "sensitive operations record actor, target, time and relevant before/after state"):
  `DatabaseProjectsCommandService` wrote no Shared Audit events at all. Added `ISharedAuditEventWriter`,
  `ProjectsAuditCodes.cs`, `ProjectsAuditSnapshots.cs`, and `SharedAuditProjectsSnapshotValidator.cs` (matching every
  other module's pattern: an explicit per-action, per-field allowlist — a project's free-text `name` is never written
  to a snapshot, only that "name" changed). All three mutations (rename, remove member, move card) now write one.
- **Frontend**: `useProjectBoard`'s quick-add now calls the real `POST /api/v1/tasks` (there is no Projects-owned
  "create card" endpoint — D-034 makes TaskManagement the sole writer of `tasks`) with `projectId`/`columnId`/
  `position` set, self-assigning the caller and defaulting a one-week-out deadline in a real IANA zone (TaskManagement
  requires ≥1 assignee and a real timezone — both discovered by testing, see below). The now-fully-dead
  `projectsApi.createCard`/`ProjectCreateCardInput`/`API_PATHS.projects.createCard` were removed.

## Three real bugs found and fixed by testing against the live backend, not just building it

Manual curl testing against a real authenticated session (see Verification) caught three bugs that a clean compile
did not:

1. **`SharedAuditEventWriter` rejected `ModuleCode: "Projects"`** with `ArgumentException: Unsupported Shared Audit
   module code` — every module must be registered in an explicit allowlist; Projects wasn't. First rename attempt:
   HTTP 500.
2. **The audit event was silently dropped even after fixing (1)**: `RenameAsync`/`RemoveMemberAsync`/`MoveCardAsync`
   called `SaveChangesAsync()` for the mutation, *then* `auditWriter.AppendAsync(...)` — which only adds to the EF
   change tracker, it does not save. The audit row was never persisted, silently, no error. Fixed by adding the audit
   event to the tracker *before* the one `SaveChangesAsync` call, so both commit together (matches TaskManagement's
   own ordering, which I'd gotten backwards).
3. **`FormatInstant`'s timestamp didn't match the audit validator's strict parser**: `"...FFFFFFFK"` (uppercase F)
   trims trailing zero fractional digits; `SharedAuditJsonPrimitives.EnsureNullableUtcInstant` requires an exact
   7-digit match. Any timestamp whose microseconds happened to end in zero failed validation with a 500. Fixed to
   `"...fffffff'Z'"` (exact 7 digits). **Note:** `TaskManagementAuditSnapshots.FormatInstant` uses the identical
   uppercase-F pattern and may have the same latent, timing-dependent bug — flagging it, not fixing it (different
   module, out of this task's scope).

Also discovered by testing (not bugs, real backend rules the frontend now respects): TaskManagement requires **at
least one assignee** at creation, and rejects a bare `"UTC"` **timezone id** ("use 'Etc/UTC'") — both are why the
board's quick-add now self-assigns and picks a real IANA zone (see above).

## Verification

- Every touched project builds clean (0 warnings/errors): Projects.Api, Projects.Application, TaskManagement.Api,
  FilesRepository.Api, central Persistence, the Host.
- Full regression: TaskManagement.UnitTests 21/21, FilesRepository.UnitTests 37/37, ArchitectureTests 26/26,
  **PostgreSqlIntegrationTests 326/326** (323 pre-existing + 3 new, 1 unrelated pre-existing skip),
  FunctionalTests 478/479 in the full run (1 flaky, unrelated `WebsiteMainPanelApiTests` concurrency test —
  confirmed by re-running it alone: passes 12/12; nothing here touches Website/MeetingBooking code).
- Frontend: `tsc --noEmit` clean, `next build` clean, `npm test` 88/89 (1 pre-existing failure in
  `chat.parse.test.ts`, confirmed via `git diff` to be another session's uncommitted, unrelated, currently-broken
  Chat work — not something this task touched or introduced).
- **New test file**: `tests/A.Square.InternalSystem.PostgreSqlIntegrationTests/ProjectsBackendTests.cs` (3 tests,
  in-process against the real services, no HTTP needed) — the list endpoint's CEO/member/outsider visibility, the
  project-member task-visibility grant (with an explicit check that an unfiltered list does *not* widen), and that
  all three mutations persist a Shared Audit event.
- **Live, end-to-end, no fixtures**: got a real session via `scripts/verify-backend-auth.sh`'s auth chain (seeded
  dev admin, real MFA TOTP, real cookies) and drove the actual HTTP API: list, overview, board, docs, files,
  members, chat, task list with `projectId`, task creation with board placement, move-card, rename, remove-member —
  every one against the real Host, real Postgres, confirmed correct in the database directly (`shared_audit_events`,
  `project_members.removed_at`, the renamed project's `overview` response) after each call.

## Known, deliberately out-of-scope gaps

- Task creation via the board's quick-add uses TaskManagement's general "can create a task" authority, not a
  project-membership-specific check — a project Viewer/Member could add a card if they otherwise satisfy
  TaskManagement's own create rule. Not addressed; would need cross-module authorization work beyond this task.
- `TaskManagementAuditSnapshots.FormatInstant`'s same uppercase-F pattern (flagged above, not fixed — different
  module).
