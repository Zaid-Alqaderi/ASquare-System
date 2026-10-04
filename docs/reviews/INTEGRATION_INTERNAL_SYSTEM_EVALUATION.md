# Evaluation of the `integration/internal-system` branch

> **Status:** non-normative review. This does not override `AGENTS.md` or anything under `docs/internal-system/`. Where the review finds a conflict with those documents, it is listed as a decision to make, not as a rule change.
>
> **Snapshot:** branch `integration/internal-system`, HEAD `4eeb5e6`. The branch is 70 commits ahead of `origin/main` and 0 behind, and the working tree was clean when this was written. None of this integration is on `main` yet.
>
> **Date:** 2026-09-24

---

## 0. Summary

1. **The backend is broad and mostly well built. The frontend is almost entirely unwired.**
   - The backend has 18 module roots, 100 projects, a single `InternalSystemDbContext`, 27 migrations and about 900 tests.
   - All 15 routed frontend pages render hardcoded mock data. The only live backend call is `GET /api/v1/me`, made by the auth gate.
   - A typed API client that lists about 120 backend paths already exists, but almost nothing calls it.
2. **Three concepts are duplicated on the backend.**
   - **Employees, roles and departments** exist twice: Organization owns `employees` and `roles`, while Identity has its own `identity_employees`, `identity_roles` and `identity_permissions`. There are also two authorization models and two employee-management APIs.
   - **File storage** has two storage interfaces, three virus-scanner abstractions and two `FileScanStatuses` enums whose values differ (`Infected` vs `Malicious`).
   - **Public-site Services and Content** are each written by modules that don't own them. Services data is spread across Services, Submissions, Organization and Cms, and Content tables are written by Cms.
3. **The docs and the code have drifted apart.**
   - The docs ratify 9 migrations and about 8 backend modules. The code has 27 migrations and 18 modules.
   - Identity (human login with passwords), Chat and Website.Cms have no ratified decision record.
   - Identity's password storage directly contradicts AGENTS.md §6 and `AUTHENTICATION_HANDOFF_CONTRACT.md`.
4. **The system is not production-ready yet.** The main gaps:
   - No backend Dockerfile and no production migration path.
   - No token refresh: the session silently dies after 15 minutes.
   - No `UseForwardedHeaders`, so auth cookies lose the `Secure` flag behind Cloudflare Tunnel.
   - No CSRF protection.
   - No frontend CI or tests.
   - The file-attachment scanner for Submissions is a stub.
   - A Data Protection key is still in git history.

---

## 1. Repository structure map

```
/
├── A.Square.InternalSystem.slnx          100 projects (matches the .csproj files on disk exactly)
├── src/
│   ├── A.Square.InternalSystem.Host/     single ASP.NET Core host (all modules, auth, CORS, health)
│   ├── BuildingBlocks/                   Application/Domain/Persistence abstractions
│   │   └── FileStorage.Persistence.Configuration   ⚠ module-specific write service in BuildingBlocks
│   ├── Infrastructure/
│   │   ├── Persistence/                  InternalSystemDbContext, all 27 migrations, most Database*Service implementations
│   │   ├── Email/                        Resend
│   │   └── Turnstile/                    Cloudflare Turnstile verification
│   ├── Modules/                          18 module roots (see §2)
│   └── Tools/Bootstrap.Cli/              Development-only workforce/identity/migrate/backup tool
├── tests/                                13 projects (unit, functional, PostgreSQL integration, architecture)
├── frontend/                             Next.js 16 app (internal workspace), port 3002
├── infrastructure/cloudflare/            tunnel, zero-trust, human-identity/MFA/machine-identity workers and frontends
├── docker/infrastructure/postgres/       Postgres 17 + pgAdmin
├── docker/infrastructure/clamav/         ClamAV
├── docs/                                 internal-system (normative), chat, security
├── features/                             coordination docs only (non-normative)
├── scripts/                              verify/status helpers (stack via docker-compose.dev.yml)
└── tools/                                bootstrap manifests, debug-module-inventory.py ⚠
```

### 1.1 Stray or local-only items

