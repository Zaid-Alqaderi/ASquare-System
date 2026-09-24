# A Square Internal System — Modules Audit

| | |
|---|---|
| Audit date | 2026-09-24 |
| Scope | Every module under `src/Modules`, plus the shared projects they depend on (`src/BuildingBlocks`, `src/Infrastructure`, `src/A.Square.InternalSystem.Host`) |
| Branch / HEAD | `integration/internal-system` @ `daf4bb6`, working tree clean, 0 behind / 68 ahead of `origin/main` |
| Mode | **Read-only audit.** No production code, migration or test was changed. Nothing was committed. |
| Purpose | Establish what each module contains, where modules overlap, and what is broken, **before** the workers are started and before further features are added. |

This file is non-normative. It does not override `AGENTS.md` or `docs/internal-system/*`. Where this audit finds that code
conflicts with those locked documents, it reports the conflict and does **not** pick a side (AGENTS.md §1, §10).

Evidence labels used throughout:

- **[verified]** — observed directly (code read, command run, or database inspected).
- **[inferred]** — follows from verified facts but the exact failure was not reproduced.
- **[open]** — cannot be decided from the repository; needs an owner decision.

---

## 1. Executive summary

The solution **builds cleanly** (0 warnings, 0 errors), the 13 unit-test projects and the architecture tests **pass**, and
the migration stream applies end-to-end on a fresh PostgreSQL 17 container (108 business tables created).
However, the **full test run fails: 916 tests, 769 passed, 146 failed, 1 skipped**, and the failures are not flakiness. They
trace to a small number of structural defects and overlaps. The system is **not ready to run the workers.**

### Blockers (fix before running anything)

| ID | Finding | Evidence |
|---|---|---|
| **B-01** | `WorkerAuthenticationMiddleware` returns **404 for every `/api/v1/*` request** that is not on a hard-coded allow-list. Calendar, Meeting Details, Vendor Directory, Task Management, Files Repository, Employment Portal and Profiles are all mounted under `/api/v1` and are therefore **unreachable over HTTP**. | [verified] code + 125 functional-test failures, all `Actual: NotFound` where a different status was expected, spread across those seven modules |
| **B-02** | The EF model contains a **phantom table `internal."StoredFileObjectEntity"`** that no migration creates. `StoredFileObjectLifecycle` and Chat's attachment FK are mapped to it, while the real table is `internal.stored_file_objects`. | [verified] snapshot line ~943; fresh database has only `stored_file_objects`. Chat attachment upload failures (503 / `DependencyUnavailable`, 7 Chat integration tests + 2 host tests) are **[inferred]** to be this defect |
| **B-03** | An **unencrypted ASP.NET Data Protection master key is committed to git** (`src/A.Square.InternalSystem.Host/keys/data-protection/key-*.xml`, added in `daf4bb6`). The file itself warns `the key below is in an unencrypted form`. `.gitignore` only excludes a repo-root `/keys/`. | [verified] `git ls-files` |

### High-severity structural findings

| ID | Finding |
|---|---|
| **H-01** | The **Identity module implements human authentication** (passwords, PBKDF2 hashes, MFA/TOTP, recovery codes, sessions, activation, password reset) — 14 tables that are **absent from the ownership matrix**. This contradicts AGENTS.md §6 ("The internal backend stores no employee password"; authentication is owned by another contributor). The architecture test that enforces "no password/secret fields" was amended to **exempt** Identity. |
| **H-02** | **Two parallel employee models**: `identity_employees` (Identity) and `employees` (Organization / Employment Portal). They are joined only by a string subject in `employee_identity_links`, not by a foreign key. There are also **three role vocabularies** (Identity roles/permissions, Organization roles, Chat business roles). |
| **H-03** | Architecture guard tests were **loosened to grandfather violations** instead of the violations being fixed (see §6.3). |
| **H-04** | `AddFilesRepository` migration **cannot be rolled back** (`Down()` drops `repository_files` before the table that depends on it; `2BP01`). |
| **H-05** | Documentation is **stale relative to code**: ownership doc says 8–9 migrations; there are **26**. 14 Identity tables and several others are undocumented. |
| **H-06** | **Constraint/index naming drift**: 92 of 542 constraints and 55 of 350 indexes have non-`snake_case` names (`PK_…`, `FK_…`, `IX_…`), all from the Website migrations. AGENTS.md §5 requires lowercase `snake_case`. |
| **H-07** | CORS allows only `GET, POST, PATCH, OPTIONS`, but 12 endpoints use `PUT`/`DELETE`. Cross-origin browser calls to them will fail preflight. |

### Medium-severity overlaps and inconsistencies

Two competing module architectures (§4.1), three URL prefixes (§5.8), two concurrency-token conventions (§5.9), department
UUIDs hard-coded in 7 places (§5.6), three malware-scanner abstractions (§5.5), Chat coupled to the Website.Submissions
outbox by magic strings (§5.4), write-owner ambiguity for `services*` and Website content tables (§5.2, §5.3), worker
robustness problems (§7).

The recommended order of work is in §10. **Several fixes are schema-affecting and therefore require the approval gates in
AGENTS.md §4 before any migration is generated**; those are marked.

---

## 2. Method and evidence

| Step | Command / action | Result |
|---|---|---|
| Repo state | `git branch`, `rev-parse`, `status`, `rev-list --left-right --count origin/main...HEAD` | see header |
| Build | `dotnet build A.Square.InternalSystem.slnx` | **0 warnings, 0 errors** |
| Model drift | `dotnet ef migrations has-pending-model-changes` (read-only) | "No changes" — i.e. the model *matches* the snapshot, **including the phantom entity** (B-02) |
| Tests | `dotnet test --solution A.Square.InternalSystem.slnx --no-build` (runner: Microsoft.Testing.Platform, per `global.json`) | 916 total / **146 failed** / 769 passed / 1 skipped, ~4 min. Reproduced independently by the repository owner's own run. |
| Real schema | Applied all 26 migrations to a **disposable** `postgres:17-alpine` container (removed afterwards) and queried `information_schema` / `pg_constraint` / `pg_indexes` | 108 business tables + `__ef_migrations_history`; no `StoredFileObjectEntity` table |
| Static analysis | Reads of every `*.csproj`, the Host `Program.cs`, DI extensions, DbContext, contributor catalog, migrations, controllers and minimal-API maps | throughout |

A first test invocation with `--logger trx` reported "zero tests ran"; that was an artefact of passing a VSTest-only flag to the
Microsoft.Testing.Platform runner and is **not** a finding about the code.

Not done (out of scope for a read-only audit, or blocked): no manual acceptance of any feature, no load testing, no review of
the `frontend/` tree, no review of Cloudflare/identity-provider integration (owned by another contributor), and the
`ide` MCP server failed to connect during the session (irrelevant to the findings).

---

## 3. Topology

### 3.1 Solution layout

