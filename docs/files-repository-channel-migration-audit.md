# Files Repository → Channel model — feasibility audit

Audit only, no code changes. Branch `integration/internal-system`. Scope: Files Repository module
(`src/Modules/FilesRepository`) plus its central-Persistence implementation and frontend consumers. Projects/Task
Management schema and code were read for cross-reference only, not touched (D-040/D-041 stand unmodified). Chat's
`chat_conversations` referenced for the naming-convention lesson only.

---

## 1. Current schema

### `internal.repository_files` (sole write owner: Files Repository, D-034)

Source: `src/Infrastructure/A.Square.InternalSystem.Persistence/Migrations/20260924232840_AddFilesRepository.cs:49-93`,
additively extended by `20260926201002_AddProjectLinkToRepositoryFiles.cs:1-33`.

| Column | Type | Null | Constraint/index |
|---|---|---|---|
| `id` | uuid | NO | `pk_repository_files` (:67) |
| `display_name` | varchar(255) | NO | `ck_repository_files_display_name` (:70) |
| `description` | varchar(4000) | YES | `ck_repository_files_description` (:69) |
| `owner_employee_id` | uuid | NO | FK `fk_repository_files_owner` → `employees.id` RESTRICT (:86-92); `ix_repository_files_owner_archived_at` (:191-195) |
| `current_version_id` | uuid | NO | FK `fk_repository_files_current_version` (id, current_version_id) → `repository_file_versions`(repository_file_id, id), **DEFERRABLE INITIALLY DEFERRED** (hand-added SQL, :197-217, D-033) |
| `created_at` / `updated_at` | timestamptz | NO | `ck_repository_files_timestamp_chronology` (:71) |
| `archived_at` / `archived_by_employee_id` | timestamptz / uuid | YES/YES paired | `ck_repository_files_archive_pair` (:68); FK `fk_repository_files_archived_by` (:72-78); `ix_repository_files_archived_at_updated_at` (:180-183) |
| `row_version` | uuid | NO | optimistic concurrency (`IsConcurrencyToken`) |
| `project_id` | uuid | **YES** | added by `AddProjectLinkToRepositoryFiles.cs:8-19`; FK `fk_repository_files_project` → `projects.id` RESTRICT (:20-28); `ix_repository_files_project_id` (:9-14) |

