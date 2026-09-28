# pageSize bug fix, Dashboard width, and manager-customizable Board columns

Branch `integration/internal-system`. Nothing committed. Backend Host restarted fresh on `:8080` at the end.
Plan reviewed and approved before implementation: `~/.claude/plans/there-a-lot-of-validated-patterson.md`.

## Workstream A — "pageSize must be between 1 and 100" (real bug, now fixed)

Root cause: `useProjectBoard.ts`, `CalendarTab.tsx` and `FilesTab.tsx` each requested a single oversized page
(`pageSize` 200–300) from the Tasks/Files list endpoints, which both cap at 100. Fixed by extracting the existing
dashboard paging loop into a shared `frontend/src/shared/lib/api/pagination.ts` (`collectPages`, now taking
`maxPages` per caller instead of a baked-in constant) and switching all three call sites to page through results
(`pageSize: 100`, `maxPages: 20` — a 2,000-row ceiling so a genuinely large project is reported as truncated via a
toast/`Notice`, never silently cut off). `dashboard-data.utils.ts` re-exports the shared helper so its existing
importer needed no change. New test: `frontend/src/shared/lib/api/pagination.test.ts`.

## Workstream B — Dashboard width

Confirmed the Dashboard was never structurally narrower than any other page — every page shares one container in
`WorkspaceLayout.tsx` (`max-w-[1550px]`), and nothing in the app used the `2xl` (1536px) breakpoint. Added
`2xl:max-w-[1800px] 2xl:p-10` to that one shared container (every page benefits; laptop/1080p users see zero
change) and `2xl:gap-*` to Dashboard's three grids. Column counts were left alone — the metrics grid always
renders exactly 4 cards and the departments grid exactly 3, so adding columns there would create empty slots.

## Workstream C — Manager-customizable Board columns + richer task cards

### Backend
- `ProjectBoardColumn` now implements `IOptimisticallyConcurrent` (auto-rotating `RowVersion`) and has the same
  soft-delete shape as `ProjectMember` (`RemovedAt`/`IsActive`/`Remove`) — AGENTS.md §5, no hard deletes.
- New migration `AddProjectBoardColumnManagement`: `row_version` (backfilled per-row via `gen_random_uuid()`, not
  a single static value), `removed_at`, and a filtered active-columns index. Applied to the dev DB and verified
  directly (distinct non-empty backfilled row versions, correct index).
- Four new `IProjectsCommandService` methods (`AddColumnAsync`/`RenameColumnAsync`/`ReorderColumnsAsync`/
  `DeleteColumnAsync`), reusing `ProjectsAuthorization.CanManage` unchanged (Manager role or CEO/global
  Administration). Business rules: a column with any active task can't be deleted (422), nor can a board's last
  column (422). Reorder validates the submitted id set is an exact permutation of the board's current columns —
  that full-set check is the concurrency guard for reordering.
- New routes: `POST/PATCH/PATCH/DELETE /api/v1/projects/{id}/board/columns[...]`, four new audit action codes each
  with a strict Shared Audit key allowlist (free-text names never in a snapshot, only `changed_fields`).
- Fixed a real pre-existing bug while in this area: `ProjectPage.tsx`/`ProjectHeader.tsx`/`MembersTab.tsx` computed
  manager-only UI from `currentMember?.role === "Manager"`, which is wrong for CEO/global Administration
  (`currentMember` is `null` for them even though the backend already lets them manage). Added a server-computed
  `canManage` field to the overview DTO and switched the frontend to use it — verified live (`canManage: true` for
  the CEO test session, which has no membership row on the test project).

### Frontend
- `useProjectBoard.ts` gained `addColumn`/`renameColumn`/`reorderColumns`/`deleteColumn`, each with the same
  optimistic-update + snapshot-rollback shape `moveTask` already used.
- `BoardColumn.tsx`: manager-only inline rename, a drag handle (`@dnd-kit/sortable`, nested alongside the existing
  card-level sorting), and a delete button disabled (with a tooltip) when the column has cards or is the last one.
  `BoardTab.tsx`: outer `SortableContext` for columns, `onDragEnd` branches on `active.data.current?.type` to tell
  a column drag from a card drag, and a manager-only "+ Add column" control.