```
A.Square.InternalSystem.slnx
├─ src/
│  ├─ A.Square.InternalSystem.Host                 ASP.NET Core composition root (Program.cs)
│  ├─ BuildingBlocks/
│  │   ├─ Domain.Abstractions                      IOptimisticallyConcurrent, base contracts
│  │   ├─ Application.Abstractions                 ICurrentEmployeeAccessor, IExternalRequestIdentityAccessor, …
│  │   ├─ Persistence.Abstractions                 IInternalModelConfigurationContributor, IInternalSystemDbSession, INotificationOutboxWriter
│  │   └─ FileStorage.Persistence.Configuration    ⚠ 2nd stored_file_objects mapping + write lifecycle (see B-02, O-07)
│  ├─ Infrastructure/
│  │   ├─ Persistence                              the ONE DbContext, ONE migration stream, ~14k lines of module services
│  │   ├─ Email (Resend)   └─ Turnstile (captcha)
│  ├─ Modules/                                     16 module roots (this audit)
│  └─ Tools/Bootstrap.Cli                          non-HTTP workforce bootstrap (D-011)
└─ tests/  13 projects
```

### 3.2 Layering rule used by most modules

`Api → Application → Domain`, `Infrastructure → Application + Domain`, `Persistence → Persistence.Abstractions + Domain`.
The Host references the `*.Api` projects (and some `*.Infrastructure`); the central `Persistence` project references
most modules' `Application`/`Domain`/`Infrastructure` and implements their ports. No project-reference cycle exists
(the architecture test `Production_project_graph_has_no_cycles_and_obeys_layer_boundaries` passes).

### 3.3 Size

641 `.cs` files in `src/Modules` (excluding `obj`/`bin`), ~48,000 lines. Central `Persistence` adds ~14,000 lines of module logic
(largest: `DatabaseEmploymentPortalCommandService` 2,664; `DatabaseCalendarCommandService` 1,684;
`DatabaseTaskManagementCommandService` 1,332; `SharedAuditCalendarSnapshotValidator` 1,273).

---

## 4. Module-by-module inventory

Legend for **Shape**: `A`=Api, `Ap`=Application, `D`=Domain, `I`=Infrastructure, `P`=Persistence (mapping-only project).
Lines are `.cs` lines in the module root. "Tests" counts `[Fact]/[Theory]` in the dedicated test project only; Identity, Chat,
Organization, Website and Careers have no dedicated unit-test project and are covered only by Functional / PostgreSQL tests.

### 4.0 Summary matrix

| Module | Shape | Files / lines | Tables (actual DB) | HTTP endpoints | Hosted services | Dedicated tests | Ownership-doc status |
|---|---|---|---|---:|---|---:|---|
| Identity | A Ap D I P | 160 / 7,132 | 18 | 35 | — | 0 | **Only 4 of 18 tables documented** |
| Organization | A Ap D I P | 25 / 2,009 | 11 (shared foundation) | 11 | — | 0 | Documented |
| Employment | Ap only | 2 / 592 | 0 | 0 | — | 3 | Documented (Bootstrap/D-011 contracts) |
| EmploymentPortal | A Ap D I | 11 / 2,553 | 0 own (writes Organization tables) | 15 | — | 28 | Documented (D-015) |
| Profiles | A Ap D I P | 8 / 703 | 1 | 5 | — | 15 | Documented (D-008) |
| SharedAudit | D P | 2 / 155 | 1 | 0 | — | 0 | Documented |
| Calendar | A Ap D I P | 24 / 4,168 | 3 | 8 | — | 50 | Documented (D-009) |
| MeetingDetails | A Ap D I P | 16 / 1,718 | 4 | 3 | — | 20 | Documented (D-010) |
| VendorDirectory | A Ap D I | 17 / 2,343 | 4 | 6 | — | 43 | Documented (D-012) |
| TaskManagement | A Ap D I | 20 / 2,802 | 3 | 13 | — | 19 | Documented (D-013) |
| FileStorage | Ap D I | 17 / 1,273 | 1 | 0 | — | 14 | Documented (D-014) |
| FilesRepository | A Ap D I | 18 / 2,022 | 3 | 9 | — | 28 | Documented (D-014) |
| Chat | A Ap D I P | 36 / 4,957 | 5 | 19 (+SignalR hub) | 1 (`ChatAttachmentReconciliation`) | 0 | Documented (no D-record) |
| Careers | A Ap D I P | 34 / 962 | 2 | 2 | — | 0 | Documented |
| Services | D P | 22 / 799 | 7 | 0 | — | 0 | Documented; **no application layer** |
| Website.Content | A Ap D I P | *(part of 229 / 13,328)* | 26 | 6 | — | 0 | Documented (D-026/027) |
| Website.Cms | A Ap D I P | *(part of Website)* | 9 | 18 | — | 0 | Documented |
| Website.Submissions | A Ap D I P | *(part of Website)* | 10 | 4 | 2 (`NotificationOutbox`, `AttachmentScan`) | 0 | Documented |

Total: **108 business tables** in the migrated schema.

> **Update 2026-09-24:** the layout inconsistency described in this section has been addressed (structure change only, no migration or
> schema change): every table-owning module now has a mapping-only `*.Persistence` project, and only `Host` and `Bootstrap.Cli` reference the
> central `Persistence` assembly (see `docs/internal-system/decisions/D-016-PERSISTENCE-PROJECT-LAYOUT.md`, accepted). The central-vs-module
> *logic* split described below still exists for the Pattern 1 modules.

### 4.1 Two competing module architectures

This is the single biggest design inconsistency and underlies several overlaps below.

| | **Pattern 1 — "central persistence"** | **Pattern 2 — "module-local EF"** |
|---|---|---|
| Modules | Profiles, Calendar, MeetingDetails, VendorDirectory, TaskManagement, FilesRepository, EmploymentPortal, FileStorage (partly) | Identity, Organization (service mgmt), Careers, Chat, Website.Content/Cms/Submissions |
| Where the query/command logic lives | In `src/Infrastructure/Persistence/Database*Service.cs`, implementing the module's `Application` port | In the module's own `Infrastructure` project, using `InternalSystemDbContext` directly |
| Who references central `Persistence` | Only Host (+ the `Persistence` project references the module) | The module's `Infrastructure` **references the writable `Persistence` assembly** |
| Consequence | Central project grows into a 14k-line "god project" that knows every module | Module `Infrastructure` depends on a project that in turn depends on other modules |

The architecture test `Only_host_references_the_central_writable_persistence_project` **now allows eight consumers**
(Host, Bootstrap.Cli, Careers/Identity/Organization/Website.Cms/Website.Content/Website.Submissions `.Infrastructure`); its
name still says "Only host". See H-03.

### 4.2 Identity — `src/Modules/Identity` (5 projects, 160 files, 7.1k lines)

**What it is.** A complete human and machine authentication service: employee accounts, credentials, activation, MFA,
sessions, password reset, roles/permissions, worker authentication (`internal-api`), machine clients and scopes, plus
development seeders.

**Tables (18):**
`identity_employees`, `identity_employee_credentials`, `identity_employee_sessions`, `identity_employee_activations`,
`identity_password_reset_tokens`, `identity_mfa_methods`, `identity_mfa_enrollments`, `identity_mfa_enrollment_tokens`,
`identity_mfa_challenges`, `identity_recovery_codes`, `identity_roles`, `identity_permissions`, `identity_role_permissions`,
`identity_employee_roles`, `identity_workers`, `identity_machine_clients`, `identity_machine_client_credentials`,
`identity_machine_client_scopes`.
Only the last four are in `MODULE_OWNERSHIP.md`. **14 tables are undocumented.**