| Item | Tracked? | Action |
|---|---|---|
| `tools/debug-module-inventory.py` | **tracked** | Remove. It is a debug script that writes `debug-*.log`. |
| `debug-*.log` at the repo root | ignored | Delete locally. |
| `artifacts/` (host logs, migration SQL, acceptance output) | ignored | Fine, but consider cleaning it up. |
| `keys/` (MFA pending-proof PEMs, `.bak` copies, `data-protection/`) | ignored | Fine locally. **A Data Protection key XML was committed in `daf4bb6` and deleted in `95b5b45`, so it is still in history. Rotate it.** |
| `.env` files (root, `frontend/`, `docker/infrastructure/postgres/`, `infrastructure/cloudflare/tunnel/`) | ignored | Fine. |
| `storage/`, `TestResults/` | ignored, empty | Fine. |
| `src/Modules/MODULES_AUDIT.md` | tracked | Written at `daf4bb6` and partly out of date: fixes B-01, B-02, B-03 and H-07 have since landed. Merge it into this report or refresh it. |

`bin/` and `obj/` are correctly ignored (`.gitignore` lines 2–3).

---

## 2. Backend module inventory

Layer letters: A = Api, App = Application, D = Domain, I = Infrastructure, P = Persistence. An empty `I` means the Infrastructure project exists but registers nothing.

| Module | Layers | Routes | Ratified? | Notes |
|---|---|---|---|---|
| Calendar | A App D I(empty) P | `/api/v1/calendar` | D-009 | Matches the docs. Recurrence is deferred. |
| MeetingDetails | A App D I(empty) P | `/api/v1/calendar/{id}/details` | D-010 | Matches. |
| Profiles | A App D I(empty) P | `/api/v1/profiles` | D-008 | Biography and work phone only, which is correct. |
| TaskManagement | A App D I(empty) P | `/api/v1/tasks` | D-013 | Matches. |
| VendorDirectory | A App D I(empty) P | `/api/v1/vendors` | D-012 | Matches. `features/08` is stale ("Not started"). |
| FilesRepository | A App D I(empty) P | `/api/v1/files` | D-014 | Manual acceptance is pending. |
| FileStorage | App D I P (no Api) | – | D-014 | Shared storage service. |
| EmploymentPortal | A App D I(empty), no P | `/api/v1/employment/*` | D-015 | Writes Organization's tables. |
| Employment | App only | – | D-011 | Bootstrap manifest used by the CLI and Persistence. |
| Organization | A App D I(empty) P | `api/internal/v1/departments/{id}/services…` | D-007 | Owns the workforce tables, but its API serves **Services** management. |
| Identity | A App D I P (about 150 files) | `api/v1/{sessions,passwords,mfa,employees,activation,authorization,me,session/*}`, `internal-api/v1/*` | **No** (only the worker/machine slice is in the ownership table) | Separate employee, role and permission model, plus password credentials. |
| Chat | A App D I P | `api/internal/v1/chat`, `api/internal/v1/staff`, `/hubs/chat` | **No** | Entities live in Persistence, not Domain. Disabled unless `Chat:Persistence:Enabled` is set. |
| SharedAudit | D P | – | Yes | The writer lives in central Persistence. |
| Services | D P only | none of its own | D-027 (owner) | Has no write path of its own (see §3.3). |
| Careers | A App D I P | `GET api/v1/career-opportunities[/{slug}]` | D-026/D-027 | Read-only. `ICareerOpportunityManagementService` has no implementation, and `AddInternalCareersApi` is never called. |
| Website/Content | A App D I P | `GET api/v1/{site,home,contact,departments,legal-documents}` | D-026/D-027 | Public read API. |
| Website/Cms | A App D I P | `api/v1/cms/*` | **No explicit record** | Writes Content's tables. |
| Website/Submissions | A App D I P | `POST api/v1/{service-requests,meeting-bookings,…/applications}`, `GET submission-settings` | D-027 (partial) | Runs 2 background workers. No internal review API. |

### 2.1 Structural inconsistency between modules

- **Seven modules have empty Infrastructure projects:** Calendar, MeetingDetails, Profiles, TaskManagement, VendorDirectory, FilesRepository and EmploymentPortal. Organization's is also empty. Their real services live in `src/Infrastructure/A.Square.InternalSystem.Persistence/Database*Service.cs` and are registered in `InternalPersistenceExtensions.cs`.
- **Chat, Identity and the Website modules** keep their repositories inside their own Infrastructure projects.

That gives two different architectural patterns in one codebase. Pick one and document it. The simplest option is to keep the central-Persistence pattern and delete the empty Infrastructure projects.

