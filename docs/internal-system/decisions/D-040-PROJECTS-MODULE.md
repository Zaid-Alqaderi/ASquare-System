# D-040 — Projects Module and Its Relationship to Calendar's "Project"

- Status: **Superseded by [D-041](D-041-PROJECTS-MODULE-UI-MERGE.md)** (2026-09-27) — the "no migration or merge required" decision below no longer holds for the frontend; the physical model and the "no CHECK... left the two entities separate" schema points on this page still stand.
- Date: 2026-09-27
- Owner: Projects module; migration maintainer for the shared stream
- Related: [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-009](D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md), [D-013](D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md), [D-014](D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md), [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md), [D-030](D-030-CHAT-MODULE-RATIFICATION.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md)

## Decision

Calendar's "Project" entry type (AGENTS.md §8) is a scheduling label on calendar events, unrelated to the Projects module's project entity
(board / docs / tasks / files / chat aggregation). The two are intentionally separate concepts sharing only a name. No migration or merge is required.

- Calendar keeps its `Project` entry type inside `calendar_entries` exactly as D-009 defines it. The Calendar rules in AGENTS.md §8 (no project status, members,
  files or tasks on a Calendar `Project`) continue to apply to that entry type only.
- The Projects module owns `projects`, `project_members`, `project_boards`, `project_board_columns` and `project_docs`. There is no foreign key between
  `calendar_entries` and `projects`.

## Physical model

Mapping-only `Projects.Domain` and `Projects.Persistence` projects under `src/Modules/Projects` (D-016). One `InternalSystemDbContext`, one migrations assembly (D-007).
Migrations: `AddProjects`, `AddProjectLinkToTasks`, `AddProjectLinkToRepositoryFiles`, `AddProjectLinkToChatConversations`, `HardenProjectsSchema`.

Additive links owned by the referencing module, all nullable, all `ON DELETE RESTRICT`:

| Column | Table (owner) | Notes |
|---|---|---|
| `project_id`, `column_id`, `position` (default 0) | `tasks` (Task Management) | |
| `project_id` | `repository_files` (Files Repository) | |
| `project_id` | `chat_conversations` (Chat) | Unique when not null; CHECK `project_id IS NULL OR conversation_type = 'Group'` |

## Rules

- **No hard deletes.** `project_members.removed_at` is the soft delete. `ProjectMember` carries a global EF query filter (`RemovedAt == null`), so every default
  read sees active members only; `IgnoreQueryFilters()` is reserved for reinstating or auditing removed members. The row is reused on re-add (primary key is project + employee).
  Partial index `ix_project_members_active` serves active-roster queries.
- **`tasks.column_id` must belong to the board of `tasks.project_id`.** A CHECK cannot express this (CHECKs cannot reference other tables), so it is an application-layer
  guard in Phase 2's `MoveTaskAsync`: reject the move when `column.Board.ProjectId != task.ProjectId`. Comments at `fk_tasks_column`
  (`CrossModuleRelationshipConfiguration`) and in `ProjectsModelConfigurationContributor` point to that guard.
- New board columns come from `ProjectBoardColumnDefaults` (Backlog, Todo, In Progress, Review, Done); boards are created by application code, not by a migration seed.

## Consequences

- Nothing is exposed yet: no Application, Api or Infrastructure layer, no DI registration, no UI. Authorization for Projects is a later decision.
- `MODULE_OWNERSHIP.md` gains the Projects rows; the D-034 "every table has one write owner" rule holds.