**Endpoints (35).** Three URL families: `internal-api/v1/*` (workers: activation, auth, MFA enrollment/challenge, workers,
machine-clients), `api/v1/*` (employees, activation, sessions, passwords, mfa, authorization, `session/establish`, `me`).
`WorkerAuthenticationMiddleware` gates `internal-api/*` with a worker bearer token and 404s most of `api/v1/*` (see B-01).

**Cross-module surface.** The Host's `HumanAccessAuthenticationHandler` validates Identity-issued JWTs and emits
`sub = <identity employee id>`, `identity_provider = TemporaryProvider`. `ICurrentEmployeeContextResolver` then resolves the
Organization employee through `employee_identity_links` by that subject string. Chat additionally checks the `Chat.Use`
permission directly against `IAuthorizationStore` (Identity) in `Host/ChatUseAuthorization.cs`.

**Issues.** H-01, H-02, B-01. Hard-coded department UUID allow-list (`IdentityKnownDepartments`). Development seeders
(`IdentityEmployeeSeeder` employee `40000000-…-01`, `IdentityDevelopmentAdminSeeder`) create Identity employees that the Host's
`DevelopmentSeeding` must link by hand to Organization employees.

### 4.3 Organization — `src/Modules/Organization` (5 projects, 25 files, 2.0k lines)

**What it is.** Owner of the shared foundation (`departments`, `roles`, `organizational_groups`,
`organizational_group_memberships`) and — physically — *all* employment tables (`employees`, `employee_identity_links`,
`employee_job_assignments`, `employee_department_memberships`, `employee_role_assignments`, `employee_status_history`,
`employment_change_sets`). Also contains **department service management** (`api/internal/v1/departments/…/services`,
11 endpoints) implemented in `Organization.Infrastructure/ServiceManagement/EfServiceManagementService` (20 usages of the
`Services.Domain` entities).

**Issues.**
- Physical owner of the employment entities is Organization, logical write owner is EmploymentPortal (D-015) — the split is
  documented but means the *entity classes* and the *only writer* live in different modules (§5.1).
- Service management **writes `services*` tables owned by `Services`** while `Services` has no application layer (§5.2).
- Uses the `api/internal/v1` prefix; every other internal module uses `api/v1` (§5.8).

### 4.4 Employment — `src/Modules/Employment` (1 project, 2 files, 592 lines)

Contracts only: `CompanyBootstrapContracts.cs`, `CompanyManifest.cs`. Consumed by `Bootstrap.Cli` and by central
`Persistence` (`DatabaseCompanyWorkforceBootstrapService`, `DatabaseCompanyIdentityLinkBootstrapService`,
`DatabaseDevelopmentSampleDataService`). This is the **non-HTTP D-011 bootstrap path** and is intentionally separate from
EmploymentPortal. Name overlap with `EmploymentPortal` is confusing; there are three ways to create an employee (§5.1).

### 4.5 EmploymentPortal — `src/Modules/EmploymentPortal` (4 projects, 11 files, 2.6k lines)

HTTP portal for hiring, activation, deactivation, promotion, transfer, role and committee changes and CEO handover
(`api/v1/employment/*`, 15 endpoints, minimal API). Owns no tables of its own; writes the Organization employment tables
through `DatabaseEmploymentPortalCommandService` (2,664 lines — the largest file in the repository). Depends on
`Organization.Application` for the committee-membership contract. **Unreachable over HTTP today (B-01).** Its 17 functional
tests all fail with 404 for that reason.

### 4.6 Profiles — `src/Modules/Profiles` (5 projects, 8 files, 703 lines)

`employee_profiles` (biography, work phone). D-008 defers photograph and skills — correctly not implemented. 5 endpoints
(`api/v1/profiles`). Unreachable (B-01); 12 functional tests fail. Directory listing overlaps with three other "list
employees" endpoints (§5.1).

### 4.7 SharedAudit — `src/Modules/SharedAudit` (2 projects, 2 files, 155 lines)

`shared_audit_events` only: a Domain entity and a mapping. **The writer (`SharedAuditEventWriter`) and seven per-module snapshot
validators live in central Persistence** (~3,000 lines including `SharedAuditCalendarSnapshotValidator` at 1,273 lines).
The module is therefore a shell; all behaviour is in the central project.

### 4.8 Calendar — `src/Modules/Calendar` (5 projects, 24 files, 4.2k lines)

`calendar_entries`, `calendar_entry_participants`, `calendar_external_participants`. Minimal API `api/v1/calendar` (8
endpoints). Visibility is type-derived and implemented in central Persistence (`CalendarVisibility.cs`). 50 unit tests pass;
17 functional tests fail (B-01). Hard-codes the Events department UUID in **application code and in a SQL CHECK constraint**
(§5.6). Owns the narrow port `ICalendarMeetingDetailsParentAccess` used by MeetingDetails.

### 4.9 MeetingDetails — `src/Modules/MeetingDetails` (5 projects, 16 files, 1.7k lines)

`meeting_details`, `meeting_discussion_points`, `meeting_decisions`, `meeting_action_items`. `api/v1/calendar/{id}/detail`
(3 endpoints). `MeetingDetails.Application` references `Calendar.Application` (allowed, narrow contract). A
`MeetingDetailsForUpdateCommandInterceptor` is registered globally on the shared DbContext (module-specific SQL rewriting on
the shared context — see §5.10). Functional tests (10) fail (B-01).

### 4.10 VendorDirectory — `src/Modules/VendorDirectory` (4 projects, 17 files, 2.3k lines)

`vendors`, `vendor_contacts`, `vendor_service_offerings`, `vendor_links`. Minimal API `api/v1/vendors` (6 endpoints). Hard-codes
the Events department UUID (§5.6). Functional tests (10) fail (B-01).

### 4.11 TaskManagement — `src/Modules/TaskManagement` (4 projects, 20 files, 2.8k lines)

`tasks`, `task_assignments`, `task_assignment_status_history`. `api/v1/tasks` (13 endpoints). `InternalSystemDbContext.PrepareChanges`
contains **task-specific logic** (copies `RowVersion` into `TaskAssignmentStatusHistory.VersionAfter`) — module behaviour inside
the shared context (§5.10). 46 functional tests fail (B-01).

### 4.12 FileStorage — `src/Modules/FileStorage` (3 projects, 17 files, 1.3k lines) **plus** `src/BuildingBlocks/FileStorage.Persistence.Configuration`

Object-store abstraction (Azure Blob / local FS) and file scanners. `stored_file_objects` is written **by two different
code paths** and mapped by **two different classes** — see B-02 and §5.7. Consumed by FilesRepository, Chat and
Website.Submissions.

### 4.13 FilesRepository — `src/Modules/FilesRepository` (4 projects, 18 files, 2.0k lines)

`repository_files`, `repository_file_versions`, `repository_file_access_audit_events`. `api/v1/files` (9 endpoints). Its
migration is not reversible (H-04). 12 functional tests fail (B-01).

