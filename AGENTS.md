# A Square Internal System — Agent Instructions

These instructions apply to the entire repository. More specific `AGENTS.md` files may add constraints for a subdirectory but may not weaken this baseline.

## 1. Read before changing code

Read these documents in order:

1. `docs/internal-system/README.md`
2. `docs/internal-system/REQUIREMENTS_BASELINE.md`
3. `docs/internal-system/RBAC_POLICY.md`
4. `docs/internal-system/CANONICAL_DATA_MODEL.md`
5. `docs/internal-system/MODULE_OWNERSHIP.md`
6. `docs/internal-system/PUBLIC_SITE_RECONCILIATION.md`
7. `docs/internal-system/IMPLEMENTATION_SEQUENCE.md`
8. Applicable records under `docs/internal-system/decisions/`

If code, comments, issues or older notes conflict with these locked documents, stop and report the conflict. Do not silently choose a different rule.

## 2. Current repository baseline

- Repository: `a2mbyd/ASquare-System`
- The combined repository places the Next.js frontend under `frontend/`.
- The shared ASP.NET Core foundation uses the root solution, `src/`, and `tests/` structure.
- The root `features/` directory contains coordination documentation only; business features remain unimplemented unless their status is explicitly updated through the approved workflow.
- **Backblaze B2 is the only object store.** Files Repository, Reports, Chat attachments, Website Submissions, and Profile avatars all use `IFileObjectStore` → Backblaze B2. There is no local-disk fallback (`FileStorage:RootPath` is gone). Repo-root `.env` may contain mock `FileStorage__BackblazeB2__*` values so Compose can start the Host; **replace them with real B2 application-key credentials before testing any upload/download.** Never commit real keys.

Before every task, report the current branch, HEAD, working-tree state and relationship to `origin/main`. Preserve unrelated user and teammate changes.

## 3. Branch and mutation safety

- Follow the repository's approved branch convention once one exists.
- Until superseded, use `feat/shared-foundation`, `feat/internal-profiles`, `feat/internal-calendar` and `feat/internal-meeting-details` for the documented work streams.
- Start each feature branch from the latest reviewed `main`.
- Never edit, reset, rebase, force-push or delete a teammate's branch.
- Never commit, push, open a pull request or merge unless the task explicitly authorizes it.
- Do not combine unrelated features in one branch or migration.
- Do not rewrite published migration history.

### Feature coordination directory

- The root `features/` directory contains non-normative coordination documentation only. No production code, projects, migrations or tests belong there, and it must not override `AGENTS.md` or the normative documents under `docs/internal-system/`.
- In the integrated repository, backend production implementation stays under `src/Modules/`, backend automated tests stay under `tests/` and frontend production features stay under `frontend/src/features/`.

## 4. Implementation gates

Decision D-007 ratifies the dedicated internal database, `internal` schema, single `InternalSystemDbContext`, central migrations assembly, physical shared-foundation model, named constraints/indexes, table owners, migration ordering and authentication handoff contract. `InitialInternalFoundation` may be generated and applied only to disposable test/smoke-test PostgreSQL containers.

Before any later internal migration is generated, all of the following must be approved for that change:

- Physical ER diagram and data dictionary
- Exact PostgreSQL constraints and indexes
- One write owner for every table
- `DbContext` and migration ownership
- Migration ordering across modules
- Authentication identity-handoff contract

Public-site schema reconciliation remains mandatory before any migration or feature overlaps, references, adapts or manages public Website Content, Careers, Services, Submissions or other public-owned data. Exclusively internal migrations must not recreate or directly write public tables.

Logical tables in `CANONICAL_DATA_MODEL.md` are requirements, not automatic permission to create physical tables.

## 5. Non-negotiable data rules