### 2.2 Persistence and migrations

- There is **one DbContext and one migrations assembly**, which is consistent with D-007. **No table is mapped by two modules.**
- **27 migrations exist, but the docs ratify 9.** The migrations that have no decision record: `AddIdentityModule`, `AddIdentityWorkers`, `AddMfaEnrollmentTokens`, `AddWorkerSecretRotation`, `AddMachineClientScopes`, `AddMeetingBookingStatusHistory`, `AddMeetingTypesAndServiceRequestLink`, the five Chat migrations, `ExpandNotificationOutboxAggregateTypes` and `AddNotificationOutboxClaimedAt`.
- **Ordering risk.** The Identity migrations use hand-set timestamps (`20260909180000` and `…190000`) that sort *before* `AddCalendarEntries`, which the docs publish as migration #4. Any database that has already applied Calendar would pick up Identity out of order.
- **A published migration was edited.** Commit `95b5b45` changed the `Down()` method of `20260920151313_AddFilesRepository`. That migration had already been pushed to `origin/integration/internal-system`, though not to `main`.
- **Two lineages were merged.** The designer snapshots show two migration streams that were generated separately and joined at the hand-timestamped `20260924000000_DropEntraRoleAssignmentAuditEvents`. The final snapshot is correct, but the intermediate designer files are not consistent with each other.
- **Naming and concurrency conventions are mixed.**
  - About 92 constraints and 55 indexes from the Website migrations use uppercase `PK_/FK_/IX_` names, which violates the snake_case rule.
  - Row versions are `Guid` in the ratified modules but `long` in Chat and Website.

---

## 3. Overlapping and redundant modules (backend)

### 3.1 Employees, roles and departments are modelled twice (critical)

| Concept | Organization (ratified) | Identity (not ratified) |
|---|---|---|
| Employee | `employees` (`Organization.Domain/FoundationEntities.cs`) | `identity_employees` (`Identity.Persistence/Configurations/EmployeeConfiguration.cs`) |
| Status | `PendingOnboarding`, `Active`, `Deactivated` | `Pending`, `Active`, `Suspended`, `Locked`, `Disabled`, `Offboarded` |
| Department | `employee_department_memberships` (dated history) | `identity_employees.DepartmentId` column plus `IdentityKnownDepartments.cs` |
| Roles | `roles`, `employee_role_assignments` | `identity_roles`, `identity_employee_roles`, `identity_permissions`, `identity_role_permissions` |
| Management API | `/api/v1/employment/employees` (EmploymentPortal: hire, activate, promote, transfer, deactivate) | `/api/v1/employees` (`[DevelopmentOnly]`: create, update, suspend, offboard) |
| Authorization | Role codes, used by Calendar, Tasks, Vendors, Files, Cms and others | Permission names, used by Chat (`Host/ChatUseAuthorization.cs`) |

- **The two are bridged loosely.** An `employee_identity_links` row stores the Identity employee ID as the external subject (`Host/DevelopmentSeeding.cs`, `TemporaryHumanJwtExternalRequestIdentityAccessor.cs`). There is no foreign key between `identity_employees` and `employees`.
- **Identity writes Organization's tables.** `IdentityDevelopmentAdminSeeder.cs` writes `employees`, `employee_role_assignments` and `employee_identity_links`, which breaks the one-write-owner rule.
- **It conflicts with the locked docs.** AGENTS.md §6 says the backend stores no passwords, and so do `AUTHENTICATION_HANDOFF_CONTRACT.md` line 3 and `CANONICAL_DATA_MODEL.md` line 38. Yet `identity_employee_credentials` and `Pbkdf2PasswordHasher` both exist. `ArchitectureTests` explicitly exempts Identity from the no-secrets check.
- **Role-code strings are copied in 7 places:** `CalendarAuthorization`, `TaskManagementAuthorization`, `VendorDirectoryAuthorization`, `FilesRepositoryAuthorization`, `ServiceManagementAccess`, `CmsContentAccess` and `EmploymentPortalRoleCodes`. There are also inline literals in `ProfilePatchModels.cs` and `CompanyManifest.cs`.

