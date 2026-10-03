# D-041 — Projects Module and `/work/projects` UI Merge (supersedes D-040)

- Status: **Accepted / owner-ratified** (owner instruction, 2026-09-27)
- Date: 2026-09-27
- Owner: Projects module; migration maintainer for the shared stream
- Supersedes: [D-040](D-040-PROJECTS-MODULE.md)
- Related: [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-009](D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md), [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md)

## Decision

D-040 kept the schema-backed Projects module (board/docs/tasks/files/chat aggregation) and Calendar's `Project` entry
type, plus the frontend feature under `features/work/components/Projects` that rendered it, as two separate concepts
sharing only a name. **That is reversed.** The schema-backed Projects module and the `/work/projects` list page are
now the same concept: `/work/projects` renders rows from `internal.projects` (via the Projects module's provisional
API, same pattern as `/projects/[id]`), not `calendar_entries` with `entry_type = 'Project'`. The old feature's mock
Calendar-entry data shape and its `ProjectDrawer` slide-over are retired; `ProjectDrawer` is deleted, its markup
superseded by the shared `SidePanel` primitive and the full `/projects/[id]` page D-040 already built.

## Conflict this decision creates, left open

**AGENTS.md §8 (Calendar) is a locked requirement document** (AGENTS.md §1: "If code, comments, issues or older
notes conflict with these locked documents, stop and report the conflict. Do not silently choose a different
rule.") and still reads, unchanged by this decision: *"`Project` is only a Calendar date-range entry, not a
project-management feature or separate table. Do not add project status, budgets, members, files, tasks, progress
tracking or a project-to-departments association."* This decision's premise — that `/work/projects` now shows the
schema-backed module's board/docs/files/members-bearing `Project` — is exactly what that sentence forbids for
Calendar's entry type. This record does not edit AGENTS.md; it is flagged here, and in the accompanying report, as
an open conflict between a locked document and an explicit owner instruction, for the owner to resolve (amend
AGENTS.md, or accept the conflict as intentional). Calendar's own `calendar_entries` table, its `Project` entry type
and its physical/behavior packet (D-009) are otherwise untouched by this decision — no migration merges the two
tables, no calendar data is moved, and Calendar keeps writing `calendar_entries` exactly as before.

## Schema (migration 7 in the shared stream)

`AddProjectOwnershipAndArchiving` adds, additive and nullable/backfill-free (`internal.projects` had zero rows in
every environment checked before this migration):

| Column | Type | Notes |
|---|---|---|
| `department_id` | `uuid NULL` | FK `fk_projects_department → departments.id`, `ON DELETE RESTRICT`. Reuses Organization's existing `Department` entity — no new departments table. |
| `created_by` | `uuid NOT NULL` | FK `fk_projects_created_by → employees.id`, `ON DELETE RESTRICT`. Distinct from `owner_id` (the owner may be reassigned; the creator never changes). No default value: the table was empty, so there was nothing to backfill and no placeholder guid was left as a column default. |
| `archived_at` | `timestamptz NULL` | Soft-archive flag or the project, consistent with the module's no-hard-delete rule (D-040/HardenProjectsSchema). |

## Frontend

- `/work/projects` (route unchanged) now fetches `GET /api/v1/projects` (provisional, same "real fetch calls against
  a documented but not-yet-implemented contract" pattern as `/projects/[id]`, per the earlier Projects-viewer task).
  Row click navigates to `/projects/{id}`. `ProjectCard`/`ProjectRoadmap`/`projects.utils.ts` were rewritten to the
  real `ProjectSummary` fields (status enum, department, owner, created-by, archived state) in place of the old
  Calendar-derived phase/progress/scope model; the files themselves were kept, not deleted, per instruction.
- `ProjectDrawer.tsx` is deleted. Its only consumer was `/work/projects`' row-click handler, now replaced by
  navigation to the full `/projects/{id}` page. `SidePanel` (already independent of it) is unaffected and keeps its
  one real consumer, the board's `TaskDetailPanel`.
- The **"New project" creation flow is left in place unmodified but disabled**, not rewired. It creates a Calendar
  `Project` entry (`CalendarEntryFormModal`, `entryType="Project"`), which after this change would never appear in
  the now-real-data list. The Projects module still has no create endpoint (Phase 1 was schema-only; no Application/Api
  layer exists yet for this module, same gap noted in D-040). Wiring "New project" to create a real row is future
  work once that layer ships; shipping a button that silently writes an invisible Calendar entry would be worse than
  disabling it with that stated reason.

## Consequences

**D-049 amendment (2026-10-03):** the implemented Projects API now exposes audited cancel, archive and restore
operations using the existing status, `archived_at`, and row-version fields. Creation opens a members-first guided
setup before board tasks, files, and dates. The current Docs navigation tab is removed because it duplicated the
Files upload experience; `project_docs` and its API remain intact for a future distinct editor. No schema is removed.

- `MODULE_OWNERSHIP.md`'s Projects row and Calendar cross-reference are updated to reflect the merge and the new
  columns.
- The Calendar `Project` entry type, `calendar_entries` and D-009 are unchanged; only their *presentation* at
  `/work/projects` is retired in favor of the schema-backed module.
- The AGENTS.md §8 conflict above is unresolved by this record and needs an explicit owner call.