- PostgreSQL is the canonical business-data store.
- Aggregate identifiers use UUIDs.
- Database names use lowercase `snake_case`.
- UTC instants use `timestamptz`; timed Calendar entries retain their applicable IANA time-zone identifier, while all-day entries (including `Project`) use date-only intent and store `time_zone_id = NULL` per D-009 decision G.
- Normal hard deletion of employees, business records, audit records and histories is prohibited.
- Historical foreign keys default to `RESTRICT` or `NO ACTION`.
- Editable aggregates use optimistic concurrency.
- Sensitive operations record actor, target, time and relevant before/after state.
- Every table has exactly one write-owning module.
- Other modules use application contracts or foreign keys and do not write another module's tables directly.
- Authorization scope comes from trusted database relationships and stored resource context, never from client-supplied scope alone.

## 6. Identity and authorization boundaries

Ratified by [D-028](docs/internal-system/decisions/D-028-IDENTITY-VS-ORGANIZATION.md), [D-035](docs/internal-system/decisions/D-035-REQUEST-IDENTITY-ADAPTER.md) and [D-037](docs/internal-system/decisions/D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md). This replaces the earlier "no passwords" rule.

- Human authentication **is in scope** for the backend: activation → credentials → MFA → access. Identity owns credentials, password hashing, sessions and refresh tokens, MFA enrollment (TOTP), activation and password-reset tokens, workers, machine clients and scopes. Identity owns nothing about employment.
- **Organization** owns employees, roles, departments and role assignments, and only Organization. Identity tables reference `employees.id` with a real foreign key; the JWT `sub` is `employees.id`.
- Cloudflare Tunnel provides network protection only. Cloudflare is not an identity source and no `Cf-Access-*` header is trusted.
- Business tables reference the local `employee_id`, not external provider subjects. `employee_identity_links` is kept at launch only because two consumers still read it (D-028 exception); no new code may depend on it.
- Employment status is Organization's (`PendingOnboarding`, `Active`, `Deactivated`). `Suspended` and `Locked` are credential-level security state in Identity, not employee status.
- Authorization is Organization role codes (`CEO`, `Administration`, `HeadOfDepartment`, `Employee`, defined once in `BuildingBlocks …Authorization.RoleCodes`) plus Administration Committee membership, **extended additively** by committee permissions per [D-042](docs/internal-system/decisions/D-042-COMMITTEE-PERMISSIONS.md): effective permissions (committee grants plus member-specific grants, catalog in `BuildingBlocks …Authorization.PermissionCodes`) can only add access, never remove it. Identity has no separate permission system; permissions are Organization data. Only the CEO manages committees and permissions, and Chat has no grantable permissions. Every `Active` employee may use Chat.
- Load active role assignments, department membership and organizational-group memberships separately.
- `HeadOfDepartment` is department-scoped.
- `Administration` is global, has no required department and has no fixed holder-count limit.
- Administration Committee membership is explicit and is never inferred from roles.
- The CEO has the highest business authority, but authentication, validation, concurrency and auditing remain mandatory.
- Active global `Administration` has default full management authority for Careers, Career Applications, Service Requests and Vendors under D-049; Meeting Booking rules are unchanged.
- The CEO does not receive automatic access to private Chat content.
- Identity writes audit events (sign-in, failed sign-in, lockout, password change, MFA enroll/reset, worker-secret operations) through `ISharedAuditEventWriter`. Identity's seeders must not write Organization tables.

## 7. Employment source of truth

- `employees` must not contain a current `job_title` column.
- Current title comes only from the single active `employee_job_assignments` row where `ended_at IS NULL`.
- Each employee has at most one active department membership; history is retained.
- Global administrators may have no active department.
- Roles, departments, job assignments and organizational groups use dated assignment records.

## 8. Owned feature constraints

### Profiles

- Profiles own only self-service profile fields and normalized skills.
- Employment name, email, title, department, status and roles come from their authoritative owners.
- Active employees may view the active directory; employees edit only their own permitted profile fields; CEO may edit any profile.
- **V1 scope note (does not change self/CEO authority):** [D-008](docs/internal-system/decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) is **Accepted / owner-ratified**. Profiles V1 biography and work phone are **implemented**. Profile photograph and normalized skills remain approved product requirements **deferred** by D-008 (not cancelled). Do **not** implement photograph or skills.

### Calendar

