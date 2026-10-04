# Projects schema phase — report

Branch `integration/internal-system` (no new branch, nothing committed). Schema only: no API, UI, DI or Application layer.

## Architecture note (deviates from the brief's wording)

There are no per-module DbContexts. D-007 / D-016 ratify one `InternalSystemDbContext`, one migrations assembly
(`A.Square.InternalSystem.Persistence`) and one snapshot. "Separate migrations per module" is therefore done as four
sequential migrations in that single stream, one per affected module, in dependency order (Projects first):

| # | Migration | Module |
|---|---|---|
| 1 | `20260926200808_AddProjects` | Projects (new) |
| 2 | `20260926200943_AddProjectLinkToTasks` | TaskManagement |
| 3 | `20260926201002_AddProjectLinkToRepositoryFiles` | FilesRepository |
| 4 | `20260926201028_AddProjectLinkToChatConversations` | Chat |

Each `Up` touches only its own module's tables. Each `Down` was exercised (`MigrationChainTests` rolls back to
`InitialInternalFoundation` and reapplies).

Table-name mapping: `TaskManagement.Tasks` = `tasks`; `FilesRepository.Files` = `repository_files`;
`Chat.ChatGroups` does not exist. Groups are `chat_conversations` rows with `conversation_type = 'Group'`, so the column went there.

## New projects (`src/Modules/Projects/`)

`Projects.Domain` (entities) and `Projects.Persistence` (mapping-only `ProjectsModelConfigurationContributor`, registered in
`InternalModelConfigurationCatalog`). Employee and cross-module FKs live in `CrossModuleRelationshipConfiguration`, like Tasks/Files.

### `internal.projects`
`id uuid PK` · `name varchar(255) NOT NULL` · `description varchar(4000) NULL` · `status varchar(16) NOT NULL` ·
`owner_id uuid NOT NULL → employees.id` · `start_date date NULL` · `end_date date NULL` · `created_at timestamptz NOT NULL` ·
`row_version uuid NOT NULL`
Checks: name non-empty; description non-empty when present; status IN (Planning, Active, OnHold, Completed, Cancelled); `end_date >= start_date` when both set.
Indexes: `ix_projects_owner_status (owner_id, status)`, `ix_projects_status`.

### `internal.project_members`
`project_id uuid → projects.id` · `employee_id uuid → employees.id` · `role varchar(16) NOT NULL` — PK `(project_id, employee_id)`.
Check: role IN (Manager, Member, Viewer). Index: `ix_project_members_employee_id`.

### `internal.project_boards`
`id uuid PK` · `project_id uuid NOT NULL → projects.id`. Unique index `ux_project_boards_project_id`.

### `internal.project_board_columns`
`id uuid PK` · `board_id uuid NOT NULL → project_boards.id` · `name varchar(100) NOT NULL` · `sort_order int NOT NULL`
Checks: name non-empty; `sort_order >= 0`. Index: `ix_project_board_columns_board_sort_order (board_id, sort_order)`.

### `internal.project_docs`
`id uuid PK` · `project_id uuid NOT NULL → projects.id` · `title varchar(255) NOT NULL` · `content_md text NOT NULL` ·
`created_by uuid NOT NULL → employees.id` · `updated_at timestamptz NOT NULL` · `row_version uuid NOT NULL`
Check: title non-empty. Indexes: `ix_project_docs_project_updated_at`, `ix_project_docs_created_by`.

All new FKs are `ON DELETE RESTRICT` (repo rule).

## Altered tables (additive, nullable, no backfill)

| Table | Added columns | FKs (RESTRICT) | Indexes |
|---|---|---|---|
| `tasks` | `project_id uuid NULL`, `column_id uuid NULL`, `position double precision NULL DEFAULT 0` | `fk_tasks_project → projects`, `fk_tasks_column → project_board_columns` | `ix_tasks_project_id`, `ix_tasks_column_id` |
| `repository_files` | `project_id uuid NULL` | `fk_repository_files_project → projects` | `ix_repository_files_project_id` |
| `chat_conversations` | `project_id uuid NULL` | `fk_chat_conversations_project → projects` | `ux_chat_conversations_project_id` UNIQUE, filtered `WHERE project_id IS NOT NULL` |

`position DEFAULT 0` is a PostgreSQL fast default, so existing task rows read as 0 (no rewrite, no data change).