**Recommendation.** Keep Organization as the single source of truth for employee, role and department data. Reduce Identity to credentials, sessions, MFA, workers and machine clients, keyed by `employee_id` through `employee_identity_links`. Drop Identity's employee, role and department duplicates and its permission system, or map permissions onto Organization roles. Put the role codes in one shared constants class. **This needs an owner decision, because it touches authentication (AGENTS.md §10).**

### 3.2 File storage and scanning

| Duplicate | Where |
|---|---|
| `IFileStorage` (path-based, local only), used by Chat and Submissions, vs `IFileObjectStore` (local or Azure Blob), used by FilesRepository | `FileStorage.Application`, registered in `FileStorageInfrastructureExtensions.cs` |
| Two writers for `stored_file_objects`: `StoredFileObjectLifecycle` (Chat) and `DatabaseStoredFileObjectService` (FilesRepository) | `BuildingBlocks/FileStorage.Persistence.Configuration` and central Persistence |
| Three scanners: `IFileScanner` (FileStorage), `IMalwareScanner` (Submissions; its only implementation is `UnconfiguredMalwareScanner`) and `IChatAttachmentScanner` (Chat; ClamAV and Development implementations) | three modules |
| Two `FileScanStatuses` enums: `Infected` vs `Malicious` | `FileStorage.Domain`, `Website.Submissions.Domain/Security` |
| Submissions keeps its own file metadata (`cv_files`, `service_request_attachments`) instead of using `stored_file_objects` | Submissions |

**Recommendation.** Use one `IFileObjectStore`, one `IFileScanner` backed by ClamAV, one scan-status vocabulary and one writer for `stored_file_objects`, all owned by FileStorage. Move `StoredFileObjectLifecycle` out of BuildingBlocks.

### 3.3 Public-site Services, Content and Careers

- **Services** has tables but no application layer. It is written by `Website.Submissions.Infrastructure/ServiceManagement/ServiceManagementCommandHandler.cs`, exposed by `Organization.Api/Controllers/DepartmentServicesController.cs`, authorized in `Organization.Application/ServiceManagement/ServiceManagementAccess.cs`, and seeded by the Cms development seeder. **Four modules touch one table set.**
- **Content and Cms:** Content owns the tables and the public read API. Cms writes those same entities through `WebsiteCmsStore`. Cms's own tables are only the publication events and an authorization audit table.
- **Careers** is read-only and has dead management contracts. Career *applications* live in Submissions.

**Recommendation.** Either give Services its own Application and Api layers, moving the handler out of Submissions and the controller out of Organization, or formally fold Services into Website.Content. Likewise, either merge Cms into Content, since a CMS is the write side of content, or ratify Cms as the write owner.

### 3.4 Audit and history tables

`shared_audit_events` exists alongside `employment_change_sets`, `employee_status_history`, `repository_file_access_audit_events`, `content_authorization_audit_events`, 10 `*_publication_events` tables and 4 `*_status_history` tables. EmploymentPortal writes both its own change sets and SharedAudit. Identity writes no audit events at all.

**Recommendation.** Domain history tables are fine and required by the no-hard-delete rule. What should be unified is the "who did what" audit, which should go through `ISharedAuditEventWriter`, including for Identity's sensitive operations.

### 3.5 Notification outbox

The outbox is owned by Submissions, but Chat enqueues into it too. The Submissions worker hard-codes `"ChatDirectMessage"`, `"ChatMemberAdded"` and `"ChatMemberRemoved"` (`NotificationOutboxBackgroundService.cs:197`). **Recommendation:** move the outbox into a shared Notifications building block or module that has an extensible handler registry.

### 3.6 Smaller redundancies

- `Calendar.Persistence/SuppressUnratifiedCalendarForeignKeyIndexConvention.cs` is never referenced; the central convention is the one in use.
- Five near-identical `*JsonStrictObjectParser` classes exist (Calendar, MeetingDetails, TaskManagement, VendorDirectory, EmploymentPortal). Extract one into BuildingBlocks.
- Calendar still keeps local department-ID copies, including inside a SQL CHECK constraint, instead of using `WellKnownDepartmentIds`.
- The comment in the Chat infrastructure extensions (lines 36–38) says Chat tables are "absent from the approved model", which is no longer true.

---

## 4. Frontend structure evaluation

### 4.1 How pages are rendered