No category, folder, tag, or visibility-scope column exists or ever existed (D-014 FR-2: *"There are no per-file
visibility scopes in V1... Future scoped visibility requires a separately approved additive migration"*). `project_id`
is the only "grouping" column on the table today, and it is nullable/optional — files outside any project are the
default case, not an exception.

### `internal.repository_file_versions` (immutable, append-only)

`20260924232840_AddFilesRepository.cs:14-47`: `id`, `repository_file_id` FK → `repository_files` (added as raw SQL,
DEFERRABLE, :211-216 — not in the EF model, avoids client insert cycles per the code comment at
`FilesRepositoryModelConfigurationContributor.cs:89`), `version_number` (unique per file, `ux_repository_file_versions_number` :165-170), `stored_file_object_id` (unique, `ux_repository_file_versions_stored_object` :172-177, FK →
`stored_file_objects`), `original_file_name`, `uploaded_by_employee_id`, `uploaded_at`.

### `internal.repository_file_access_audit_events` (append-only)

`20260924232840_AddFilesRepository.cs:95-133`: `id`, `repository_file_id`, `repository_file_version_id`,
`actor_employee_id`, `outcome` (`Succeeded|Denied|NotClean|NotFound`), `correlation_id`, `accessed_at`. No update/delete
path exists in the domain (`RepositoryFileAccessAuditEvent.cs` has no mutator methods at all — every field is
constructor-only).

### `internal.stored_file_objects` (sole write owner: File Storage foundation, a *different* module)

Created by `20260924232834_AddFileStorage.cs` (not Files Repository's own migration). Files Repository references it
only through `stored_file_object_id` (FK, RESTRICT) — per D-014 FR-1, Files Repository "must not write
`stored_file_objects` columns directly." Any Channel work must preserve this boundary: a Channel model changes who
can *see* a `repository_files` row, never who can write `stored_file_objects`.

### EF mapping quirks worth knowing before touching this table

- `FilesRepositoryModelConfigurationContributor.cs:46-47`: `IsArchived` and `Versions` are `Ignore`d navigation/derived
  properties — `IsArchived` is computed (`ArchivedAt is not null`), never a real column. A `Channel`-gated
  "is visible" flag should follow the same pattern (derived, not stored) if it's meant to mirror archive semantics.
- `SuppressUnratifiedForeignKeyIndexConvention.cs:35-40` explicitly special-cases `RepositoryFile.CurrentVersionId` to
  suppress EF's automatic FK index (the composite FK already has a covering index elsewhere). Any new FK
  (`channel_id`) will get EF's normal auto-index unless explicitly suppressed or given an explicit `HasIndex` — check
  this file before assuming "just add the column" is index-neutral.
- `SharedAuditFilesRepositorySnapshotValidator.cs` validates the shape of Shared Audit snapshots emitted on File
  mutations (FR-10's allow-list). A `channel_id`/`channelId` reference would need to be added to that allow-list if a
  Channel move/assign is ever audited.

---

## 2. Migration impact

### Every consumer of `RepositoryFile` / the Files API (file:line, not summary)

**Backend, central Persistence** (D-016: Files Repository's query/command implementations live here, not locally):
- `src/Infrastructure/A.Square.InternalSystem.Persistence/DatabaseFilesRepositoryQueryService.cs:14-51` — `ListAsync`
  loads **the entire `repository_files` table**, then filters in memory by
  `FilesRepositoryAuthorization.MatchesListArchiveRule` (:31). **No `project_id` filter exists here at all.**
- `src/Infrastructure/A.Square.InternalSystem.Persistence/DatabaseFilesRepositoryCommandService.cs` — upload/replace/
  metadata/archive/restore. `RepositoryFileUploadDocument` (`FilesRepositoryContracts.cs:44-50`) has no
  `ProjectId`/channel-equivalent field — a file can never be created *into* a project or any grouping today.
- `src/Infrastructure/A.Square.InternalSystem.Persistence/FilesRepositoryMapping.cs` — the query-side DTO builder
  (`RepositoryFileDetailDto` mapping). `RepositoryFileDetailDto` (`FilesRepositoryContracts.cs:15-27`) **has no
  `ProjectId`/`projectId` property**, so `project_id` is never serialized to any Files Repository API response.
- `src/Infrastructure/A.Square.InternalSystem.Persistence/CrossModuleRelationshipConfiguration.cs` — owns the
  `fk_repository_files_project` cross-module FK configuration (Files Repository's own contributor cannot reference
  `Project`, per D-016 §"Cross-module foreign keys... Central `A.Square.InternalSystem.Persistence`... owns").
- `src/Infrastructure/A.Square.InternalSystem.Persistence/DatabaseProjectsQueryService.cs:126-131,199-208` (Projects
  module, built in a prior task) — queries `database.RepositoryFiles.Where(file => file.ProjectId == projectId && ...)`
  **directly**, bypassing `IFilesRepositoryQueryService`/`FilesRepositoryContracts` entirely. This is the *only* place
  in the whole codebase that actually filters files by project server-side today.
- `src/Infrastructure/A.Square.InternalSystem.Persistence/SharedAuditFilesRepositorySnapshotValidator.cs` — audit
  snapshot shape validation for `FileUploaded`/`FileMetadataUpdated`/`FileReplaced`/`FileArchived`/`FileRestored`.

**Backend, module Api/Application:**
- `src/Modules/FilesRepository/A.Square.InternalSystem.FilesRepository.Api/FilesRepositoryModuleExtensions.cs:49-62`
  — route table: `GET /`, `GET /{id}`, `GET /{id}/versions`, `POST /`, `PATCH /{id}`, `POST /{id}/replace`,
  `POST /{id}/archive`, `POST /{id}/restore`, `GET /{id}/download`.
- `FilesRepositoryModuleExtensions.cs:457-489` (`TryParseListQuery`) reads only `page`, `pageSize`,
  `includeArchived` from the query string. **Any `projectId` query parameter sent by a client is silently ignored**
  — not read, not validated, not rejected.
- `src/Modules/FilesRepository/A.Square.InternalSystem.FilesRepository.Application/FilesRepositoryAuthorization.cs:16`
  — `CanViewCompanyWide(caller) => IsActiveEmployee(caller)` — the single, hard-coded visibility rule for the whole
  list. This is *the* flat-structure assumption a Channel model must replace or wrap.
- `src/Modules/FilesRepository/A.Square.InternalSystem.FilesRepository.Domain/RepositoryFile.cs` /
  `RepositoryFileVersion.cs` — no channel/category concept anywhere in the aggregate.

**Frontend — confirmed real mismatch, not hypothetical:**
- `frontend/src/shared/lib/api/types/files.types.ts:23-36` — `RepositoryFile.projectId: string | null` and
  `RepositoryFileListQuery.projectId?: string | null` **exist in the frontend contract**.
- `frontend/src/shared/lib/api/clients/files.client.ts:85` — `if (query.projectId) params.set("projectId", ...)`:
  the client **does send** `?projectId=` on `GET /api/v1/files`.
- `frontend/src/shared/lib/api/parsers/files.parse.ts:62` — `projectId: requireNullableGuid(record.projectId, ...)`.
  Since the real `RepositoryFileDetailDto` (backend) never emits a `projectId` field (see above), and
  `requireNullableString` (`frontend/src/shared/lib/api/guards/api.guards.ts:14-24`) treats a missing key the same
  as `null` (no throw), this doesn't crash — it just makes every file the frontend renders today show `projectId:
  null`, regardless of the real column's value.
- `frontend/src/features/projects/components/FilesTab/FilesTab.tsx:15,27-28` — comment: *"the global Files
  Repository feature uses (D-041 Part 5), not a project-local viewer"*; calls `api.files.list({ projectId,
  pageSize: 200 }, ...)` — i.e. the **generic** Files Repository list, with a query param the server ignores. This
  supersedes the project-scoped `GET /api/v1/projects/{id}/files` endpoint built in a prior task
  (`DatabaseProjectsQueryService.GetFilesAsync`), which is presently unused by this component.
- `frontend/src/features/files/components/Repository/Repository.tsx` and `.../FileDetailModal.tsx` — the standalone
  `/files/repository` page (`frontend/src/app/(workspace)/(standard)/files/repository/page.tsx`), the other live
  consumer of the same flat, company-wide list.

**Net effect:** `project_id` is currently a column that exists in the database and the domain entity, is written by
nothing (no upload/create path sets it), is read by exactly one bespoke cross-module query
(`DatabaseProjectsQueryService`), is invisible to the Files Repository's own canonical API/DTO, and is silently
no-op'd end-to-end in the generic list path the frontend actually calls for the Projects Files tab today. This is the
concrete precedent for what happens when a grouping concept is bolted onto the schema/frontend type layer without
the Application/Api layer catching up — the exact failure mode a Channel migration must not repeat, at ~4x the
surface area (four channel types instead of one nullable FK).

### Breaking vs. additive for `channels` + `channel_members`

**Additive (safe on their own):**
- New `channels`, `channel_members` tables — no existing table touched.
- A new **nullable** `repository_files.channel_id uuid NULL` column + FK + index — existing rows keep working,
  existing queries that don't know about it are unaffected.
- New read endpoints (`GET /api/v1/channels`, etc.) and new *optional* request/response fields on the existing Files
  endpoints — old clients (unaware of `channelId`) keep working.

**Breaking, or breaking if sequenced wrong:**
- Making `channel_id` `NOT NULL` at any point breaks every existing row and every existing upload caller
  (`RepositoryFileUploadDocument` has no channel field) — cannot happen until every write path is updated *and*
  a real migration/backfill has run, which is a separate step (below), not this one.
- Removing or repurposing `project_id` breaks `DatabaseProjectsQueryService.GetFilesAsync`
  (`src/Infrastructure/A.Square.InternalSystem.Persistence/DatabaseProjectsQueryService.cs:126-131`) and the
  `fk_repository_files_project` FK — a real, currently-relied-on consumer, even though it's the *only* one.
- **Product-level breaking change hiding in the target model:** "Channel gates file visibility" is functionally the
  same thing D-014 FR-2 explicitly ruled out for V1 — *"There are no per-file visibility scopes in V1. Do not add
  `visibility_scope`... Future scoped visibility requires a separately approved additive migration."* A
  Channel-based model, once RBAC is layered on later, **is** that separately-approved additive migration — which is
  fine, but it means this isn't just a schema refactor; it's re-opening a decision D-014 closed. That re-opening
  should be named explicitly to whoever approves the migration plan, not discovered later.

### Category/folder column to backfill from

**None exists.** Checked: `RepositoryFile.cs` (domain), `20260924232840_AddFilesRepository.cs` (migration),
`FilesRepositoryContracts.cs` (DTOs) — no `category`, `folder`, `tag`, or similar field anywhere. The only existing
grouping signal is the nullable `project_id` added later. Backfill is therefore not "transform column X into channel
Y" — it is "decide what channel (if any) every existing file belongs to," which is a product decision, not a data
transform (see §Migration plan, Backfill).

---

## 3. Cross-module coupling

### Projects entity — confirmed, no Channel concept

Per D-040 (unmodified) / D-041 (supersedes D-040 on the Calendar-UI-merge point only, schema untouched by that
change beyond additive `department_id`/`created_by`/`archived_at` on `projects` itself): the Projects module owns
exactly `projects`, `project_members`, `project_boards`, `project_board_columns`, `project_docs`. Verified against
`src/Modules/Projects/A.Square.InternalSystem.Projects.Domain/*.cs` (five files: `Project`, `ProjectMember`,
`ProjectBoard`, `ProjectBoardColumn`, `ProjectDoc`) and
`src/Modules/Projects/A.Square.InternalSystem.Projects.Persistence/ProjectsModelConfigurationContributor.cs` (maps
exactly those five tables, nothing else). **No `Channel`, `ChannelMember`, or similarly-named entity, table, or
column exists anywhere in the Projects module.** `grep -ri "channel"` across `src/Modules/Projects` and
`src/Modules/TaskManagement` returns zero hits. This audit did not modify either module.

### Domain event / notification mechanism for cross-module reactions

**None exists.** `grep -rl "MediatR\|INotificationHandler\|IDomainEvent\|IntegrationEvent"` across all of `src`
returns zero matches, and no `.csproj` references a MediatR (or equivalent) package. There is no "on X created,
publish an event, Y reacts" mechanism anywhere in this codebase — Projects' own module has no create endpoint yet
(D-041: *"The Projects module still has no create endpoint"*), so there is nothing to hook a listener onto even in
principle.

Cross-module reaction today is done exactly two ways, both synchronous, both already in the codebase:
1. **An additive nullable FK column on the consumer's own table**, queried directly against the shared
   `InternalSystemDbContext` when the referenced type is public — e.g. `repository_files.project_id` →
   `DatabaseProjectsQueryService` querying `RepositoryFile` (public class) directly.
2. **A small read-only application-layer port implemented by the owning module**, when the referenced entity is
   `internal` to another assembly — e.g. `IChatProjectConversationDirectory`
   (`src/Modules/Chat/A.Square.InternalSystem.Chat.Application/ChatContracts.cs`), added in a prior task specifically
   because `ChatConversationEntity` is `internal sealed` to `Chat.Persistence`.

**Implication for "Project channels: one per project, auto-provisioned":** there is no event to auto-provision a
Channel *on* project creation, because nothing publishes when a project is created (and nothing creates a project
yet). Auto-provisioning would have to be a direct, synchronous call from whatever eventually becomes Projects'
create-project command into a new Files-Repository-owned provisioning contract (pattern 2 above) — or, if
provisioning is allowed to be lazy, a "create the Project channel on first file upload to this project if none
exists yet" check inside the Files Repository command service. Both are buildable with existing patterns; neither
exists today.

### Identity vs. Department/HoD data — correction to the audit's premise

The audit asks whether "Identity module exposes Department/HoD role data readably." **It doesn't, because Identity
doesn't own that data.** Confirmed:
- `Department` is defined in `src/Modules/Organization/A.Square.InternalSystem.Organization.Domain/FoundationEntities.cs:14-24`
  (Organization module), not Identity.
- `src/Modules/Identity/` contains only `Identity.Domain`, `.Application`, `.Infrastructure`, `.Persistence`, `.Api`
  — credentials, sessions, MFA, activation (confirmed against D-034's ownership table: *"Identity credential,
  session, MFA and worker tables | Identity"*). No Department, role, or HoD concept lives there.
- `HeadOfDepartment` is a role code constant (`RoleCodes.HeadOfDepartment`,
  `src/BuildingBlocks/A.Square.InternalSystem.Domain.Abstractions/Authorization/RoleCodes.cs:15`) assigned via
  `employee_role_assignments`, which D-034 places under Organization's ownership.

**The real answer:** Department/HoD data *is* readable without a hard module dependency on Organization, because it
already flows through `CurrentEmployeeAuthorizationContext` (`src/BuildingBlocks/A.Square.InternalSystem.Application.Abstractions/AuthenticationContracts.cs:14-19`) — `ActiveDepartmentId`, `Roles: ImmutableArray<ActiveRoleGrant>`
(each carrying `RoleCode` + `ScopeDepartmentId`) — resolved centrally once per request by
`DatabaseCurrentEmployeeContextResolver` and handed to every module's Api layer as a parameter. This is the exact
mechanism the Projects module's `ProjectsAuthorization.IsCeoOrGlobalAdministration` already uses
(`src/Modules/Projects/A.Square.InternalSystem.Projects.Application/ProjectsAuthorization.cs`). A Channel model
needing "is this caller a HoD of department X" can use the same context object with zero new module references —
it needs no dependency on Identity *or* a new one on Organization beyond what every module already has.

---

## 4. Constraints respected in this plan

- **No row deletion, ever.** Matches the existing pattern exactly: `repository_files` never hard-deletes (archive
  only, `TryArchive`/`TryRestore`), `repository_file_versions`/`repository_file_access_audit_events` are append-only
  by domain design (no mutator methods). A `channels`/`channel_members` design should mirror `project_members`'
  `RemovedAt` soft-delete (`src/Modules/Projects/A.Square.InternalSystem.Projects.Domain/ProjectMember.cs`) rather
  than inventing a new pattern.
- **RBAC deferred.** Plan below captures `CreatedByEmployeeId`/role-on-membership only, gates nothing. This mirrors
  `FilesRepositoryAuthorization.CanViewCompanyWide` staying company-wide today — a Channel's existence must not, by
  itself, start hiding files from anyone until a separate, later, explicitly-approved decision says so (see the FR-2
  re-opening point in §2).
- **Persistence project pattern.** All new query/command logic belongs in central
  `A.Square.InternalSystem.Persistence` (new `DatabaseChannelQueryService`/`CommandService`, same shape as
  `DatabaseFilesRepositoryQueryService`/`CommandService`), with a mapping-only `Channels.Persistence`-style
  contributor if the module gets its own Domain project, or as an extension of
  `FilesRepositoryModelConfigurationContributor.cs` if Channel is kept inside the Files Repository module rather
  than becoming its own module — that's a naming/ownership call the plan below leaves open (see Schema phase).

---

## Migration plan (sized for review before implementation starts)

### Phase 0 — decisions needed before writing any code (not technical, blocking)

1. **Does Channel become its own module, or live inside Files Repository?** A `Type = Administration | Department |
   Custom | Project` channel plausibly outlives "files" (could gate chat, docs, etc. later) — owning it inside
   Files Repository is the smaller change now but couples two concerns; a separate `Channels` module (its own
   Domain/Persistence/Application/Api, D-016 layout) is more correct long-term but is more scaffolding for this
   pass. Recommend: **new `Channels` module**, `FileItem.ChannelId` is Files Repository's own additive FK to it —
   same shape as `repository_files.project_id` → `projects.id` today.
2. **What happens to files with no channel?** There is no existing data to map (§2), so every one of today's rows
   would start `channel_id = NULL`. Decide explicitly whether "no channel" permanently means "company-wide, visible
   to all active employees" (preserves current behavior forever) or gets migrated into an implicit default channel
   later. This audit does not recommend one — it is the FR-2 re-opening named above and needs an owner call.
3. **Fate of `project_id` once Project channels exist.** Keep both columns side by side for at least one full
   release (recommended — `project_id` has one live consumer today), or plan its removal once every project has an
   auto-provisioned Channel and that consumer is repointed. Removal is out of scope for the phases below.

### Phase 1 — Schema (additive only, no behavior change)

- `CREATE TABLE internal.channels` — `id`, `type` (`Administration|Department|Custom|Project`, CHECK), `name`,
  `department_id uuid NULL` FK → `departments.id` RESTRICT (Administration/Department channels only),
  `project_id uuid NULL` FK → `projects.id` RESTRICT **UNIQUE** (enforces the 1:1 Project-channel rule at the DB
  level, same technique as `ux_project_boards_project_id`), `created_by_employee_id uuid NOT NULL` FK → `employees.id`
  RESTRICT, `created_at`, `row_version`. No `archived_at` needed yet unless Custom channels need soft-delete — add it
  only if Phase 0 decides Custom channels are removable.
- `CREATE TABLE internal.channel_members` — `channel_id`, `employee_id`, `role` (captured, unenforced per
  constraint 4), `added_at`, `removed_at NULL` (soft-delete, mirrors `project_members.removed_at` including its
  global query filter and partial "active members" index).
- `ALTER TABLE internal.repository_files ADD COLUMN channel_id uuid NULL` + FK (RESTRICT) + index. Nullable, no
  default, no backfill in this phase — existing rows are valid as-is.
- No changes to `project_id`, no changes to any existing endpoint or DTO.
- Migration file cost: 1 new migration, additive-only, reversible by dropping the two new tables and the one new
  column.

### Phase 2 — Backfill / provisioning (data-only, still no API surface)

- One-time job (Bootstrap.Cli-style, matching the existing seeder pattern under `*.Infrastructure/Persistence/
  Seeding`): for every row in `projects`, create exactly one `channels` row with `type = 'Project'`,
  `project_id = projects.id`. This is the "auto-provisioned, system-managed" part of the target model — implemented
  as a backfill script today since there's no create-project event to hook (per §3).
- For every `repository_files` row where `project_id IS NOT NULL`, set `channel_id` to that project's Channel id.
  Given §2's finding that nothing currently writes `project_id`, this backfill is expected to affect zero rows in
  every environment today — worth confirming with a `SELECT count(*) FROM repository_files WHERE project_id IS NOT
  NULL` before running it, the same check `AddProjectOwnershipAndArchiving`'s own migration comment did for `projects`.
- Rows with `project_id IS NULL` are untouched (`channel_id` stays `NULL`) pending the Phase 0 decision on what "no
  channel" means going forward.

### Phase 3 — API (additive only)

- New `GET /api/v1/channels`, `GET /api/v1/channels/{id}/members` (read-only for now, consistent with "RBAC
  deferred" and "Custom channel creator TBD" — don't build a creation endpoint until that's decided).
- Add **optional** `channelId` to `RepositoryFileListQuery` (`FilesRepositoryContracts.cs:35`) and
  `RepositoryFileDetailDto` (`FilesRepositoryContracts.cs:15-27`), and wire `FilesRepositoryModuleExtensions.
  TryParseListQuery` to actually read a `channelId` query param (fixing, incidentally, the same class of gap this
  audit found for `projectId`). Add server-side filtering in `DatabaseFilesRepositoryQueryService.ListAsync`.
- Frontend: add `channelId` to `files.types.ts`'s `RepositoryFile`/`RepositoryFileListQuery` (additive fields,
  existing callers unaffected), update `files.client.ts`'s `buildFilesListPath` to send it.
- No existing route, verb, or required field changes. No breaking change in this phase.

### Phase 4 — Cutover decisions (separate, later, owner-reviewed; not part of this migration)

- Only after Phase 0's open questions are actually answered in production (not just decided on paper): consider
  whether upload (`RepositoryFileUploadDocument`) should accept a `channelId`, whether `project_id` gets deprecated
  in favor of joining through the Project channel, and — the big one — whether any RBAC enforcement (gating list/
  read/write by channel membership) gets proposed as its own, separately-approved decision record, per D-014 FR-2's
  explicit requirement that scoped visibility needs its own additive migration approval. This phase is intentionally
  unspecified here; it's the point at which "capture role for later" (constraint 4) turns into "enforce role," which
  this task's own constraints say not to do yet.
