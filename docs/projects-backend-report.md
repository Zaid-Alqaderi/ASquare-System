# Projects backend — report

Branch `integration/internal-system`. Implements the Application/Api layer the frontend viewer page
(`docs/projects-viewing-page-report.md`) was already calling and getting 404s from. Built against the current,
unmodified schema only — no migrations, no new tables, no Channel entity. Nothing committed.

## New/changed

- `src/Modules/Projects/A.Square.InternalSystem.Projects.Application` (new), `.Api` (new), `.Infrastructure` (new,
  empty — matches the TaskManagement/FilesRepository pattern). `.Domain`/`.Persistence` untouched except the fix
  below.
- `DatabaseProjectsQueryService` / `DatabaseProjectsCommandService` in the central
  `A.Square.InternalSystem.Persistence` project (D-016: query/command implementations for Projects live centrally,
  same as Task Management / Files Repository).
- Chat: added `IChatProjectConversationDirectory` (Chat.Application) + `EfChatProjectConversationDirectory`
  (Chat.Infrastructure), the minimal read-only seam the Chat tab needs to answer "is a Group conversation linked to
  this project" without depending on `ChatConversationEntity`, which is `internal` to Chat.Persistence.
- Program.cs / InternalPersistenceExtensions.cs / the `.slnx` / Host and central Persistence `.csproj` files: wired
  up exactly like every other module.
- Added `tests/A.Square.InternalSystem.Projects.UnitTests` (authorization + strict JSON parsing). All pass; existing
  FilesRepository/TaskManagement/ArchitectureTests suites still pass (26/26, 37/37, 21/21) — no regressions.

## Schema note (not this task's doing — caught mid-flight, not a blocker)

When this task started, `ProjectsModelConfigurationContributor` mapped `Project.DepartmentId` and `Project.ArchivedAt`
as real columns, but no migration had created `department_id`/`archived_at` on `projects` — every query against
`Project` would have generated SQL for columns that don't exist. Partway through this task, a concurrent migration
(`20260927160347_AddProjectOwnershipAndArchiving`) landed and added exactly those two columns plus `created_by`
(with their FKs in `CrossModuleRelationshipConfiguration`), which resolved it from the schema side. The contributor
mapping now matches that migration (`entity.Property`/`HasIndex` for `DepartmentId`, `ArchivedAt`, and a new
`ix_projects_created_by`) — no Ignore workaround needed or left behind. Not this task's change, just reconciled
with it since it landed in the same working tree while this was in progress.

`InternalSystemDbContextModelSnapshot.cs` still shows a pending model change for `archived_at` specifically (`dotnet
ef migrations has-pending-model-changes` still flags it) as of this report — almost certainly that concurrent work
finishing the snapshot regeneration. Not touched here; the running app never reads the snapshot (only
`dotnet ef migrations add` does), so this has no runtime effect on anything in this change.

## Per tab

- **Overview** (`GET /overview`): project summary, current member/role (null if the caller can see the project
  without being a member, e.g. CEO), members, board column counts, recent docs/files (top 5 each). `recentActivity`
  always returns `[]` — D-040 never ratified Shared Audit action codes/snapshot fields for Projects (unlike TM-9/
  FR-10 for Tasks/Files), and nothing in this change writes any, so there is nothing real to show yet rather than
  fabricating events.
- **Board** (`GET /board`, `PATCH /board/cards/{taskId}/move`): board columns + their tasks (excludes archived/
  cancelled tasks). Cards *are* `tasks` rows (`AddProjectLinkToTasks` added `project_id`/`column_id`/`position`) —
  moveCard updates those two columns directly and enforces the D-040 guard ("`tasks.column_id` must belong to the
  board of `tasks.project_id`") as a `DomainConflict` (422).
- **Docs** (`GET /docs`): `project_docs` by project, `updatedBy` mapped to `createdBy` — the table has no separate
  updater column, so the doc's author is the best available truth for that field, not a fabrication.
- **Files** (`GET /files`): `repository_files` filtered by `project_id` (added by `AddProjectLinkToRepositoryFiles`),
  excluding archived, `uploadedBy` = `owner_employee_id`.
- **Members** (`GET /members`, `DELETE /members/{employeeId}`): `project_members`; remove is the existing soft
  delete (`ProjectMember.Remove`).
- **Chat** (`GET /chat`): the Group `chat_conversations` row linked by `project_id`, via the new Chat seam above.
- **Rename** (`PATCH /rename`): row-version-guarded name update.

## Not implemented — genuine contract/schema conflict, not silently worked around

**`POST /{id}/board/columns/{columnId}/cards` (createCard) is not mapped.** The frontend's
`ProjectCreateCardInput` is `{ title, position }` only. A card is a `tasks` row, and Task Management's ratified
schema (D-013 TM-7) requires `priority`, `deadline_at`, `time_zone_id` NOT NULL and mandates at least one
`task_assignments` row referencing an active, eligible employee before a task can exist at all (TM-2 create rules).
None of that is supplied by the quick-add contract, and there's no way to satisfy it without either fabricating
deadline/timezone/assignee data or changing the frontend contract/schema — both explicitly out of bounds for this
task. The endpoint staying unmapped means the existing, already-verified frontend behavior (optimistic add, then a
graceful rollback + toast on the 404) is exactly what happens today, so nothing regresses.

**Also worth a decision, not a blocker:** D-040 explicitly defers Projects' authorization model ("a later
decision"). I used a minimal first cut to expose real endpoints at all — active employee required; CEO/global
Administration bypass everything; otherwise an active `project_members` row is required to view, and
`role = Manager` to mutate (rename/remove member/move card) — consistent with the UI gating the frontend report
already describes ("name click-to-edit if role=Manager", "Manager can remove members"). This should get a proper
ratified decision before this ships past a viewer page.