```
app/<route>/page.tsx  →  <Workspace page="…"/>  (features/dashboard/components/Workspace/Workspace.tsx)
                      →  features/pages/index.tsx (PageFeature switch)
                      →  features/pages/<x>/<X>Page.tsx (thin wrapper, empty components/index.ts)
                      →  features/dashboard/components/FeaturePage/FeaturePage.tsx (1,495 lines, one mock branch per feature)
```

The frontend has no route groups, no `middleware.ts`, no route handlers and no server actions. `next.config.mjs` defines no rewrites or proxy.

| Route | Data source |
|---|---|
| `/`, `/dashboard` | MOCK (an inline `Dashboard()` in `Workspace.tsx`) |
| `/calendar` | MOCK (`CalendarPage.tsx`, `initialEvents`) |
| `/tasks`, `/projects`, `/meetings`, `/employees`, `/vendors`, `/files`, `/admin-accounts` | MOCK (`FeaturePage.tsx`; created items only live in local state) |
| `/careers`, `/services`, `/content`, `/website-management` | STATIC placeholders |
| `/service-request` | Renders **nothing**, because `FeaturePage` has no branch for it |
| Whole app | REAL session check through `GET /api/v1/me` (`shared/providers/AuthProvider.tsx`) |

### 4.2 Frontend duplication and dead code

- **Two app shells.** `Workspace.tsx` has its own sidebar, header, search, theme toggle, chat drawer and skills modal. The unused `shared/layouts/WorkspaceLayout.tsx` together with `shared/components/Sidebar` and `Topbar/*` contains the *only* real logout (`useSignOut`) and current-user (`useCurrentEmployee`) wiring.
- **Three dashboards:** `features/calendar/components/Dashboard.tsx`, `shared/components/Dashboard.tsx` and the inline one in `Workspace.tsx`. Only the inline one is used.
- **Two theme systems:** `ThemeProvider`, `theme.store` and `useTheme` are dead; `Workspace` writes `localStorage` directly.
- **Two mock datasets:** `shared/data/mock-data.ts` and `features/dashboard/data/workspace.data.ts` (together with `workspace.service.ts`).
- **Two UI barrels:** `shared/components/ui/index.ts` and `index.tsx`. The `.tsx` one is shadowed and never resolved.
- **Two department lists:** `features/draft-activation/departments.ts` and `shared/config/departments.config.ts`, plus hardcoded `'marketing'|'it'|'events'` slugs, while the backend uses UUIDs.
- **Dead feature code:**
  - `features/draft-activation/DraftEmployeesPage.tsx`, the only real employee UI, is not routed.
  - `features/service-request/*`, `features/contact/*` and `shared/components/MeetingBooking/*` are public-website components inside the internal app.
  - `features/auth/` is empty.
  - `features/pages/*/components/index.ts` files are all empty.
- **The current user is mocked.** `Workspace` shows `users[0]` from mock data even though AuthGate has already loaded the real employee.

### 4.3 Mock UI that violates locked rules

These must not simply be wired up as they are:

- **Projects** have status, progress, a manager and a team. AGENTS.md §8 says a Project is only a Calendar date-range entry.
- **Meetings** have `linkedTaskId`. D-010 says V1 has no Task link.
- **The skills modal** lets users add skills. D-008 defers skills.
- **The mock roles** are `ADMIN`, `MANAGEMENT`, `DEPARTMENT_MANAGER`, `EMPLOYEE` and `FREELANCER`. The RBAC policy defines CEO, Administration, HeadOfDepartment and Employee, plus Administration Committee membership.

### 4.4 Package hygiene

- Next `^16` is paired with React 18.3.1; Next 16 expects React 19.
- `present` and `scripts` are stray dependencies and should get a supply-chain review.
- There is no ESLint dependency, no test runner and no frontend CI.
- `frontend/Dockerfile` copies the full `node_modules` instead of using `output: "standalone"`.

---

## 5. Frontend–backend linkage

### 5.1 Endpoint matrix

"Declared" means the path exists in `frontend/src/shared/lib/api/api.config.ts` (`API_PATHS`).