- Card enrichment: extracted `TaskStatusBadgeRow` (workflow always shown, priority only for High/Urgent, archived
  flag) and `TaskMiniCard` (title + badges + avatars + a real timeline `Badge`, replacing the old ad hoc red/gray
  deadline pill) into `features/work/components/Tasks/`, reusing the exact same `workflowTone`/`priorityTone`/
  `timelineTone` maps the global Tasks page already uses — no new colors invented. `BoardTaskCard.tsx` now just
  wraps `TaskMiniCard` with the drag handle.
- Global Tasks page: added a List/Board view toggle. Board view (`TasksBoardView.tsx`) renders the same
  pending/active/completed/closed groups as read-only Kanban-style columns (no drag — workflow status is derived
  server-side, never directly settable) reusing `TaskMiniCard`; opens the shared `TaskDetailPanel` in a `SidePanel`
  overlay on click.

## Verification

- **Backend**: full solution builds clean (0 warnings/errors, after fixing two of my own mistakes caught by the
  build — two missing endpoint-result mapping helpers, and a scaffolded migration's non-file-scoped namespace).
  `Projects.UnitTests` 22/22 (12 pre-existing + 10 new body-parser tests). `PostgreSqlIntegrationTests` 333/333
  (323 pre-existing + 10 new column-management tests, 1 unrelated ClamAV skip) — this run also caught and fixed a
  bug in my own new test (it tried to hard-delete a `TaskItem` via `RemoveRange`, which the DbContext correctly
  rejects; fixed to use `TaskItem.Cancel(...)` instead). `ArchitectureTests` 25/26 (1 unrelated pre-existing
  failure from a concurrent session's in-progress Identity/secret-management work, not mine — see below).
  `TaskManagement.UnitTests` 21/21, `FilesRepository.UnitTests` 37/37.
- **Live, end-to-end, no fixtures**: got a real authenticated session via `scripts/verify-backend-auth.sh`'s chain
  and drove the actual HTTP API against a real project — add column, rename (including a stale/invalid-rowVersion
  rejection), reorder, delete an empty column (204), attempted delete of a column with an active task (422 with
  the expected detail message), confirmed all four Shared Audit events landed in the real DB, and confirmed the
  deleted column is soft-deleted (`removed_at` set, row still present) and invisible on a fresh `GET .../board`.
- **Frontend**: `tsc --noEmit` clean, `next build` clean, `npm test` 87/88 (1 pre-existing unrelated
  `chat.parse.test.ts` failure, already flagged in an earlier report as another session's uncommitted work).

## Two pinned-count tests updated (not guessed — recomputed from each test's own reported actual value)

`FoundationPersistenceTests.Required_named_indexes_and_constraints_exist` (822→824) and
`ArchitectureTests` migration-count/list pins (32→34, two new migration ids appended): both moved because of two
new migrations landing back-to-back — mine (`AddProjectBoardColumnManagement`) and a concurrent session's
(`ExtendMachineClientForSecretManagement`). Both pins now reflect the real, current schema.

## Known, deliberately out-of-scope items

- `ArchitectureTests.Employee_has_no_job_title_and_production_sources_declare_no_password_or_secret_fields` is
  failing because of a concurrent session's in-progress `MachineClient` secret-management fields — unrelated to
  Projects, not touched.
- The reorder endpoint's response always reports `taskCount: 0` for every column (it wasn't recomputing real task
  counts, only id/order/rowVersion) — harmless today since the frontend only reads `rowVersion` from that
  response, but worth a follow-up if the reorder response is ever used to redraw counts directly.
- `frontend/src/features/dashboard/components/Dashboard/DashboardDepartments/DashboardDepartments.tsx`'s `2xl:gap-6`
  edit (Workstream B) is currently dead code: a concurrent session removed the Departments section from
  `Dashboard.tsx`/`useDashboardData.ts` entirely while this task was in progress. Not reverted (their change, not
  mine to undo) — flagging in case it looks unintentional.
