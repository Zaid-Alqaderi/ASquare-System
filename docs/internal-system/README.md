# A Square Internal System Documentation

## Status

This directory is the version-controlled source of truth for the A Square internal company-management system. The functional requirements and Checkpoint 3C logical model are locked. D-007 ratifies the dedicated internal database and the implemented shared physical foundation. Shared Audit, Profiles V1, Calendar, Meeting Details, Vendor Directory, Task Management, and Files Repository backends are implemented. Calendar is governed by Accepted D-009; Meeting Details by Accepted D-010. [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** and governs Vendor Directory; migration `20260918202831_AddVendorDirectory` is generated and validated. [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** and governs Task Management V1; backend is **implemented** (migration `20260920005925_AddTaskManagement`). [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** and governs Files Repository V1; backend is **implemented** (migration `20260920151313_AddFilesRepository`; automated validation complete; manual acceptance pending). [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** and governs Employment Portal V1; backend **implemented**; automated validation complete; manual acceptance pending; migration **9** `20260921153136_ExpandEmploymentPortalOperations`. Inventory **9 / 9 / 1 / 1 / 1**. Recurrence remains deferred. Public-schema reconciliation remains open for public-integrated features.

[D-049](decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md) is **Accepted / owner-directed** and governs active internal participant visibility for Client Meetings/Meeting Details, global Administration management of Careers/Service Requests/Vendors, and the schema-backed Project lifecycle/setup workflow. It requires no migration.

## Authority order

When documents conflict, use this order:

1. A later team-approved decision record under `decisions/`
2. `REQUIREMENTS_BASELINE.md`
3. `RBAC_POLICY.md`
4. `CANONICAL_DATA_MODEL.md`
5. `MODULE_OWNERSHIP.md`
6. `PUBLIC_SITE_RECONCILIATION.md`
7. `IMPLEMENTATION_SEQUENCE.md`
8. Older meeting notes, Word documents, issues and chat messages

No contributor or agent may silently resolve a conflict. Record the conflict and obtain approval. A decision record that is still **pending owner ratification** does not yet supersede Locked documents.

## Document index

| Document | Purpose | Status |
|---|---|---|
| `REQUIREMENTS_BASELINE.md` | All thirteen features and system-wide behavior | Locked (v1.4; D-008 Accepted / owner-ratified; V1 bio/phone **implemented**; Task §9 aligned to Accepted D-013; Files §10 aligned to Accepted D-014; Employment §11 aligned to Accepted D-015) |
| `RBAC_POLICY.md` | Roles, groups, scopes and feature authorization | Locked (v1.4; Profiles §8 notes D-008 Accepted / owner-ratified; V1 bio/phone **implemented**; Tasks §12 aligned to Accepted D-013; Repository files aligned to Accepted D-014; Employment Portal aligned to Accepted D-015) |
| `CANONICAL_DATA_MODEL.md` | Logical tables, columns, relationships and invariants | Locked logical model (v1.5; Shared Audit + Profiles V1 design owner-ratified; V1 **implemented**; Task §8 aligned to Accepted D-013; Files §10 aligned to Accepted D-014; Employment §11 aligned to Accepted D-015) |
| `PHYSICAL_DATA_MODEL.md` | Implemented physical models | Foundation through Files Repository (**implemented**); Files Repository / File Storage **Accepted / owner-ratified** under [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); Employment Portal V1 behavior **Accepted / owner-ratified** under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260921153136_ExpandEmploymentPortalOperations`) |
| `DATABASE_CONSTRAINTS_AND_INDEXES.md` | Named physical enforcement | Foundation through Files Repository; Files Repository exact constraint/index/FK inventory governed by [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); Employment Portal expansion of `ck_employment_change_sets_operation_type` via migration `20260921153136_ExpandEmploymentPortalOperations` governed by [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) |
| `AUTHENTICATION_HANDOFF_CONTRACT.md` | Authentication-adapter and current-employee boundary | Ratified contract (Employment Portal V1 identity-link verify-only boundary clarified under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)) |
| `MIGRATION_STRATEGY.md` | Single internal context and migration stream | Ratified by D-007; Vendor Directory sixth; Task Management seventh `20260920005925_AddTaskManagement` under [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md); Files Repository eighth `20260920151313_AddFilesRepository` under [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); Employment Portal ninth `20260921153136_ExpandEmploymentPortalOperations` under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md); inventory **9 / 9 / 1 / 1 / 1** |
| `MODULE_OWNERSHIP.md` | Write owners, dependencies and migration boundaries | Foundation + Shared Audit + Profiles V1 + Calendar + Meeting Details + Vendor Directory + Task Management + Files Repository / File Storage backends **implemented** under [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); Employment Portal V1 ownership/contracts **Accepted / owner-ratified** under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**) |
| `PUBLIC_SITE_RECONCILIATION.md` | Public-schema inventory and reuse/adaptation decisions | Closed for persistence source of truth (D-026, D-027; amended under D-036) |
| `IMPLEMENTATION_SEQUENCE.md` | Branches, checkpoints and acceptance gates | Active plan (Shared Audit + Profiles V1 + Calendar + Meeting Details + Vendor Directory + Task Management + Files Repository backends **implemented**; D-014 automated validation complete; manual acceptance pending; D-015 Employment Portal backend implemented; automated validation complete; manual acceptance pending) |
| `decisions/` | Focused, durable decisions that must not be rediscovered | Locked where marked; D-012/D-013/D-014 **Accepted / owner-ratified** (backends implemented; D-014 manual acceptance pending); D-015 **Accepted / owner-ratified** (Employment Portal backend implemented; automated validation complete; manual acceptance pending) |

The non-normative [feature coordination index](../../features/README.md) tracks implementation status, dependencies and evidence without changing these requirements.

## Phase 0 status (2026-09-25)

Phase 0 ("Decide and Baseline") ratified eleven decision records and produced the evidence below. Branch `integration/internal-system` at `4eeb5e6` is 70 commits ahead of `origin/main`; nothing on it is on `main`. The brief's decisions D1–D8 map to records as follows.

| Brief | Record | Timing |
|---|---|---|
| D1 Identity vs Organization | [D-028](decisions/D-028-IDENTITY-VS-ORGANIZATION.md) | Pre-launch |
| D2 Retroactive ratification | [D-029 Identity](decisions/D-029-IDENTITY-MODULE-RATIFICATION.md), [D-030 Chat](decisions/D-030-CHAT-MODULE-RATIFICATION.md), [D-031 Website.Cms](decisions/D-031-WEBSITE-CMS-RATIFICATION.md), [D-032 Website.Submissions](decisions/D-032-WEBSITE-SUBMISSIONS-RATIFICATION.md) | Pre-launch (schema/config) |
| D3 Migration history | [D-033](decisions/D-033-MIGRATION-HISTORY-REGENERATION.md) | Pre-launch |
| D4 Write ownership and file pipeline | [D-034](decisions/D-034-WRITE-OWNERSHIP-PER-TABLE.md) | Pre-launch (launch owners); post-launch (target owners) |
| D5 Request-identity adapter | [D-035](decisions/D-035-REQUEST-IDENTITY-ADAPTER.md) | Pre-launch |
| D6 Public-site UI and submissions review | [D-036](decisions/D-036-PUBLIC-SITE-UI-AND-SUBMISSIONS-REVIEW.md) | Pre-launch |
| D7 Session, CSRF, origins, edge | [D-037](decisions/D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md) | Pre-launch |
| D8 Production-only deployment | [D-038](decisions/D-038-PRODUCTION-DEPLOYMENT-BOOTSTRAP-AND-MIGRATIONS.md) | Pre-launch |

D-016 (persistence layout) stands. The migration-count documents (9 → 27) are deliberately not updated until the migrations are regenerated (D-033).

Evidence (all under [`phase-0/`](phase-0/)):

| Evidence | Headline |
|---|---|
| [`TEST_BASELINE.md`](phase-0/TEST_BASELINE.md) | 982 tests, 0 failed, 1 skipped (opt-in ClamAV; passes when run). Last recorded: 146 of 916 failing at `daf4bb6`. |
| [`MIGRATION_INVENTORY.md`](phase-0/MIGRATION_INVENTORY.md) | 27 migrations; 1 on `origin/main` (byte-identical), 26 branch-only; 18 not ratified by a physical-model packet; schema-change list S1–S12. |
| [`WRITE_OWNERSHIP_MATRIX.md`](phase-0/WRITE_OWNERSHIP_MATRIX.md) | 108 tables; 7 launch-time violations; `employee_identity_links` has consumers outside the Identity bridge, so it is kept. |
| [`LAUNCH_SCOPE.md`](phase-0/LAUNCH_SCOPE.md) | 13 go-live items: 1 Missing (submissions review), the rest Ready or Needs work. |
| [`../security/data-protection-key-revocation.md`](../security/data-protection-key-revocation.md) | Committed Data Protection key `913f4121-…` revoked. |

Phase 0 also made three small code changes: `.env` loads only in `Development` (with a unit test; dev scripts now set `ASPNETCORE_ENVIRONMENT=Development`), and `tools/debug-module-inventory.py` was deleted.

### Launch scope

Go-live is a fixed date under two weeks away. Production only, on Render; no staging (D-038). The public website launches the same day.

| Must work at go-live | Deferred until after launch |
|---|---|
| **Internal app:** login + session refresh, Profiles, Calendar + Projects view, Tasks, Files, Employment Portal, Submissions review screen, Careers management UI | Chat frontend, Meeting Details, Vendors |
| **Public site:** Content reads, Services reads, Careers reads, Submissions intake + notification outbox + email, Turnstile, Cms drafts and publish through the public site's CMS inspector | Services module split, Cms→Content merge, outbox move to BuildingBlocks, moving Submissions file metadata to `stored_file_objects`, observability extras, WebAuthn, mTLS, S3 storage |

Schema rule: changes that fix history, naming, row versions or duplicated models (the Identity→Organization merge, snake_case, `Guid` row versions) land **before** the first production migration; additive restructures after launch are ordinary new migrations. Launch fallback: Employment Portal is the first feature to slip; the production first-CEO bootstrap command (D-038) covers onboarding until it ships.

## Project scope

A Square has three departments:

- IT Solutions
- Marketing
- Events

The internal system covers:

1. Website Content Management
2. Career Management
3. Career Submissions
4. Service Management
5. Service Requests
6. Calendar
7. Task Management
8. Vendor Directory
9. Files Repository
10. Employee Profiles
11. Meeting Details
12. Employment Portal
13. Chat

## Technology and ownership boundary

- ASP.NET Core backend
- PostgreSQL and EF Core/Npgsql
- Cloudflare Tunnel at the protected network boundary (network protection only; not an identity source, D-035)
- Human authentication owned by the internal backend's Identity module (activation → credentials → MFA → access); employees, roles and departments owned by Organization (D-028)
- Database-backed business authorization enforced by each backend module

## Current implementation state

- Internal repository: `a2mbyd/ASquare-System`
- The combined repository contains the Next.js frontend under `frontend/` and the shared .NET 10 modular-monolith foundation under the root solution, `src/`, and `tests/` structure.
- The shared foundation includes internal persistence, host health endpoints and automated validation.
- The root `features/` directory contains coordination documentation only. Shared Audit, Profiles V1, Calendar, Meeting Details, Vendor Directory, Task Management, Files Repository, and Careers create-and-publish management are **implemented**. Careers management is governed by [D-046](decisions/D-046-CAREERS-MANAGEMENT-AND-COMMITTEE-PERMISSION.md) (**Accepted / owner-directed implementation**; permission-only migration `20261002020128_AddCareersManagementPermission`). Vendor Directory is governed by [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md) (**Accepted / owner-ratified**); migration `20260918202831_AddVendorDirectory` is generated. Task Management is governed by [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) (**Accepted / owner-ratified**); backend **implemented** (migration `20260920005925_AddTaskManagement`). Files Repository is governed by [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) (**Accepted / owner-ratified**); backend **implemented** (migration `20260920151313_AddFilesRepository`; inventory **8 / 8 / 1 / 1 / 1**; automated validation complete; manual acceptance pending). Employment Portal is governed by [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (**Accepted / owner-ratified**; backend **implemented**; automated validation complete; manual acceptance pending). Other business features remain unimplemented unless explicitly updated.
- The public website backend has a separate implemented schema and migration history.
- The internal foundation has one `InternalSystemDbContext` and one migration stream. Vendor Directory adds four owned tables under `internal` and route group `/api/v1/vendors`; central Persistence owns its query/command services and Shared Audit validator.
- Public-site reconciliation must be approved before any overlapping public integration or migration is created.

## Reports and Private Notes (2026-10-02)

Reports and Private Notes are fully implemented under [D-047](decisions/D-047-REPORTS-AND-PRIVATE-NOTES.md), amended by [D-048](decisions/D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md) for the CEO-to-Administration-to-Heads-to-Employees cascade. This includes `/api/v1/reports`, `/api/v1/notes`, four dedicated-internal tables, migrations `20261002025953_AddReportsAndPrivateNotes` and `20261002193015_ExtendReportRecipientCascade`, File Storage-backed private report attachments, Next.js workspaces at `/work/reports` and `/work/notes`, navigation/dashboard entry points, and automated coverage. See [REPORTS_AND_PRIVATE_NOTES.md](REPORTS_AND_PRIVATE_NOTES.md).

## Immediate next checkpoint

1. Shared Audit + Profiles V1 + Calendar + Meeting Details + Vendor Directory + Task Management + Files Repository backends are **implemented**. Files Repository physical/behavior packet is **Accepted / owner-ratified** under [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); automated validation complete; manual acceptance pending. Employment Portal physical/behavior packet is **Accepted / owner-ratified** under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; automated validation complete; manual acceptance pending. Do **not** implement photograph or skills (D-008 deferral). Do **not** implement recurrence.
2. Apply migrations only against disposable PostgreSQL containers until shared-environment deployment is separately approved.
3. Designate the migration maintainer.
4. Complete `PUBLIC_SITE_RECONCILIATION.md` before public-integrated work.
5. Approved migration order: `20260903050237_InitialInternalFoundation` → `20260908212048_AddSharedAuditFoundation` → `20260908212823_AddEmployeeProfiles` → `20260909194410_AddCalendarEntries` → `20260910165614_AddMeetingDetails` → `20260918202831_AddVendorDirectory` → `20260920005925_AddTaskManagement` → `20260920151313_AddFilesRepository` → `20260921153136_ExpandEmploymentPortalOperations` (inventory **9 / 9 / 1 / 1 / 1**).
6. Meeting Details backend is **implemented** under Accepted D-010; do not modify migrations 1–4 (or rewrite published Meeting Details migration history).
7. Task Management physical/behavior packet is **Accepted / owner-ratified** under [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**. Do not modify migrations 1–6.
8. Files Repository / File Storage physical/behavior packet is **Accepted / owner-ratified** under [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**. Do not modify migrations 1–7.
9. Employment Portal physical/behavior packet is **Accepted / owner-ratified** under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**. Do not modify migrations 1–8.

The remaining gate is intentional: no later migration may be generated from the logical model alone, and no internal migration may overlap the public migration stream before reconciliation approval. Vendor Directory is dedicated-internal, **Accepted / owner-ratified** under D-012. Task Management is dedicated-internal and **Accepted / owner-ratified** under D-013; migration `20260920005925_AddTaskManagement` is generated. Files Repository is dedicated-internal and **Accepted / owner-ratified** under D-014; migration `20260920151313_AddFilesRepository` is generated; automated validation complete; manual acceptance pending. Employment Portal is dedicated-internal and **Accepted / owner-ratified** under D-015; backend implemented; migration `20260921153136_ExpandEmploymentPortalOperations`; automated validation complete; manual acceptance pending.