| Area | Backend | Declared in the frontend client | Called by a UI | Status |
|---|---|---|---|---|
| Session `/api/v1/me` | ✅ | ✅ | ✅ | **LINKED** |
| Logout `/api/v1/session/logout` | ✅ | ✅ | only from the dead Sidebar | Dead caller |
| Identity employees and activation | ✅ (dev-only) | ✅ | only from the dead DraftEmployeesPage | Dead caller; returns 404 outside Development |
| Profiles | ✅ | ✅ typed and parsed | ❌ | Client ready, no UI |
| Calendar | ✅ | ✅ paths only | ❌ | No types; the mock shape is incompatible |
| Meeting Details | ✅ | ✅ paths only | ❌ | No types |
| Tasks | ✅ | ✅ paths only | ❌ | The mock shape is incompatible |
| Files | ✅ | ✅ paths only | ❌ | The mock shape is incompatible; needs multipart upload |
| Vendors | ✅ | ✅ paths only | ❌ | |
| Employment Portal (15 routes) | ✅ | ✅ paths only | ❌ | |
| Authorization (roles) | ✅ | ✅ paths only | ❌ | |
| Chat REST (19 routes) + `/hubs/chat` | ✅ | ✅ REST paths only | ❌ | No `@microsoft/signalr` dependency |
| Cms drafts and publish | ✅ | ✅ | ❌ | A `GET` on `cms.home` or `cms.company` returns 404; reads use `/draft` |
| Organization service management | ✅ | partly | ❌ | |
| `GET /api/internal/v1/departments` | ❌ | ✅ | – | **Frontend-only (would 404)** |
| `/api/v1/content` | ❌ | ✅ | – | **Frontend-only (would 404)** |
| Public site (`site`, `home`, `contact`, `departments`, `legal-documents`, `career-opportunities`, `service-requests`, `meeting-bookings`, `submission-settings`) | ✅ anonymous | ❌ | – | Intended for the public website, not this app |
| Identity `sessions/*`, `passwords/*`, `mfa/*`, `internal-api/*` | ✅ | ❌ | – | Correctly not browser-exposed; used by the Cloudflare workers |
| `/health/live`, `/health/ready` | ✅ | ❌ | – | Operational endpoints |

### 5.2 Contract alignment

- **There is no OpenAPI or Swagger and no type generation.** Frontend types are hand-written.
- **Profiles, `/me` and Identity employees** match the backend DTOs.
- **Calendar, Tasks and Files** have no real frontend types. The mock shapes (for example `day` and `time` strings, department slugs, `fileSize` strings) are incompatible with `CalendarEntryDetailDto`, `TaskDetailDto` and `RepositoryFileDetailDto`.
- **Enum serialization is inconsistent.** The backend doesn't register `JsonStringEnumConverter`, so the Identity `EmployeeStatus` serializes as a number, while `/me` returns a string.

### 5.3 Authentication chain

1. The human-identity frontend (port 3000) and its worker verify credentials and issue an RSA-signed MFA pending proof (`keys/mfa-pending-proof-*.pem`).
2. The MFA frontend (port 3001) calls `POST /api/v1/session/establish`.
3. The Host sets the HttpOnly, SameSite=Lax cookies `identity_access` (15 minutes) and `identity_refresh` (14 days).
4. The main frontend (port 3002) sends requests with `credentials: "include"`.
5. The Host's `HumanAccess` scheme reads the cookie or a Bearer token. The fallback policy is deny.

Cookie names, CORS origins and ports all line up. The gaps:

| Gap | Impact |
|---|---|
| No browser-reachable refresh. `/api/v1/sessions/refresh` is `NotExposed` and expects the token in the request body, but the token lives in an HttpOnly cookie. | Every session breaks after 15 minutes, and nothing handles the resulting 401. |
| No `UseForwardedHeaders` | Behind Cloudflare Tunnel, `Request.IsHttps` is false, so cookies lose the `Secure` flag. Client IPs used for rate limiting are also wrong. |
| No CSRF protection (no antiforgery token or custom-header check; some endpoints don't check `Content-Type`) | Exposure to cross-subdomain requests under `*.a-square.org`. |
| No Cloudflare Access (`Cf-Access-*`) handling. `TemporaryHumanJwtExternalRequestIdentityAccessor` is explicitly a stand-in. | The authentication handoff contract is not implemented yet. |
| No server-side route guard in Next.js | Protection is client-side only, which is acceptable because the API enforces authorization, but pages flash before redirecting. |

---

## 6. What is missing to fully link the frontend and backend

The items are in dependency order.

1. **Pick one app shell.** Keep `WorkspaceLayout`, `Sidebar` and `Topbar`, which are already wired to the real `/me` and logout. Replace or delete the shell inside `Workspace.tsx`, and delete the dead dashboards, theme code, `ui/index.tsx` and `workspace.data.ts`.
2. **Fix the session lifecycle** (needs the auth owner's agreement):
   - Add an exposed, cookie-based `POST /api/v1/session/refresh`.
   - Add 401 handling to `shared/lib/api/client/api.client.ts`: refresh once, then redirect to the human-identity login.
3. **Add OpenAPI to the Host** (`Microsoft.AspNetCore.OpenApi`), then generate TypeScript types (for example with `openapi-typescript`) into `frontend/src/shared/lib/api/types/generated`. Register `JsonStringEnumConverter` globally. As a fallback, add contract tests.
4. **Build one feature module per backend module** under `frontend/src/features/<feature>/` (`api/`, `types/`, `hooks/`, `components/`), replacing the matching `FeaturePage` branches:
   - Profiles: the client already exists.
   - Calendar: supports all five entry types, date-only `Project` entries, and a type-derived visibility filter.
   - Meeting Details: nested under Calendar entries of the eligible types.
   - Tasks: assignments, workflow and timeline status.
   - Files: multipart upload, versions, download, scan status.
   - Vendors.
   - Employment Portal: replaces `/employees` and `/admin-accounts`, backed by `/api/v1/employment/employees`, not the dev-only `/api/v1/employees`.
   - Chat: REST plus SignalR, which needs the `@microsoft/signalr` dependency. Only do this if Chat gets ratified.
5. **Remove the rule-violating mock features:** Project status, progress and team; meeting `linkedTaskId`; the skills modal; the non-RBAC role names. Rebuild `/projects` as a Calendar view filtered to `Project` entries.
6. **Close the path gaps:**
   - Add a `GET` departments endpoint in Organization, which the frontend needs for pickers, or drop the frontend path.
   - Remove `/api/v1/content`.
   - Point Cms reads at the `/draft` routes.
7. **Replace the frontend department lists** with the backend department list, keyed by UUID.
8. **Drive role-based UI from `/me`** (roles, department, committee membership) to hide actions the user can't take. The server stays authoritative.
9. **Decide where the public-site screens belong** (`/careers`, `/services`, `/content`, `/website-management`, `/service-request`, and the contact and meeting-booking components). Internal management of public content belongs here, and the public forms belong on the public site. Wire them only through the reconciled Website and Cms APIs.
10. **Handle environment and deployment wiring:**
    - `NEXT_PUBLIC_INTERNAL_API_URL` is baked in at build time. Document this per environment, or switch to a same-origin `/api` rewrite, which also simplifies cookies and CSRF.

---

## 7. What is required to make the system fully functional

### 7.1 Decisions needed first (AGENTS.md §10 stop conditions)

| # | Decision | Why it blocks |
|---|---|---|
| D1 | Scope of Identity: are human passwords and MFA in scope, and who owns them? How is `identity_employees` merged into `employees`? | Contradicts AGENTS.md §6. Two employee models and two authorization models. |
| D2 | Retroactive decision records, with physical model and constraints, for Chat, Website.Cms, Submissions (meeting bookings, types and workers) and the Identity migrations | The AGENTS.md §4 gates were not satisfied for about 18 migrations. |
| D3 | How to handle the out-of-order Identity migration timestamps and the edited `AddFilesRepository` migration before merging to `main` | Migration history rules. It's safest to fix this now, while nothing is on `main`. |
| D4 | Single write owners for `services*`, the Content tables (Cms vs Content), `notification_outbox` and `stored_file_objects` | Every table must have exactly one write owner. |
| D5 | The Cloudflare Access adapter that replaces `TemporaryHumanJwtExternalRequestIdentityAccessor` | Authentication is owned by another contributor. |
| D6 | Where public-site management UI lives | Public-site reconciliation. |

### 7.2 Backend functional gaps

- **Careers internal management:** Draft → Published → Closed → Archived, scoped to the Head of Department and CEO. The contract exists but has no implementation.
- **Submissions internal side:** committee list and view, CEO-only status transitions with history and notes, and the CEO notification action, for career applications, service requests and meeting bookings.
- **Real malware scanning for Submissions:** replace `UnconfiguredMalwareScanner`, reusing the Chat ClamAV implementation after the unification in §3.2.
- **Chat enablement:** `Chat:Persistence:Enabled` is missing from `appsettings.json`, so Chat is off by default.
- **Departments list endpoint** in Organization.
- **Identity audit:** its sensitive operations should write to `shared_audit_events`.

### 7.3 Security and operations

| Area | Required |
|---|---|
| Secrets | Rotate the Data Protection key that is in history (`daf4bb6`). Persist Data Protection keys to durable, protected storage with `ProtectKeysWith*`; losing the keys means losing every MFA enrollment. Stop `LocalDotEnv` from loading `.env` in Production. |
| Proxying | Add `UseForwardedHeaders` configured for Cloudflare, plus HSTS. |
| CSRF | Require a custom header such as `X-Requested-With`, or antiforgery tokens, on state-changing requests, and enforce `Content-Type: application/json`. |
| Containers | Add a backend Host Dockerfile. Switch the frontend to Next.js standalone output. Add a production compose file or other deployment manifest. |
| Migrations | Define a production migration path: an idempotent SQL script from `dotnet ef migrations script --idempotent` plus a runbook and a named maintainer. `Bootstrap.Cli migrate` is Development-only by design. |
| First-run bootstrap | Define an approved way to create the first CEO and administrators in production (D-011 only covers Development). |
| Observability | Add structured logging (Serilog or OpenTelemetry), correlation IDs and request logging. Add readiness checks for ClamAV, Blob storage and email. |
| CI | Also run on `integration/**` branches. Add frontend jobs (install, typecheck, lint, build, tests) and dependency or security scanning. |
| Tests | Add unit projects for Identity, Chat, Organization, Careers, Services and Website. Add Careers and Cms authorization tests. Add a frontend test runner (Vitest plus Testing Library) and a Playwright smoke test of login → `/me` → Calendar. Re-run the full suite: the last recorded run, at `daf4bb6`, had 146 failures out of 916, and fixes have landed since. |

### 7.4 Documentation to update once the decisions are made

- Update the migration inventory (9 → 27) in `docs/internal-system/README.md`, `MODULE_OWNERSHIP.md` §2 and §4, `MIGRATION_STRATEGY.md`, `IMPLEMENTATION_SEQUENCE.md` §6 and D-016.
- Add ownership rows for the 14 Identity human-auth tables, or remove those tables.
- `PUBLIC_SITE_RECONCILIATION.md` says "closed-for-persistence-sot" while the index and `features/01–05` say "open". Also remove the stray line "tell cusror" (line 11).
- Update `features/README.md` and `features/08` (Vendors) and `features/13` (Chat) to reflect what's actually implemented.
- The root `README.md` points to a `documentation/` folder that doesn't exist and lists only 4 backends.
- `docs/chat/decisions.md` refers to a `backend/` stack that isn't in the repo and to the wrong migration ID.
- Add physical-model sections for Website, Careers, Services, Chat and Identity to `PHYSICAL_DATA_MODEL.md` and `DATABASE_CONSTRAINTS_AND_INDEXES.md`.

---

## 8. Suggested execution order

| Phase | Work | Output |
|---|---|---|
| 0. Decide | D1–D6 above | Owner-ratified decision records |
| 1. Stabilize the backend | Migration ordering fix (before `main`); consolidate Identity and Organization; single owners for Services and Content; unify file storage and scanning; shared role-code constants; move the outbox to a shared building block; remove empty Infrastructure projects and dead code | One employee model, one authorization model, one file pipeline |
| 2. Platform plumbing | OpenAPI and generated types; `JsonStringEnumConverter`; cookie refresh plus 401 handling; forwarded headers; CSRF; departments endpoint | A frontend-ready API |
| 3. Frontend foundation | One shell (`WorkspaceLayout`); delete dead and duplicate code and mocks; fix `package.json` (React 19, remove stray dependencies, ESLint, Vitest); frontend CI | A clean skeleton that can use real data |
| 4. Feature wiring | Profiles → Calendar (with Projects view) → Meeting Details → Tasks → Files → Vendors → Employment Portal → Chat (if ratified) → Cms/Careers/Submissions management | Each page backed by real APIs, with authorization-aware UI and tests |
| 5. Production readiness | Host Dockerfile, deployment manifests, production migration runbook, first-run bootstrap, observability, key rotation and durable key storage, Cloudflare Access adapter | A deployable system |
| 6. Documentation sync | Everything in §7.4 | Docs that match the code |