### 4.14 Chat — `src/Modules/Chat` (5 projects, 36 files, 5.0k lines)

`chat_conversations`, `chat_conversation_members`, `chat_messages`, `chat_message_events`, `chat_attachments`. REST
(`api/internal/v1/chat`, 19 endpoints incl. a staff-directory controller) plus a SignalR hub (`/hubs/chat`). Contains its own
attachment storage, scanning and reconciliation code and a 1,511-line `EfChatRepository`.

**Issues.**
- The **entity classes live in `Chat.Persistence`** (`ChatEntities.cs`) while `Chat.Domain` holds a single 117-line file, so
  the Domain project is nearly empty and the "Persistence" project is not mapping-only.
- Attachment upload depends on the phantom `StoredFileObjectEntity` (B-02).
- Its **own role vocabulary** `ChatStaffBusinessRole`, a third role system (H-02).
- Writes email notification rows into `notification_outbox`, a **Website.Submissions-owned** table (§5.4).
- Its own scanner abstraction (`IChatAttachmentScanner`), separate from FileStorage's `IFileScanner` (§5.5).
- `Chat.Infrastructure` references the Npgsql provider directly and `FileStorage.Persistence.Configuration` via
  `InternalsVisibleTo` (an internals-sharing arrangement that couples two modules' assemblies).

### 4.15 Careers — `src/Modules/Careers` (5 projects, 34 files, 962 lines)

`career_opportunities`, `opportunity_skills`. 2 public endpoints. `Careers.Infrastructure` references `Website.Content.Domain`
and the writable `Persistence` assembly; `Website.Submissions.Infrastructure` references `Careers.Domain`. Careers and Website
therefore depend on each other in both directions at the module level (no project cycle).

### 4.16 Services — `src/Modules/Services` (2 projects, 22 files, 799 lines)

Seven tables (`services`, `service_revisions`, `service_catalogs`, `service_catalog_revisions`, `service_catalog_entries`,
`service_publication_events`, `service_catalog_publication_events`) with **Domain + Persistence only**. There is no Application
or Infrastructure project. The writers are elsewhere (§5.2).

### 4.17 Website — `src/Modules/Website` (15 projects, 229 files, 13.3k lines)

The public-site source of truth (D-026/D-027), split into three sub-modules.

- **Website.Content** — 26 tables (company/home/contact/legal CMS roots and revisions, `website_departments`,
  `portfolio_*`), public read API `api/v1/{site,home,contact,departments,legal-documents}` (6 endpoints).
- **Website.Cms** — 9 tables (7 `*_publication_events`, `content_authorization_audit_events`, `content_baseline_applications`),
  authoring API `api/v1/cms/*` (18 endpoints), development seeding (`WebsitePublishedContentDevelopmentSeeder`, which also
  seeds Services and Careers reference data).
- **Website.Submissions** — 10 tables (`career_applications`, `cv_files`, `service_requests`, `service_request_attachments`,
  `meeting_bookings`, `meeting_types`, three `*_status_history`, `notification_outbox`), public POST API (4 endpoints),
  **two in-process background workers**, and the Turnstile/Email integrations.

Concurrency uses `long RowVersion` here (Chat too), while the D-007 convention is `Guid RowVersion` (§5.9). All 93 uppercase
constraint names originate in these migrations (H-06).

---

## 5. Overlaps

Numbering is stable so later work can refer to it.

### 5.1 O-01 — Employee, role and identity concepts are duplicated

| Concept | Implementation A | Implementation B | Implementation C |
|---|---|---|---|
| Employee record | `identity_employees` (Identity: name, email, status, `department_id`, lockout counters) | `employees` + `employee_*` history tables (Organization) | — |
| Creating an employee | `Identity.CreateEmployeeHandler` (`POST api/v1/employees`, dev-only path) | `EmploymentPortal` `POST api/v1/employment/employees` | `Bootstrap.Cli` / `DatabaseCompanyWorkforceBootstrapService`; plus `DevelopmentSeeding` and `IdentityEmployeeSeeder` |
| Roles | `identity_roles` / `identity_permissions` / `identity_employee_roles` | `roles` / `employee_role_assignments` (Organization) | `ChatStaffBusinessRole` enum (Chat) |
| Department of an employee | `identity_employees.department_id` (scalar, allow-list of 3 UUIDs) | `employee_department_memberships` (dated history) | — |
| Status | `identity_employees.status` (`Pending/Active/Suspended/Locked/Disabled/Offboarded`) | `employees.employment_status` + `employee_status_history` | — |
| Listing employees | `Identity GET api/v1/employees` | `EmploymentPortal GET api/v1/employment/employees`, `Profiles GET api/v1/profiles` (directory), `Chat GET api/internal/v1/staff` | — |

The two employee tables are linked only **by data**: the Identity employee GUID is written into
`employee_identity_links.subject_id` under a "temporary" provider. There is no foreign key and no shared lifecycle, so an
employee deactivated in EmploymentPortal is **not** automatically suspended in Identity (and vice-versa) **[verified by
absence of any cross-write; behaviour not exercised]**. AGENTS.md §7 designates Organization/EmploymentPortal as the employment
source of truth; Identity's `department_id` and `status` contradict that.

**Recommendation.** Decide (see D-01, §10) whether Identity is (a) removed from this repository, (b) reduced to
worker/machine authentication only (what `MODULE_OWNERSHIP.md` ratifies), or (c) formally ratified with a new decision record
and an FK/lifecycle contract to `employees`. Do not start workers against two employee models.

### 5.2 O-02 — `services*` tables have no owning application layer

`MODULE_OWNERSHIP.md`: *Services* owns the seven `service*` tables. Reality **[verified]**:
`Services` contains only Domain + Persistence. The writers are `Organization.Infrastructure/ServiceManagement/EfServiceManagementService`
(20 entity usages) and the development seeder in `Website.Cms.Infrastructure` (16). `Website.Content.Infrastructure` and
`Website.Submissions.Infrastructure` read them. So the documented owner has **no write path**, and the actual writers are two
other modules. Either the doc is wrong or the code is misplaced.

### 5.3 O-03 — Website.Cms writes Website.Content-owned roots

`MODULE_OWNERSHIP.md`: *Website.Content* owns the company/home/contact/legal CMS roots and revisions; *Website.Cms* owns the
publication-event, authorization-audit and baseline tables. `WebsiteCmsStore` in Cms.Infrastructure directly manipulates
Content entities (≥60 `Set<…Revision>`/root usages: `HomePageContentRevision`, `DepartmentRevision`,
`CompanyProfileRevision`, `ContactPageContentRevision`, …). Under the "one write owner per table" rule this is a cross-module
write. It may be the intent of D-027 (Cms = management layer over Content) but the ownership doc does not say so **[open]**.

### 5.4 O-04 — Chat is coupled to Website.Submissions through `notification_outbox`

- Owner of `notification_outbox` is **Website.Submissions**.
- Chat enqueues rows through `INotificationOutboxWriter` (implemented in central Persistence).
- The **Website.Submissions worker** `NotificationOutboxBackgroundService` contains Chat email templates and switches on the
  **string literals** `"ChatDirectMessage"`, `"ChatMemberAdded"`, `"ChatMemberRemoved"` that are separately declared in
  `Chat.Infrastructure/ChatNotificationConstants.cs`. Nothing enforces that the two lists stay in sync.
- Migration `ExpandNotificationOutboxAggregateTypes` widened a CHECK constraint to make this work.

The outbox should be an owner-neutral shared component (or owned by the Email/notifications infrastructure), with each
producer registering its own template.

### 5.5 O-05 — Three malware-scanner abstractions and two upload-scanning flows

`IFileScanner` (FileStorage), `IMalwareScanner` (Website.Submissions, with `UnconfiguredMalwareScanner`), `IChatAttachmentScanner`
(Chat). Scan status vocabularies are also separate (`FileScanStatuses`, the `stored_file_objects.scan_status` CHECK, Chat
attachment states). Submissions scans **asynchronously in a background worker**; Chat scans **inline** and reconciles in a
hosted service; FilesRepository scans in `DatabaseFilesRepositoryCommandService`.

### 5.6 O-06 — Department and identity constants hard-coded in many places

The three seeded department UUIDs (`10000000-…-01/02/03`) are re-declared **[verified]** in:
`Organization.Domain/FoundationReferenceData.cs` (canonical), `Identity.Application/IdentityKnownDepartments.cs`,
`Calendar.Application/CalendarKnownIds.cs`, **`Calendar.Persistence` (inside a SQL CHECK expression)**,
`VendorDirectory.Application/VendorDirectoryAuthorization.cs`, `Persistence/SharedAuditCalendarSnapshotValidator.cs`, and
`Website.Cms.Infrastructure/.../WebsitePublishedContentReferenceData.cs`. `IdentityKnownDepartments.IsAllowed` rejects any
department that is not one of the three, so **adding a fourth department cannot succeed through Identity**.

### 5.7 O-07 — Two mappings and two writers for `stored_file_objects`

| | `FileStorage.Persistence.Configuration` (BuildingBlocks) | `FileStorage.Infrastructure` (Modules) |
|---|---|---|
| Mapping class | `FileStorageModelConfigurationContributor` → `StoredFileObjectEntity` (internal class, 8 columns, weaker CHECKs) | `FileStorageModelConfigurationContributor` → domain `StoredFileObject` (7 CHECKs, ratified by D-014) |
| In the contributor catalog? | **No** | Yes |
| Writer | `StoredFileObjectLifecycle` (used by Chat) | `DatabaseStoredFileObjectService` (used by FilesRepository) |

Two classes share one name; only one is applied to the model. The unapplied one still supplies the entity type that Chat's
navigation property points at, so EF discovers it by convention and maps it to a **differently-named, non-existent
table** (B-02). Result: two entity types "for" one table, two write paths, and a broken FK in the snapshot.

### 5.8 O-08 — Three URL prefixes

| Prefix | Modules |
|---|---|
| `api/internal/v1/…` | Organization (`departments…`), Chat, staff directory |
| `api/v1/…` | Calendar, MeetingDetails, VendorDirectory, TaskManagement, FilesRepository, EmploymentPortal, Profiles, Identity (human), Website (public + `cms`) |
| `internal-api/v1/…` | Identity worker/machine endpoints |

The worker middleware treats `api/v1` as the public/BFF surface (allow-list) and `internal-api` as worker-only. Modules
that are internal-only but sit under `api/v1` are the ones blocked by B-01. Nothing documents which prefix means what.

### 5.9 O-09 — Two optimistic-concurrency conventions

`Guid RowVersion` (D-007 `IOptimisticallyConcurrent`, regenerated in `InternalSystemDbContext.PrepareChanges`) is used by the
ratified internal modules (13 usages). `long RowVersion` is used by Chat, Website.Cms and other Website tables (21 usages), with
different request/response contracts (`ExpectedRowVersion: long` vs `RowVersion: Guid`).

### 5.10 O-10 — Module behaviour inside the shared DbContext

`InternalSystemDbContext.PrepareChanges` hard-codes: append-only guards for six specific entities, a global "no hard delete"
rule, normalisation for four aggregates, and Task-specific `VersionAfter` propagation. `MeetingDetailsForUpdateCommandInterceptor`
is added to every context. These are correct behaviours but they live in the shared kernel, so each module addition edits it.

### 5.11 O-11 — "Meeting" appears in three unrelated places [open]

Calendar `ClientMeeting`/`OnSiteMeeting`/`DepartmentMeeting`, MeetingDetails, and public `meeting_bookings`/`meeting_types`
(Website.Submissions). No code links a public booking to a calendar entry **[verified by search of Submissions
handlers; not exhaustively]**. AGENTS.md §4 requires public-site reconciliation before any module "overlaps, references,
adapts or manages public … Submissions"; whether bookings should ever become Calendar entries is an unanswered product
question.

---

## 6. Defects

### 6.1 B-01 — `/api/v1` allow-list makes internal modules unreachable

`Identity.Api/Middleware/WorkerAuthenticationMiddleware.cs`. For any path under `/api/v1` it calls `next` only when the path
is (a) `session/establish`, `session/logout`, `me`, `cms/*`, (b) in Development, `employees` or `activation`, (c) a public
website GET (`site`, `home`, `contact`, `submission-settings`, `departments`, `career-opportunities`, `legal-documents`,
`meeting-bookings/availability`) or public POST (`meeting-bookings`, `service-requests`, career applications). Otherwise it sets
**404 and returns**. `/api/v1/{calendar,profiles,vendors,tasks,files,employment}` are on no list.

The `api/internal/v1` modules (Chat, Organization) and `internal-api/*` are unaffected, which is why those tests pass.

*Impact.* 125 functional tests fail with 404 (Calendar 17, MeetingDetails 10, Vendor 10, Task 46, Files 12, Profiles 12, EmploymentPortal
17, plus `HostFoundationTests.No_business_routes_are_exposed`). The remaining 2 functional failures are Chat host tests caused by B-02.
`git log` shows the middleware was last edited before those modules were integrated, so this looks like an **integration
miss** rather than a design decision **[inferred]**.

*Fix options* (needs a decision, D-02): move internal modules to a prefix the middleware ignores; or invert the middleware so it
only guards `internal-api` and `/api/v1` public-website paths are opened explicitly by the Website modules themselves
(anonymous attribute / endpoint metadata) rather than by a path list in Identity.

### 6.2 B-02 — Phantom `StoredFileObjectEntity` table

Chain of cause **[verified]**: (1) `Chat.Persistence.ChatAttachmentEntity.StoredFileObject` is typed
`StoredFileObjectEntity`; (2) the contributor that would configure that type is not in the catalog; (3) EF discovers the type by
convention and maps it to `internal."StoredFileObjectEntity"` (snapshot line ~943, PascalCase, breaking naming rules);
(4) the snapshot also carries the Chat FK to that table; (5) the hand-edited `AddFilesRepository` migration drops and recreates
the *real* table `stored_file_objects` and re-points `fk_chat_attachments_stored_file_object` at it — so the **database is
right and the model is wrong**, and `has-pending-model-changes` cannot see it because it compares model to snapshot, not to
the database.

*Runtime effect* **[inferred]**: `StoredFileObjectLifecycle.Stage` / `SetScanResultAsync` and any query that includes
`ChatAttachment.StoredFileObject` target a table that does not exist → Chat uploads fail closed with
`ASQ-CHAT-ATTACHMENTS-UNAVAILABLE` / `DependencyUnavailable` / HTTP 503 (matches the observed test output; the exact
`42P01` was not captured).

*Fix* (needs approval, D-03): make Chat and `StoredFileObjectLifecycle` use the single ratified `FileStorage.Domain.StoredFileObject`
and delete `StoredFileObjectEntity` and the BuildingBlocks contributor. Because the snapshot contains the phantom entity, the next
generated migration would emit `DropTable("StoredFileObjectEntity")` which would fail on a real database — it must be
hand-trimmed. **This is a migration change and is gated by AGENTS.md §4 / D-007**; do not generate it without approval, and do
not rewrite migrations 1–26.

### 6.3 H-03 — Architecture guard tests loosened

| Test | Original intent (name) | Now |
|---|---|---|
| `Only_host_references_the_central_writable_persistence_project` | Only Host depends on `Persistence` | asserts a list of **8** allowed consumers |
| `Employee_has_no_job_title_and_production_sources_declare_no_password_or_secret_fields` | No secrets/passwords in production types | excludes Identity sources (`IsIdentityModuleSource`, `AllowsIdentitySecretMembers`) |

Both tests are green, which hides H-01 and O-01. They should either be tightened after the Identity decision or renamed to
say what they now enforce.

### 6.4 H-04 — `AddFilesRepository` cannot be reverted

`Down()` drops `repository_file_access_audit_events`, then **`repository_files`**, then `repository_file_versions`, then
`stored_file_objects`. `repository_file_versions` has a FK to `repository_files`, so PostgreSQL raises
`2BP01: cannot drop table internal.repository_files because other objects depend on it`. It also does not recreate the earlier
narrow `stored_file_objects` table or restore the chat FK. Reproduced by
`ChatFeatureIntegrationTests.Member_archive_and_storage_removed_migrations_roll_back_and_reapply_cleanly`.
Published migrations must not be rewritten (AGENTS.md §3); this needs a decision on whether rollback is a supported
operation at all (D-05).

### 6.5 H-05 — Documentation drift

- `MODULE_OWNERSHIP.md` v1.8 and `IMPLEMENTATION_SEQUENCE`: "8 / 8 / 1 / 1 / 1" and a nine-migration story. Actual: **26**
  migrations + 26 designers (incl. Identity ×5, Website ×5, Chat ×6, `DropEntraRoleAssignmentAuditEvents`).
- 14 Identity tables absent (see 4.2). `meeting_types`, `service_request_attachments` etc. are covered only by the family entry.
- `MODULE_STRUCTURE_INVENTORY.md` (2026-09-24) says Identity/Organization employees are "Not touched … no merge, FK".
- `tools/debug-module-inventory.py` uses Windows path separators (`"\\"`), writes a log file to the repo root, and refers to
  roots that no longer exist (`Submissions`, `Departments`, `ContentGovernance`); it produces no useful output on macOS.
- No decision records exist for Identity, Chat, or the Website Submissions workers.

### 6.6 H-06 — Constraint and index naming

Measured on the migrated database: **92 / 542 constraints** and **55 / 350 indexes** carry uppercase names. Per migration:
`AddWebsiteSourceOfTruth` 93 upper/145 lower, `AddCanonicalDepartmentOwnership` 24/20, `AddHomeContactPublicationEvents` 2/16,
`AddMeetingBookingStatusHistory` 2/1, `AddMeetingTypesAndServiceRequestLink` 5/5. Table and column names are all lowercase.
Many are also truncated by PostgreSQL's 63-character limit (`FK_company_value_revisions_company_profile_revisions_company_p~`).
This violates AGENTS.md §5 and makes the constraint inventories in the PostgreSQL proof tests unstable.

### 6.7 H-07 — CORS method list

`HostWebServiceCollectionExtensions.AddInternalFrontendCors` allows `GET, POST, PATCH, OPTIONS`. Endpoints using `PUT`/`DELETE`
**[verified]**: Organization (2× `PUT`), Calendar (`PUT …/participants`), Identity (`PUT employees/{id}`, `DELETE …/roles/{id}`),
Chat (4× `PUT`, 2× `DELETE`), VendorDirectory (`PUT vendors/{id}`). Only matters if the frontend is cross-origin; the correct
fix is to allow the methods (or convert the verbs) once the routing question is settled.

### 6.8 B-03 — Committed Data Protection key

`src/A.Square.InternalSystem.Host/keys/data-protection/key-913f4121-…xml` is tracked in commit `daf4bb6`. It is a live AES-256/HMAC
master key (valid 2026-09-23 → 2026-12-22) in plaintext. The key value was **not** reproduced in this audit. Anything protected
by it (auth cookies, anti-forgery tokens, and any `IDataProtector` payloads in Identity) should be treated as compromised
if this repository is, or ever becomes, shared. Remediation: rotate, `git rm --cached`, ignore `**/keys/`, persist keys to a
secure store in deployed environments. History rewriting is a separate decision and is **not** proposed here.

### 6.9 Test-suite failures, by cause

| Group | Count | Cause |
|---|---:|---|
| Functional tests — internal modules return 404 (Calendar 17, MeetingDetails 10, Vendor 10, Task 46, Files 12, Profiles 12, EmploymentPortal 17, `HostFoundationTests` 1) | 125 | B-01 |
| Functional Chat host tests — 503 on attachment upload | 2 | B-02 [inferred] |
| PostgreSQL Chat attachment/scan/reconciliation tests | 7 | B-02 [inferred] (`ASQ-CHAT-ATTACHMENTS-UNAVAILABLE`, `DependencyUnavailable`, `Assert.True` on stored-object state) |
| PostgreSQL Chat migration rollback | 1 | H-04 |
| PostgreSQL "persistence proof" tests for Calendar (1), MeetingDetails (2), Vendor (2), Task (2), Files (2), EmploymentPortal (2) | 11 | Stale assertions: they count *whole-schema* objects (`Expected 9, Actual 26`; `Expected 4, Actual 6`; first mismatching name is `FK_meeting_booking_status_history_meeting_bookings`), so they break as soon as later migrations add tables/constraints. They need to be scoped per table. [inferred from messages] |
| Passing | 769 | unit tests, architecture tests, all module unit projects, Bootstrap CLI |

Check: functional 125 + 2 = **127**; PostgreSQL 7 + 1 + 11 = **19**; total **146** (matches the runner).

---

## 7. Worker and background-service readiness

Three hosted services run **inside the API host**; the Identity "workers" are external processes that authenticate to
`internal-api`.

| Service | Module | Behaviour | Risks found |
|---|---|---|---|
| `NotificationOutboxBackgroundService` | Website.Submissions | Polls `notification_outbox` every `PollIntervalSeconds`, sends email via Resend, backoff up to 60 min, dead-letter after `MaxAttempts` | (1) Rows are marked `Processing` by a read-then-update **with no lock or claim token**; two host instances can pick the same rows → **duplicate emails** **[inferred; no locking code found]**. (2) Nothing resets a row stuck in `Processing` (the query selects only `Pending`/`Failed`), so a crash between claim and send **loses the notification permanently** **[verified from the query]**. (3) Also sends Chat emails (O-04). |
| `AttachmentScanBackgroundService` | Website.Submissions | Scans `service_request_attachments` and `cv_files` with `IMalwareScanner` | Registered with `UnconfiguredMalwareScanner` unless configured; separate from FileStorage scanners (O-05). |
| `ChatAttachmentReconciliationHostedService` | Chat | Reconciles abandoned uploads and deleted attachments | Depends on `stored_file_objects` (B-02). |

Observations from the test log **[verified]**: when the test database container is disposed, both Submissions workers log a
stack trace on every loop until shutdown — the loops are correctly resilient, but they are not cancelled with the test host,
so the run output is very noisy.

`appsettings.json` enables the submission workers by default (`Enabled: true`). **Recommendation:** do not start the API host
with workers enabled against a shared database until B-02 and the `Processing` recovery issue are fixed.

---

## 8. Table ownership reconciliation

Counts are from the migrated database (108 tables). "Doc" = `MODULE_OWNERSHIP.md` v1.8.

| Owner (per code) | Tables | Documented? | Note |
|---|---:|---|---|
| Organization / EmploymentPortal | 11 | yes | physical (Organization.Domain) vs logical (EmploymentPortal) writer split |
| Identity | 18 | **4 of 18** | 14 undocumented |
| Profiles | 1 | yes | |
| SharedAudit | 1 | yes | writer lives in central Persistence |
| Calendar | 3 | yes | |
| MeetingDetails | 4 | yes | |
| VendorDirectory | 4 | yes | |
| TaskManagement | 3 | yes | |
| FileStorage | 1 | yes | two mappings (O-07) |
| FilesRepository | 3 | yes | |
| Chat | 5 | yes | |
| Careers | 2 | yes | |
| Services | 7 | yes | no write path in owner (O-02) |
| Website.Content | 26 | yes | Cms writes them (O-03) |
| Website.Cms | 9 | yes | |
| Website.Submissions | 10 | yes | `notification_outbox` shared with Chat (O-04) |
| **Total** | **108** | | |

Every table has exactly one **mapping** owner (no duplicate `ToTable` names in the applied catalog). The "one write owner" rule is
violated or ambiguous for `stored_file_objects`, `notification_outbox`, `services*` and the Website content roots.

---

## 9. Compliance with `AGENTS.md`

| Rule | Status |
|---|---|
| §5 UUID aggregate ids, snake_case names, `timestamptz` | Tables/columns OK; **constraint/index names violate** (H-06) |
| §5 hard deletion prohibited | Enforced globally in `PrepareChanges` (good) |
| §5 optimistic concurrency on editable aggregates | Present; two conventions (O-09) |
| §5 one write owner per table | Violations/ambiguity listed in §8 |
| §6 no employee password stored; authentication owned by others | **Conflict** — Identity stores password hashes, MFA secrets, sessions (H-01) |
| §7 employment source of truth | **Conflict** — Identity duplicates status/department (O-01) |
| §4 migrations need approved owner/contracts | 19 migrations after #8 (Identity, Website, Chat, Outbox…) have no D-record for Identity/Chat/Website-submissions outbox |
| §3 don't rewrite published migrations | Respected; but B-02 and H-04 cannot be fixed without a *new* migration (approval needed) |
| §9 tests for authorization, concurrency, constraints | Present for ratified modules; **none** dedicated for Identity, Chat, Organization, Website, Careers; 146 currently red |
| §10 stop conditions | H-01, O-03, migration ownership for Identity/Chat/Website are stop-and-ask items |

---

## 10. Recommended clean-up sequence

Nothing below has been executed. Steps marked ⚠ change schema or ownership and need explicit approval first.

**Phase 0 — safety (no schema, small, reversible)**
1. B-03: rotate/remove the committed key; add `**/keys/` to `.gitignore`. *(security; decide on history rewrite separately)*
2. Disable the Website.Submissions workers (`Workers:*:Enabled=false`) on any shared database until Phase 2 is done.

**Phase 1 — make the API reachable (code only)**
3. B-01: decide the routing model (D-02), then fix the middleware/prefixes. Re-run the 125 affected functional tests; they should turn green
   without touching the modules (the 2 Chat host tests depend on B-02).
4. H-07: align CORS methods with the verbs actually used.

**Phase 2 — correctness (⚠ needs migration approval)**
5. B-02 / O-07: collapse to a single `StoredFileObject` mapping and one write path; author a **new, hand-trimmed** corrective
   migration (never edit 1–26). Re-run the 7 affected Chat tests.
6. Worker robustness: claim tokens or `FOR UPDATE SKIP LOCKED`, and a stale-`Processing` sweeper.
7. H-04: decide whether rollback is required; if yes, add a forward-fix strategy rather than editing the published `Down()`.

**Phase 3 — structural decisions (owner decisions, then code)**
8. H-01/O-01: Identity scope decision and the employee FK/lifecycle contract. Then update or delete the two exempted architecture
   tests.
9. O-02, O-03, O-04, O-05: assign owners — give `Services` an application layer or move its writers; document Cms↔Content; make
   the outbox and scanners shared, owner-neutral components.
10. O-06: one source for department/role constants (read from `Organization.Domain`, never re-declare in SQL).
11. O-09: pick one concurrency token type.
12. H-06: naming-normalisation strategy for Website constraints (a new migration renaming objects, or an accepted exception).

**Phase 4 — tests and docs**
13. Re-scope the eleven "persistence proof" tests to per-table assertions.
14. Add dedicated test projects for Identity, Chat, Organization, Website, Careers.
15. Update `MODULE_OWNERSHIP.md`, `MODULE_STRUCTURE_INVENTORY.md`, inventory tooling; write decision records for whatever Identity/Chat/Outbox
    end up being.

### Decisions needed from the owner

| # | Question | Blocks |
|---|---|---|
| **D-01** | Is the Identity module's human authentication (passwords/MFA/sessions) in scope for this repository, given AGENTS.md §6? | Phase 3, H-01, H-03 |
| **D-02** | Which URL prefix is the "internal, authenticated" surface, and should path allow-lists live in Identity middleware at all? | B-01 |
| **D-03** | Approve a corrective migration for the stored-object mapping (and its exact shape)? | B-02 |
| **D-04** | Who owns `notification_outbox` and the scanners going forward? | O-04, O-05 |
| **D-05** | Is migration rollback a supported operation (H-04)? | H-04 |
| **D-06** | Should public `meeting_bookings` ever create Calendar entries (O-11)? | public-site reconciliation |

---

## Appendix A — Migration stream (26 + snapshot)

| # | Migration | Domain | Documented in ownership doc |
|---:|---|---|---|
| 1 | `20260903050237_InitialInternalFoundation` | shared foundation | yes |
| 2 | `20260908212048_AddSharedAuditFoundation` | audit | yes |
| 3 | `20260908212823_AddEmployeeProfiles` | profiles | yes |
| 4 | `20260909180000_AddIdentityModule` | **identity (hand-timestamped)** | **no** |
| 5 | `20260909190000_AddIdentityWorkers` | **identity** | partly |
| 6 | `20260909194410_AddCalendarEntries` | calendar | yes (listed as #4) |
| 7 | `20260910165614_AddMeetingDetails` | meeting details | yes (listed as #5) |
| 8 | `20260911180000_AddMfaEnrollmentTokens` | **identity** | no |
| 9 | `20260911200000_AddWorkerSecretRotation` | **identity** | no |
| 10 | `20260913123411_AddMachineClientScopes` | identity | partly |
| 11 | `20260916104546_AddWebsiteSourceOfTruth` | website | D-026 |
| 12 | `20260916132411_AddCanonicalDepartmentOwnership` | website/org | D-027 |
| 13 | `20260917155434_AddHomeContactPublicationEvents` | website | D-027 |
| 14 | `20260917173745_AddMeetingBookingStatusHistory` | website | no |
| 15 | `20260918111649_AddMeetingTypesAndServiceRequestLink` | website | no |
| 16 | `20260918202831_AddVendorDirectory` | vendors | yes (listed as #6) |
| 17 | `20260919103856_AddChatAndFileStorageFoundation` | chat + file storage | no record |
| 18 | `20260919114927_AddChatAttachmentConcurrencyToken` | chat | no |
| 19 | `20260919115130_AddChatEventReplayPosition` | chat | no |
| 20 | `20260919120000_ExpandNotificationOutboxAggregateTypes` | outbox/chat | no |
| 21 | `20260920005925_AddTaskManagement` | tasks | yes |
| 22 | `20260920131432_AddChatMemberArchive` | chat | no |
| 23 | `20260920134945_AddChatAttachmentStorageRemoved` | chat | no |
| 24 | `20260920151313_AddFilesRepository` | files | yes — **Down broken (H-04); rewrites `stored_file_objects`** |
| 25 | `20260921153136_ExpandEmploymentPortalOperations` | employment portal | yes (D-015) |
| 26 | `20260924000000_DropEntraRoleAssignmentAuditEvents` | cleanup | D-027 |
| — | `InternalSystemDbContextModelSnapshot` | — | contains phantom `StoredFileObjectEntity` (B-02) |

(26 migrations, each with a Designer, plus one model snapshot.)

## Appendix B — Project reference graph (production)

Only the non-obvious edges are listed; every module follows `Api→Application→Domain`, `Infrastructure→Application+Domain`.

- `Host → *.Api`, `Careers.Infrastructure`, `Chat.Application`, `Chat.Infrastructure`, `Identity.Infrastructure`,
  `Organization.Infrastructure`, `FileStorage.Infrastructure`, `Website.{Content,Cms,Submissions}.Infrastructure`, `Persistence`, `Email`, `Turnstile`
- `Persistence → ` `Organization.{Domain,Application,Persistence}`, `Profiles.{Domain,Application,Persistence}`,
  `Calendar.{Domain,Application,Persistence}`, `MeetingDetails.{Domain,Application,Persistence}`,
  `Employment.Application`, `EmploymentPortal.{Domain,Application}`, `VendorDirectory.{Domain,Application,Infrastructure}`,
  `TaskManagement.{Domain,Application,Infrastructure}`, `FileStorage.{Domain,Application,Infrastructure}`,
  `FilesRepository.{Domain,Application,Infrastructure}`, `SharedAudit.{Domain,Persistence}`, `Identity.Persistence`,
  `Careers.Persistence`, `Chat.Persistence`, `Services.Persistence`, `Website.*.Persistence`, `FileStorage.Persistence.Configuration`
- **Back-edges into `Persistence`**: `Careers.Infrastructure`, `Identity.Infrastructure`, `Organization.Infrastructure`,
  `Website.Content.Infrastructure`, `Website.Cms.Infrastructure`, `Website.Submissions.Infrastructure`, `Bootstrap.Cli`
- Cross-module: `MeetingDetails.Application → Calendar.Application`; `EmploymentPortal.Application → Organization.Application`;
  `FilesRepository.Application → FileStorage.{Application,Domain}`; `Chat.Infrastructure → FileStorage.{Application,Persistence.Configuration}`,
  `Organization.Domain`; `Chat.Persistence → Organization.Domain, FileStorage.Persistence.Configuration`;
  `Careers.Infrastructure → Website.Content.Domain, Organization.Domain`; `Website.Submissions.Infrastructure → Careers.Domain,
  Services.Domain, Website.Content.Domain, FileStorage.Application, Email, Turnstile`; `Website.Cms.* → Website.Content.Domain, Services.Domain`;
  `Organization.Infrastructure → Services.Domain`; `Bootstrap.Cli → FileStorage.Infrastructure`.

## Appendix C — Hard-coded identifiers

| Value | Meaning | Declared in |
|---|---|---|
| `10000000-0000-0000-0000-000000000001/02/03` | IT Solutions / Marketing / Events departments | Organization.Domain, Identity.Application, Calendar.Application, Calendar.Persistence (SQL), VendorDirectory.Application, Persistence (audit validator), Website.Cms.Infrastructure |
| `20000000-…-01/02/03/04` | Employee / HeadOfDepartment / Administration / CEO role ids | Organization.Domain |
| `30000000-…-01` | Administration Committee | Organization.Domain |
| `40000000-…-01` | Development Identity employee | Identity.Infrastructure seeder, Host `DevelopmentSeeding` (5 occurrences) |

## Appendix D — Route inventory by prefix

```
api/internal/v1/departments/…            Organization.Api (service management, 11)
api/internal/v1/chat                     Chat.Api (19)
api/internal/v1/staff                    Chat.Api StaffDirectory
api/v1/calendar                          Calendar.Api (8)             ← blocked by B-01
api/v1/calendar/{id}/detail              MeetingDetails.Api (3)       ← blocked
api/v1/vendors                           VendorDirectory.Api (6)      ← blocked
api/v1/tasks                             TaskManagement.Api (13)      ← blocked
api/v1/files                             FilesRepository.Api (9)      ← blocked
api/v1/profiles                          Profiles.Api (5)             ← blocked
api/v1/employment                        EmploymentPortal.Api (15)    ← blocked
api/v1/{site,home,contact,departments,legal-documents}   Website.Content (public)
api/v1/cms/*                             Website.Cms (18)
api/v1/{career-opportunities,meeting-bookings,service-requests,submission-settings}   Careers / Website.Submissions (public)
api/v1/{employees,activation,sessions,passwords,mfa,authorization,session/*,me}      Identity (human; only session/*, me allowed)
internal-api/v1/{activation,auth,mfa/*,worker*,machine-client*}                       Identity (worker-authenticated)
/hubs/chat                               SignalR (Chat)
```

## Appendix E — What passes today (so it is not re-audited)

Solution build; ArchitectureTests (16, with the caveats in §6.3); Calendar (50), MeetingDetails (20), Profiles (15), VendorDirectory (43),
TaskManagement (19), EmploymentPortal (28), FilesRepository (28), FileStorage (14), Employment (3) and Bootstrap CLI (13) unit tests; ~203 of
222 PostgreSQL integration tests; ~81 of 208 functional tests (Identity, Website, Careers, Organization and Chat REST paths).