## FK conflicts

None. No circular FK, no existing constraint or index name clashed, every FK target exists in an earlier migration.
Not touched: Identity, Careers, Organization, Website, Profiles, Calendar, MeetingDetails, VendorDirectory, EmploymentPortal, Services, SharedAudit.

## Decisions I made where the brief was silent (please confirm or correct)

1. **Board columns are not seeded in SQL.** Boards do not exist yet, so no migration can insert "5 rows per board".
   `ProjectBoardColumnDefaults.Names` (Backlog, Todo, In Progress, Review, Done) and `ProjectBoard.CreateDefaultColumns()` are the
   seed source for when boards are created. If you want a DB guarantee, the alternative is an AFTER INSERT trigger on `project_boards`.
2. `ProjectBoardColumn.Order` is stored as `sort_order` because `order` is a reserved SQL word.
3. Added `row_version` to `projects` and `project_docs` (AGENTS.md §5: editable aggregates use optimistic concurrency).
4. `start_date` / `end_date` are nullable `date`. Status and member-role value sets are my choice.
5. `ProjectMember` has a composite PK, no surrogate id.

## Known gaps (not done, outside the brief)

- Nothing forces `tasks.column_id`'s board to belong to `tasks.project_id`, and `column_id` may be set with `project_id` NULL. Suggested: a CHECK plus an app-layer rule.
- `chat_conversations.project_id` is allowed on Direct conversations; a `project_id IS NULL OR conversation_type = 'Group'` CHECK would close that.
- `InternalSystemDbContext.PrepareChanges` throws on any hard delete, and `project_members` has no `removed_at`, so removing a member is impossible until one is added.
- AGENTS.md §8 (Calendar) says a Project is "not a project-management feature or separate table", and there is no ratified decision record (D-0xx) for this module.
  I treated the brief as authorization and left Calendar untouched, but the docs and ownership table (`MODULE_OWNERSHIP.md`) need a decision record.

## Verification

- Build of Persistence, Host and Bootstrap.Cli: 0 warnings, 0 errors. `dotnet ef migrations has-pending-model-changes`: clean.
- ArchitectureTests: 26/26 passed with my changes alone.
- PostgreSqlIntegrationTests: 314 passed, 1 skipped, 1 failed. The failure is the hard-coded constraint/index name count in
  `Required_named_indexes_and_constraints_exist`, which is 794 with my changes (+35 from 759, exactly the objects above).
  It now reads 800 because another Claude session added `20260926231306_AddWebsiteSettingsAndMeetingSlotGuard` (+6) after I finished.
- Same drift in `Exactly_one_context_migration_stream…` (26→27) and the entity count (112→113) in ArchitectureTests: those pins need
  the other session's migration added. I did not edit them.

## Process note

Other Claude sessions were editing this working tree at the same time (Chat and Website work). To stop my model changes leaking into their
migrations, I generated all four migrations in an isolated copy, then applied the result to the live tree after confirming the snapshot
and the Chat/Task/Files sources were unchanged. Tests changed: contributor list and counts in `FoundationArchitectureTests`, migration ids
in `…MigrationOwnership.cs` (I also added the three Chat migrations that were missing from that list), `FoundationPersistenceTests`
history list and count, and a Projects.Persistence reference in the ArchitectureTests csproj.

## Migration 5 — `20260927001812_HardenProjectsSchema`

- `project_members.removed_at timestamptz NULL`, partial index `ix_project_members_active (project_id, employee_id) WHERE removed_at IS NULL`.
  `ProjectMember` has a global EF query filter (`RemovedAt == null`) plus `Remove()` / `Reinstate()`; reinstating reuses the row (PK is project + employee).
- `chat_conversations`: CHECK `ck_chat_conversations_project_group_only`. Pre-check on the dev DB: 18 rows, 0 violations, 0 non-null `project_id`.
- No cross-table CHECK. The `MoveTaskAsync` guard is documented at `fk_tasks_column` and in `ProjectsModelConfigurationContributor`; decision record `decisions/D-040-PROJECTS-MODULE.md`.
- Tests: `ProjectsSchemaHardeningTests` (soft delete + filter, partial index definition, CHECK rejects Direct+project, unique per project). Pins: constraint/index names 802, migration list extended.
