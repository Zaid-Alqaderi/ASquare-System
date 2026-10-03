---
title: A Square Internal System Implementation Sequence
version: 1.7
status: active-plan
last_updated: 2026-09-21
---

# 1. Goal

Implement the internal system feature by feature while preserving one shared physical schema, stable module boundaries and reviewable Git history.

# 2. Repository baseline

- Base branch: `main`
- The combined repository places the Next.js frontend under `frontend/`.
- The shared .NET 10 foundation uses the root solution, `src/`, and `tests/` structure.
- The root `features/` directory contains coordination documentation only. **Current status:** Shared Audit + Profiles V1 + Calendar + Meeting Details + Vendor Directory + Task Management + Files Repository backends are **implemented**; [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (backend **implemented**; migration `20260920151313_AddFilesRepository`; inventory **8 / 8 / 1 / 1 / 1**; automated validation complete; manual acceptance pending). [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (Employment Portal backend **implemented**; migration `20260921153136_ExpandEmploymentPortalOperations`; inventory **9 / 9 / 1 / 1 / 1**; automated validation complete; manual acceptance pending). Other business features remain `Not started` unless an approved feature update explicitly records otherwise.
- All contributors must synchronize from reviewed `main` before starting a new branch.

# 3. Checkpoints

## Checkpoint 0 — Shared code-and-documentation foundation

Branch: `feat/shared-foundation` (renamed locally from `docs/internal-system-foundation` after baseline validation)

- Add and review this documentation package.
- Record D-007 and the dedicated internal database boundary.
- Establish the .NET 10 solution, single internal context/migration stream, 11 shared foundation tables, authentication contracts, health-only Host, tests and CI.
- Validate `InitialInternalFoundation` only in disposable PostgreSQL containers.
- Merge one reviewed code-and-documentation foundation PR.

No business feature endpoint belongs in this branch.

## Checkpoint 1 — Public reconciliation and public-integration physical model

- Complete `PUBLIC_SITE_RECONCILIATION.md`.
- Ratify table/write ownership.
- Produce the physical ER diagram and data dictionary.
- Approve PostgreSQL constraints and initial indexes.
- Approve `DbContext` and migration ownership/order.
- Record the exact public snapshot commit.

No migration that overlaps or integrates with the public website before approval. D-007 separately authorizes dedicated-internal foundation migrations.

## Checkpoint 2 — Solution and quality scaffold

- Establish the approved ASP.NET Core solution structure.
- Centralize SDK/package versions and warnings policy.
- Add module-boundary enforcement, including the configuration-contributor contract that lets table owners supply mappings without referencing the writable central persistence assembly.
- Add unit, architecture, functional and PostgreSQL integration-test projects.
- Add CI restore/build/test checks.
- Add local development configuration without secrets.

## Checkpoint 3 — Shared Organization/Employment contracts

Owned by the assigned teammate(s):

- Employees and status history
- Job assignments
- Department memberships
- Roles and role assignments
- Organizational groups and memberships
- Identity-link contract
- Authorization context resolver

Profiles and Calendar must not invent temporary competing versions of these tables.

## Checkpoint 3A — Shared Audit foundation (before Profiles) — implemented

Prerequisites:

- Shared Audit physical packet in `PHYSICAL_DATA_MODEL.md` and `DATABASE_CONSTRAINTS_AND_INDEXES.md` is **owner-ratified (design)** and **implemented**

Delivered:

1. Implemented `internal.shared_audit_events`, sole Shared Audit/Integration ownership, contract-only writes, append-only triggers and indexes
2. Implemented Shared Audit domain/contributor/writer behind the application contract
3. Generated and validated migration `20260908212048_AddSharedAuditFoundation` (disposable PostgreSQL)
4. Proven Profiles (and others) cannot lawfully write Employment-owned audit tables for shared concerns

Profiles V1 migration work followed Shared Audit in the ratified order.

## Checkpoint 4 — Profiles — implemented (backend V1)

Suggested branch: `feat/internal-profiles` (current coordination branch may be `feat/profiles-calendar-meeting-details`)

Prerequisites:

- Employee, active job-assignment and active department-membership read contracts
- Authorization context
- Shared Audit foundation (Checkpoint 3A) — implemented
- [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) — **Accepted / owner-ratified**: biography and work phone only for Profiles V1; photograph and skills deferred (approved future requirements)
- Profiles V1 physical packet **owner-ratified (design)** and **implemented**

**V1 scope (D-008; physical packet owner-ratified and implemented):** `employee_profiles` with `professional_biography` and `work_phone` only. No photograph column, no skills table, no `updated_by_employee_id`. No File-storage dependency for that increment. Do **not** implement photograph or skills.

Delivered in slices:

1. Profile domain/configuration (bio/phone); central Persistence configures employee FK after contributors register entities
2. Migration `20260908212823_AddEmployeeProfiles` with backfill of one row per existing employee (did not rewrite `InitialInternalFoundation`)
3. Active directory read projection (`/api/v1/profiles`, `/me`, `/{employeeId}`)
4. Presence-aware own-profile PATCH + CEO Profiles-owned update; Shared Audit Succeeded/Denied mapping; same-transaction mutation+audit
5. Same-transaction Profiles-owned provisioning contract for future employee creation (Employment never writes profiles directly)
6. Authorization, concurrency, Unicode/phone parity, LIKE escaping, ownership and PostgreSQL tests

Photograph and skills restoration remains a later checkpoint after File-storage (photo) and a later Profiles migration (skills), per D-008.

## Checkpoint 5 — Calendar — implemented

Suggested branch (coordination): work continues on `feat/profiles-calendar-meeting-details` until Calendar is committed; normative docs previously suggested `feat/internal-calendar`.

**Documentation gate:** [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) and the Calendar sections of [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) / [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md) are **Accepted / owner-ratified**. Calendar backend is **implemented** (module under `src/Modules/Calendar`, migration `20260909194410_AddCalendarEntries`).

Delivered in slices:

1. Calendar entry aggregate and type invariants, including Project's exclusive Department/CompanyWide scope and date-only inclusive start/deadline range
2. Internal and external participants
3. Type-specific create/manage policies, including either-scope authority for CEO and active global `Administration` role holders, and own-Department-only Head authority for Project
4. Visibility-safe list, direct lookup and filters
5. Cancellation/archive/restore and concurrency
6. Authorization-leakage and PostgreSQL tests

Recurring series remain excluded. Meeting Details backend is **implemented** under Accepted D-010 (migration `20260910165614_AddMeetingDetails`).

Project entries remain Calendar-owned logical records, not a separate project-management feature or table. Physical mapping, constraints, indexes and authorization queries are owner-ratified in D-009.

## Checkpoint 6 — Meeting Details — implemented

Suggested branch: `feat/internal-meeting-details` (or continue on the combined profiles/calendar branch only when explicitly authorized).

| **Accepted D-010:** Physical model, behavior MD-1–MD-27, migration gate, and non-disclosure/locking rules are governed by [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). Meeting Details backend is **implemented** (migration `20260910165614_AddMeetingDetails`). Inventory: **5 / 5 / 1 / 1 / 1**. **Revision-history limitation (MD-16):** updating summary/notes overwrites live values; Shared Audit does not store raw text; V1 cannot reconstruct earlier summary/note versions. |
|---|

D-010 is Accepted / owner-ratified; Calendar contracts are available. Meeting Details backend delivery is complete under Checkpoint 6.

Delivered slices:

1. One-to-one eligible parent relationship with visibility-qualified locking
2. Summary/additional notes and mandatory composed `parent` response
3. Ordered discussion points and decisions (soft-removal replace)
4. Action items (`due_date`, active owner-at-write; no Task link in V1)
5. Parent-inherited authorization, ManageDenied, and non-disclosure tests
6. Shared Audit minimized snapshots and one-save soft-replacement proof

V1 does **not** include an optional Task link, attendance, attachments, independent child endpoints, or hard deletion of the details aggregate.

## Checkpoint 7 — Integration and release gates

- Run repository-wide tests.
- Validate migrations against a fresh PostgreSQL instance and an upgrade path.
- Validate cross-module authorization and hidden-resource non-disclosure.
- Review indexes against real queries.
- Review audit, concurrency and archive behavior.
- Obtain Codex and human review before merge.

# 4. Branch workflow

For each approved feature:

1. Fetch and fast-forward local `main`.
2. Create one feature branch from that exact commit.
3. Record starting branch, HEAD and clean status.
4. Implement one reviewable slice at a time.
5. Keep unrelated changes out.
6. Run focused and full validation.
7. Review the diff before commit.
8. Commit only after owner approval.
9. Push and open a focused pull request.
10. Merge only after CI and required reviews pass.

## Checkpoint — Reports and Private Notes — implemented

[D-047](decisions/D-047-REPORTS-AND-PRIVATE-NOTES.md) is **Accepted / owner-directed** and is amended by [D-048](decisions/D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md). Reports and Notes include backend modules, APIs, PostgreSQL mappings, additive migrations `20261002025953_AddReportsAndPrivateNotes` and `20261002193015_ExtendReportRecipientCascade`, Next.js workspaces, dashboard/navigation integration, File Storage-backed report attachments, Shared Audit events, and authorization/concurrency coverage. No published migration was rewritten.

# 5. Coordination rules

- A teammate's unmerged branch is not a stable dependency.
- Shared-contract changes are merged separately before dependent feature branches.
- If two modules require the same table, stop and ratify one owner.
- If a public-site overlap is found, update the reconciliation document before code.
- Meeting Details depends on Calendar and must not duplicate parent visibility logic.
- Profiles depend on Employment and must not duplicate authoritative employee fields.
- Profiles V1 depends on Shared Audit and must not write Employment-owned audit tables.
- Migration order for this packet (implemented): `20260903050237_InitialInternalFoundation` → `20260908212048_AddSharedAuditFoundation` → `20260908212823_AddEmployeeProfiles` → `20260909194410_AddCalendarEntries` → `20260910165614_AddMeetingDetails`.

# 6. Migration inventory after Shared Audit + Profiles V1 + Calendar + Meeting Details implementation

| Artifact | Count | Actual |
|---|---|---|
| Migrations | 5 | `20260903050237_InitialInternalFoundation`, `20260908212048_AddSharedAuditFoundation`, `20260908212823_AddEmployeeProfiles`, `20260909194410_AddCalendarEntries`, `20260910165614_AddMeetingDetails` |
| Migration designers | 5 | Matching `.Designer.cs` files |
| Model snapshots | 1 | `InternalSystemDbContextModelSnapshot` |
| Production `DbContext` | 1 | `InternalSystemDbContext` |
| Central migration stream | 1 | `A.Square.InternalSystem.Persistence` |

**Current status:** Shared Audit + Profiles V1 + Calendar + Meeting Details backends implemented; [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) **Accepted / owner-ratified**; inventory **5 / 5 / 1 / 1 / 1**. Commit only after owner approval.

## Checkpoint 7 — Vendor Directory — implemented

[D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md) **Accepted / owner-ratified**; migration `20260918202831_AddVendorDirectory`.

## Checkpoint 8 — Task Management — implemented

[D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) **Accepted / owner-ratified**; migration `20260920005925_AddTaskManagement`. Inventory **7 / 7 / 1 / 1 / 1**.

## Checkpoint 9 — Files Repository / File Storage — implemented

[D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) **Accepted / owner-ratified**; migration `20260920151313_AddFilesRepository`. Inventory **8 / 8 / 1 / 1 / 1**. Automated validation complete. Manual acceptance pending.

Owner-directed manual-acceptance amendments are tracked in [D-049](decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md): ClientMeeting participant visibility, global Administration management for Careers/Service Requests/Vendors, project lifecycle/setup UX, Calendar department reconciliation, and Task department filtering. These changes add no migration and do not alter the checkpoint order.

Delivered:

1. `src/Modules/FilesRepository` four-project module + `src/Modules/FileStorage` three-project foundation
2. Additive migration 8 `20260920151313_AddFilesRepository` (migrations 1–7 unchanged)
3. Route group `/api/v1/files` under current Host identity conventions
4. Private local-filesystem (dev) / Azure Blob (prod) adapters; compensating delete; Clean-only download
5. Shared Audit mutation mapping + module-owned download access audit
6. Unit, functional, architecture, and PostgreSQL integration tests

**Status:** Backend **implemented**. Automated validation **complete**. Manual acceptance pending.

## Checkpoint 10 — Employment Portal — backend implemented; automated validation complete

[D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) **Accepted / owner-ratified**. Backend **implemented** under `src/Modules/EmploymentPortal`. No frontend. Migration **9** `20260921153136_ExpandEmploymentPortalOperations` replaces only `ck_employment_change_sets_operation_type` with the twelve-value catalog. Migrations 1–8 remain byte-identical. Existing `src/Modules/Employment` remains Bootstrap/D-011 Application contracts only.

Delivered:

1. Four-project EmploymentPortal module (Api/Application/Domain/Infrastructure) without a Persistence project
2. Central Persistence command/query services reusing Organization.Domain workforce entities
3. `/api/v1/employment` route family under current Host identity conventions
4. Organization-owned committee membership contract (`IOrganizationalGroupMembershipCommandService`); Profiles same-transaction provisioning; Authentication verify-only identity-link checks (`IEmployeeIdentityLinkQueryService`)
5. Additive migration 9 only; authorization/concurrency/idempotency/lifecycle/handover automated tests

**Status:** Backend **implemented**. Automated validation **complete**. Manual acceptance **pending**. Inventory **9 / 9 / 1 / 1 / 1**.