- Supported types: `DepartmentMeeting`, `EventDate`, `Project`, `ClientMeeting`, `OnSiteMeeting`.
- Active global `Administration` role holders may create and manage every supported Calendar type across departments; this owner-directed rule in D-048 supersedes narrower Administration rules in D-009.
- Visibility is type-derived. Never accept a user-selected visibility role.
- The `All` filter returns all and only entries visible to the caller.
- Hidden client meetings must not leak through IDs, counts, search, exports, participants or related records.
- Per [D-049](docs/internal-system/decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md), an active internal participant may view that participant's `ClientMeeting` and inherited Meeting Details; this grants no manage authority, and removed participants lose access.
- The schema-backed Projects module (`internal.projects`, see [D-041](docs/internal-system/decisions/D-041-PROJECTS-MODULE-UI-MERGE.md)) now provides full project-management capability — status, members, tasks, files, docs, chat — at `/projects/{id}`, surfaced via `/work/projects`. Calendar's own `Project` entry type retains no independent project-management concept; [D-040](docs/internal-system/decisions/D-040-PROJECTS-MODULE.md) is superseded by D-041.
- A `Project` has exactly one scope: `Department`, with exactly one required `department_id`, or `CompanyWide`, with `department_id` null.
- Project `start_date` and inclusive-deadline `end_date` are date-only values; `end_date >= start_date`, equality means one day, and no time or time-zone conversion applies.
- CEO and active global `Administration` role holders manage Projects of either scope. A `HeadOfDepartment` manages only `Department` Projects matching the Head's active department and active role scope; Employee or Administration Committee membership alone grants no authority. Manage means create, edit, reschedule and cancel, while preserving cancelled history.
- A department Project is visible only to CEO, active global `Administration` role holders and active employees currently in its department. A `CompanyWide` Project is visible to every active employee. Historical department membership grants no visibility.
- The `Projects` filter returns all and only authorized `Project` entries.
- Recurring series are deferred from version one.
- **Physical/behavior packet:** [D-009](docs/internal-system/decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified**. Decisions A–S govern Calendar V1. Calendar backend is **implemented** (module under `src/Modules/Calendar`, migration `20260909194410_AddCalendarEntries`); Meeting Details backend is **implemented** (module under `src/Modules/MeetingDetails`, migration `20260910165614_AddMeetingDetails`); recurrence remains deferred.

### Reports

- Upward routing remains Employee to department Head, Head to global Administration plus CEO, and Administration/committee to CEO.
- CEO-authored reports route downward in stages: all active global Administration holders, then all active Heads, then regular active Employees. Every recipient in a stage must approve before the next stage begins; a return at any stage returns the report to the CEO author with the comment visible in list/detail history.

### Meeting Details

- A maximum of one main details record belongs to an eligible calendar entry.
- Eligible parents: `DepartmentMeeting`, `ClientMeeting`, `OnSiteMeeting`.
- `EventDate` and `Project` are ineligible. (`Event` is the human/product label for the Calendar value `EventDate`.)
- Visibility is inherited exclusively from the parent calendar entry.
- Creating an action item does not automatically create a Task; V1 does not include a Task link column.
- **Physical/behavior packet:** [D-010](docs/internal-system/decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (MD-1 through MD-27). Meeting Details backend is **implemented** (migration `20260910165614_AddMeetingDetails`). Do not modify migrations 1–4.

## 9. Required quality checks

- Match established repository architecture and package-management conventions.
- Add unit, authorization and PostgreSQL integration tests appropriate to the change.
- Test positive and negative authorization paths, including cross-department and hidden-resource cases.
- Test concurrency, history preservation and database constraints where applicable.
- Run restore, build, relevant tests and repository-wide tests before requesting review.
- Report commands, results, changed files, migrations, risks and unresolved decisions.

## 10. Stop conditions

Stop and request direction when:

- A locked requirement is ambiguous or contradictory.
- A needed shared contract is owned by another branch and is not merged.
- A proposed migration overlaps the public website or another module.
- A task would require changing authentication or Cloudflare ownership.
- A migration or shared table has no ratified owner.
- Tests require unavailable infrastructure or credentials.
