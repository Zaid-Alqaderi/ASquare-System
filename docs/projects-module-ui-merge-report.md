# Projects module / `/work/projects` UI merge — report

Branch `integration/internal-system`. Nothing committed.

## Migration name

**`20260927160347_AddProjectOwnershipAndArchiving`** (migration 7 in the `InternalSystemDbContext` stream). Adds to
`internal.projects`: `department_id uuid NULL` (FK `fk_projects_department → departments.id`, reuses Organization's
existing `Department` entity, no new table), `created_by uuid NOT NULL` (FK `fk_projects_created_by → employees.id`,
no default — confirmed `internal.projects` had 0 rows before generating it, so there was nothing to backfill),
`archived_at timestamptz NULL`. Full backend verification: build 0 warnings/0 errors, `has-pending-model-changes`
clean, ArchitectureTests 26/26, PostgreSqlIntegrationTests 322/323 (1 pre-existing skip), 0 failures.

## Decision record filename

**`docs/internal-system/decisions/D-041-PROJECTS-MODULE-UI-MERGE.md`**, superseding D-040 (marked superseded at the
top of D-040's own file). `MODULE_OWNERSHIP.md` updated: the Projects row, the new migration, and the Calendar
cross-reference.

**Flagging, as instructed by AGENTS.md §1 for a locked-document conflict, not resolving it myself:** AGENTS.md §8
still says a Calendar `Project` entry is "not a project-management feature... do not add project status, budgets,
members, files, tasks." `/work/projects` now shows exactly that, for the *schema-backed* module — `calendar_entries`
and D-009 themselves are untouched, but the UI conflict is real and AGENTS.md itself was not edited. D-041 documents
this explicitly as open; it needs an owner call (amend AGENTS.md, or accept the conflict as intentional).

## `ProjectDrawer` — zero remaining references

Deleted `features/work/components/Projects/ProjectDrawer.tsx`. `grep -rln "ProjectDrawer" src` now returns only
`shared/components/ui/SidePanel.tsx`, and that is a comment noting its retirement, not an import or a component
reference — `grep -rn "^import.*ProjectDrawer"` (or any code reference) is empty. Its only real consumer,
`Projects.tsx`'s row-click handler, was replaced with `router.push('/projects/' + id)` in the same change, so
nothing needed a second pass to find a dangling import. Nothing else in `components/Projects` was deleted (`ProjectCard`,
`ProjectRoadmap`, `projects.utils.ts` were rewritten in place, not removed, per instruction).

## `/work/projects`

Fetches `api.projects.list(...)` (new `GET /api/v1/projects`, same provisional-endpoint pattern as `/projects/[id]`)
instead of `api.calendar.list({ filter: "Projects" })`. Renders department (`seededDepartmentLabel`), owner,
status/archived state (status chip color-matched to the shared `Badge` tones used on `/projects/[id]`'s header), and
dates, from real `ProjectSummary` fields. Row click and roadmap-bar click both navigate to `/projects/{id}`.
"New project" is disabled with an explanatory tooltip rather than left pointing at the old Calendar-entry creation
flow, which would now write data invisible to this list — there is still no create endpoint for the schema-backed
module (documented as a gap in both D-040 and D-041).

## Part 5 — shared components reused vs. wrapped

| Tab | Real data source | Shared component | How |
|---|---|---|---|
| **Board** | `api.tasks.list({ projectId })` — real `TaskManagement.Tasks` rows (`tasks.project_id`/`column_id`/`position`, added by the earlier `AddProjectLinkToTasks` migration), not a project-local task copy. Column metadata (`project_board_columns`) still comes from `api.projects.board`, now trimmed to id/name/order only. | `features/work/components/Tasks/TaskDetailPanel` — imported directly (not duplicated). | **Wrapped.** The project-local `TaskDetailPanel.tsx` is now a thin `SidePanel` shell around the real component; editing (title/priority/deadline/assignments) goes through the same code path Tasks.tsx uses. |
| **Files** | `api.files.list({ projectId })` (added a `projectId` filter to the existing Files client/types, mirroring what Tasks already needed) — real `repository_files` rows. | `features/files/components/Repository/FileDetailModal` — imported directly. | **Reused as-is.** It's already a self-contained `Modal`, so no wrapper was needed; `FilesTab` just renders it on row click. |
| **Calendar** (new tab) | `api.tasks.list({ projectId })`, grouped client-side by deadline day. | The project-local `TaskDetailPanel` wrapper above (same component as Board). | **New component, no shared component to reuse.** `features/calendar/components/Calendar/Calendar.tsx` is confirmed to be a single 856-line self-contained page with no exported sub-components (`EntryCard`, `CalendarDay`, etc. are all module-private `function`s) and no `project_id`/task concept — there is nothing importable. Per your confirmed choice, `CalendarTab.tsx` is a day-grouped agenda matching Calendar's visual language (dot markers, badges, day headers), not a literal import of Calendar internals. |
| Docs, Members | — | — | Confirmed already correct, unchanged, per your instruction. |

`TaskDetail` and `RepositoryFile` (shared API types) both gained the `projectId`/`columnId`/`position` fields the
backend already has, so the board and calendar tabs read them as ordinary fields, not a side contract.

## Verification

Type-check and `next build` clean at every stage; `npm test` 89/89. Live-rendered against the actual dev server
(same fixture-stub-then-revert method as the first Projects-page task, `git grep TEMP-VERIFY` empty afterward):
`/work/projects` renders a real `ProjectSummary` card and roadmap; the Board tab renders a real fixture task
("Draft the kickoff agenda") in one column and the correct "No tasks here yet." empty state in the other four;
clicking that card opens the real, shared `TaskDetailPanel` (Priority/Deadline status/Created by chips visible) inside
the `SidePanel`; the Calendar tab renders the same task grouped under its deadline day.

## Known gaps

- "New project" stays disabled until the module has a create endpoint.
- The Calendar tab has no interactive month-grid, only a day-grouped agenda (see table above for why).
- `search-catalog.ts`'s `PROJECTS` entries still come from the old mock data file (`work/data/projects.data.ts`),
  unrelated to and unused by the rewritten list — out of this task's stated scope, left as-is.
