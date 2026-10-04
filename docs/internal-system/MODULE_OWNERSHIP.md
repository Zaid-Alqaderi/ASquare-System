---
title: A Square Internal System Module and Table Ownership
version: 1.8
status: shared-foundation-ratified; shared-audit-profiles-v1-calendar-meeting-details-vendor-directory-task-management-and-files-repository-implemented; employment-portal-d015-documentation-ready
last_updated: 2026-09-25
---

# 1. Rule

Every physical table and migration has one write owner. A dependent module may read through an application contract or reference an owner-issued key, but must not update another module's table directly.

The 11 shared-foundation table owners are ratified and implemented. Shared Audit (`shared_audit_events`) and Profiles V1 (`employee_profiles`) physical models are **owner-ratified (design)** and **implemented** (migrations generated and applied in disposable PostgreSQL validation). Calendar physical tables are **Accepted / owner-ratified** in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) and Calendar backend is **implemented** (migration `20260909194410_AddCalendarEntries`). Meeting Details backend is **implemented** under Accepted D-010 (migration `20260910165614_AddMeetingDetails`). Vendor Directory tables and behavior are **Accepted / owner-ratified** under [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md); backend is **implemented** (migration `20260918202831_AddVendorDirectory`). Task Management tables and behavior are **Accepted / owner-ratified** under [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260920005925_AddTaskManagement`). Files Repository / File Storage physical and behavior design is **Accepted / owner-ratified** under [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260920151313_AddFilesRepository`; automated validation complete; manual acceptance pending). Employment Portal V1 behavior and ownership contracts are **Accepted / owner-ratified** under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260921153136_ExpandEmploymentPortalOperations`; automated validation complete; manual acceptance pending). Inventory **9 / 9 / 1 / 1 / 1**. Recurrence remains deferred.

# 2. Ownership matrix

> **Replaced 2026-09-25 (Phase 0)** by decision [D-034](decisions/D-034-WRITE-OWNERSHIP-PER-TABLE.md) (D4), with [D-028](decisions/D-028-IDENTITY-VS-ORGANIZATION.md) for Identity/Organization and D-029 … D-032 for the retroactively ratified modules. Each row gives the **launch owner** (what must be true at go-live) and the **target owner after launch**. Evidence for every table is in [`phase-0/WRITE_OWNERSHIP_MATRIX.md`](phase-0/WRITE_OWNERSHIP_MATRIX.md); at `4eeb5e6` seven tables violate the launch column (six Organization tables written by EmploymentPortal, and `stored_file_objects` with two writers). "(pre-launch)" means the row is not yet true in code and must be before the first production migration.

| Table set | Launch write owner | Target owner after launch |
|---|---|---|
| `employees`, `roles`, `employee_role_assignments`, department memberships, `employee_status_history`, `employment_change_sets` (also `employee_job_assignments`, `departments`, `organizational_groups`, `organizational_group_memberships`, per D-028: Organization owns employees, roles, departments and role assignments) | **Organization.** Employment Portal calls Organization's application services and writes no tables itself. *(pre-launch)* | Same |
| Identity credential, session, MFA, activation, password-reset, worker and machine-client tables (13 tables, [D-029](decisions/D-029-IDENTITY-MODULE-RATIFICATION.md)) | Identity *(pre-launch)* | Same |
| `identity_employees`, `identity_roles`, `identity_employee_roles`, `identity_permissions`, `identity_role_permissions` | **Dropped before launch** (D-028) | — |
| `employee_identity_links` | Authentication bridge (sole writer). **Kept** at launch: two consumers outside the bridge exist (D-028 exception) | Dropped by a later migration once its consumers are re-pointed |
| `services*` (7 tables) | The existing `ServiceManagementCommandHandler` is the single writer. Development seeding is dev-only | A Services module with its own Application and Api layers; the handler moves out of Submissions and the controller out of Organization |
| Content tables and `*_publication_events` (Website.Content and Website.Cms tables) | **Website.Cms** writes; Website.Content reads ([D-031](decisions/D-031-WEBSITE-CMS-RATIFICATION.md)) | Website.Content owns both, with Cms merged in |
| `career_opportunities`, `opportunity_skills` | Careers | Careers, with the management workflow Draft → Published → Closed → Archived, scoped to HeadOfDepartment, CEO, and additive `Careers.ManageAll` permission ([D-046](decisions/D-046-CAREERS-MANAGEMENT-AND-COMMITTEE-PERMISSION.md)) |
| `career_applications`, `service_requests`, `meeting_bookings`, `meeting_types` and their status-history tables | Website.Submissions ([D-032](decisions/D-032-WEBSITE-SUBMISSIONS-RATIFICATION.md)); the internal review API permits CEO transitions for all three types and active global Administration transitions for career applications and service requests ([D-036](decisions/D-036-PUBLIC-SITE-UI-AND-SUBMISSIONS-REVIEW.md), [D-049](decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md)) | Same |
| `cv_files`, `service_request_attachments` | Submissions | FileStorage's `stored_file_objects`; Submissions keeps references |
| `stored_file_objects` | FileStorage, **one writer**. `StoredFileObjectLifecycle` moves out of BuildingBlocks *(pre-launch)* | Same |
| `notification_outbox` | Submissions. Chat keeps enqueueing into it | A new `BuildingBlocks.Notifications` with a handler registry; no hard-coded types |
| `shared_audit_events` | SharedAudit. All "who did what" audit goes through `ISharedAuditEventWriter`; domain history tables stay | Same |
| `employee_profiles` | Profiles (D-008) | Same |
| `calendar_*` | Calendar (D-009) | Same |
| `meeting_details`, `meeting_discussion_points`, `meeting_decisions`, `meeting_action_items` | Meeting Details (D-010) | Same |
| `tasks`, `task_assignments`, `task_assignment_status_history` | Task Management (D-013) | Same |
| `vendors`, `vendor_contacts`, `vendor_service_offerings`, `vendor_links` | Vendor Directory (D-012) | Same |
| `repository_files`, `repository_file_versions`, `repository_file_access_audit_events` | Files Repository (D-014) | Same |
| `chat_conversations`, `chat_conversation_members`, `chat_messages`, `chat_message_events`, `chat_attachments`, `chat_notification_preferences` | Chat ([D-030](decisions/D-030-CHAT-MODULE-RATIFICATION.md), [D-044](decisions/D-044-CHAT-NOTIFICATION-PREFERENCES.md)) | Same |
| `projects`, `project_members`, `project_boards`, `project_board_columns`, `project_docs` | Projects ([D-040](decisions/D-040-PROJECTS-MODULE.md)) | Same |

Dropped from this table: the "Public website migration stream" row. Under D-026 and D-027 the internal database is the source of truth for website content and submissions; the separate public-site stream is no longer a table owner.

# 3. Shared references

- All internal business foreign keys use local `employee_id` for actor and employee references.
- Provider subjects remain isolated in `employee_identity_links`.
- Authentication integration is the sole write owner of `employee_identity_links`. Under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), Employment Portal V1 exposes no identity-link mutation or handoff-request HTTP endpoints and may use an approved Authentication application contract only to **verify** active identity-link existence. It must not write that table directly.
- Profiles do not own name, email, title, department, roles or employment status.
- **Profiles is the sole writer of `employee_profiles`.** Employment Portal must never write `employee_profiles` directly. Future employee creation provisions a profile through a **Profiles-owned** application contract in the **same database transaction**.
- **Shared Audit/Integration is the sole writer of `shared_audit_events`.** Consumers append only through the Shared Audit application contract. Profiles must not write `employment_change_sets`, `employee_status_history`, or any other Employment-owned table for profile auditing. Successful Employment Portal mutations write employment change sets (and status history when status changes) without duplicate Shared Audit success rows; active non-CEO Portal denials write exactly one privacy-safe Shared Audit denial and no employment change set ([D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)).
- **Shared Organization remains sole writer of `organizational_group_memberships`.** Employment Portal may change Administration Committee membership only through an Organization-owned application contract and must not map or own organizational-group entities ([D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)).
- **Committee permissions ([D-042](decisions/D-042-COMMITTEE-PERMISSIONS.md)).** Organization is the sole writer of `organizational_groups`, `permissions` (seed only), `organizational_group_permission_grants` and `organizational_group_membership_permission_grants`. Employment Portal manages any committee, its permissions and its members only through Organization's `IOrganizationalGroupCommandService` / `IOrganizationalGroupQueryService`.
- **Bootstrap.Cli / D-011** remain separate non-HTTP Development/non-production workforce workflows under `src/Modules/Employment` Application contracts. They are not replaced by Employment Portal HTTP ([D-011](decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md), [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)).
- Profiles Domain stores profile `EmployeeId` as a scalar and must not reference Organization Domain. Cross-module employee foreign keys for Profiles (and Shared Audit actor FK when required) are configured in **central Persistence** after contributors register entities. No `Profiles.Persistence` → `Organization.Domain` dependency is introduced.
- Calendar does not own employee or department records.
- Careers, Services, Portfolio items, and service requests FK Organization `departments` (canonical HR IDs). Website department page CMS uses `website_departments.organization_department_id`.
- Careers is the sole runtime writer of `career_opportunities` and `opportunity_skills`; create-and-publish requires a published Website.Content department page and writes through the Careers application contract ([D-046](decisions/D-046-CAREERS-MANAGEMENT-AND-COMMITTEE-PERMISSION.md)).
- Website.Submissions does not own Careers or Services; applications/requests reference those modules.
- Calendar owns both Department and CompanyWide Project entries within `calendar_entries`. **Conflict, open:** [D-041](decisions/D-041-PROJECTS-MODULE-UI-MERGE.md) repurposes `/work/projects`' presentation to the schema-backed Projects module's rows, which contradicts this bullet's "no project-management status, budgets, members, files, tasks or progress tracking" for what that page shows; `calendar_entries` and D-009 themselves are unchanged. See D-041 for the unresolved AGENTS.md §8 conflict.
- Meeting Details does not duplicate calendar authorization or visibility fields.
- Tasks own formal tasks; Meeting Details own meeting action items.
- Task Management owns all three task tables. Central Persistence owns Task Management command/query implementations, Shared Audit validation, and cross-module employee/department FKs. Its EF mappings live in the mapping-only `TaskManagement.Persistence` project ([D-016](decisions/D-016-PERSISTENCE-PROJECT-LAYOUT.md), accepted). Module root: `src/Modules/TaskManagement` (Api, Application, Domain, Infrastructure, Persistence). See [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md).
- Vendor Directory owns all four vendor tables. Central Persistence owns Vendor Directory command/query implementations, Shared Audit validation, and `vendors.created_by_employee_id` / `archived_by_employee_id` cross-module FKs. Its EF mappings live in the mapping-only `VendorDirectory.Persistence` project ([D-016](decisions/D-016-PERSISTENCE-PROJECT-LAYOUT.md), accepted).
- **File Storage foundation is the sole writer of `stored_file_objects`.** Files Repository, Profiles (future photograph), and Chat obtain stored objects through application contracts and must not own provider credentials. See [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md).
- **Files Repository is the sole writer of `repository_files`, `repository_file_versions`, and `repository_file_access_audit_events`.** Central Persistence owns Files Repository command/query implementations, Shared Audit validation, and cross-module employee/stored-object FKs. Its EF mappings live in the mapping-only `FilesRepository.Persistence` project ([D-016](decisions/D-016-PERSISTENCE-PROJECT-LAYOUT.md), accepted). Module root: `src/Modules/FilesRepository`. Backend is **implemented**.
- **Projects owns its five tables** (`projects`, `project_members`, `project_boards`, `project_board_columns`, `project_docs`). Its EF mappings live in the mapping-only `Projects.Persistence` project ([D-016](decisions/D-016-PERSISTENCE-PROJECT-LAYOUT.md)); Domain and Persistence only, no Application/Api yet. Migrations are in the single central assembly (`A.Square.InternalSystem.Persistence`, D-007): `AddProjects`, `HardenProjectsSchema`, `AddProjectOwnershipAndArchiving` (`projects.department_id → departments.id`, `projects.created_by → employees.id`, `projects.archived_at`). The nullable `project_id` / `column_id` / `position` links on `tasks`, `repository_files.project_id` and `chat_conversations.project_id` are columns of the referencing module's tables (their write owners are unchanged) with FKs to Projects, added by `AddProjectLinkTo…`. As of [D-041](decisions/D-041-PROJECTS-MODULE-UI-MERGE.md) this module now backs the `/work/projects` UI (superseding D-040, which had kept it unrelated to Calendar's `Project` entry type in the frontend as well as the schema).

| **Accepted D-010:** Central `CrossModuleRelationshipConfiguration` owns Meeting Details→Calendar and employee FKs; the Meeting Details contributor owns tables, same-module child FKs, CHECKs, ratified indexes, and concurrency. Meeting Details Domain must not reference Calendar.Domain or Organization.Domain. Calendar.Application owns `ICalendarMeetingDetailsParentAccess` (central Persistence implements it); MeetingDetails.Application may consume that narrow contract only; Calendar.Application must not reference Meeting Details. See [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). |
|---|
- **Public availability ([D-043](decisions/D-043-WEBSITE-AVAILABILITY-CALENDAR-BLOCKING.md)).** Calendar.Application owns `ICalendarBusyTimeReader` (central Persistence implements it); Website.Submissions Infrastructure may consume that contract only, which returns busy instant ranges without ids or titles, and never reads `calendar_entries` directly.
- File Storage owns Blob/object metadata; Repository, Profiles (future photograph) and Chat own their respective business relationships.

# 4. Migration ownership

D-007 ratifies one `InternalSystemDbContext`, the `A.Square.InternalSystem.Persistence` migrations assembly, one model snapshot, the `internal` schema and a serialized migration sequence controlled by a designated migration maintainer. `InitialInternalFoundation` implements only the ratified shared tables.

Before a later migration, ratify its physical fields, named constraints/indexes, sole owners, sequence and contracts. Feature authors provide mappings through an owner-specific configuration-only project implementing `IInternalModelConfigurationContributor`. Those projects reference the EF-only persistence abstraction and their own Domain model, never the writable `A.Square.InternalSystem.Persistence` assembly. The central assembly explicitly composes approved contributors and remains the sole context, snapshot and migration stream. The migration maintainer designation remains an operational assignment to record before shared-environment deployment.

## Implemented backend and approved migration stream

1. `20260903050237_InitialInternalFoundation` (implemented)
2. `20260908212048_AddSharedAuditFoundation` (implemented)
3. `20260908212823_AddEmployeeProfiles` (implemented)
4. `20260909194410_AddCalendarEntries` (implemented)
5. `20260910165614_AddMeetingDetails` (implemented)
6. `20260918202831_AddVendorDirectory` (implemented)
7. `20260920005925_AddTaskManagement` (implemented)
8. `20260920151313_AddFilesRepository` (implemented)

Inventory: **8** migrations, **8** designers, **1** model snapshot, **1** production `DbContext`, **1** central migration stream: **8 / 8 / 1 / 1 / 1**. Do not rewrite or regenerate migrations 1–8.

Vendor Directory backend is **implemented** under Accepted D-012. Task Management backend is **implemented** under Accepted D-013.

Files Repository / File Storage physical/behavior packet is **Accepted / owner-ratified** under [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md). Backend is **implemented** (migration `20260920151313_AddFilesRepository`). Automated validation complete. Manual acceptance pending. Do not modify migrations 1–7.

Employment Portal physical/behavior packet is **Accepted / owner-ratified** under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md). Backend **implemented**. Migration **9** `20260921153136_ExpandEmploymentPortalOperations` replaces only `ck_employment_change_sets_operation_type`. Do not modify migrations 1–8.

# 5. Dependency order

1. Shared Organization, Employment, Authorization and authentication-link foundation
2. Authentication provider adapter supplied through the approved handoff contract
3. Website SoT persistence (D-026) and ownership packaging (D-027) — Domain/Persistence
4. Public-schema reconciliation before public-integrated modules
5. **Shared Audit foundation** (`shared_audit_events`) before Profiles V1 — **implemented**
6. **Profiles V1** (`employee_profiles` bio/phone only per D-008 Accepted / owner-ratified; photograph/skills deferred approved requirements) — **implemented** (backend)
7. File Storage foundation before Profiles photograph restoration (ownership ratified in D-014; backend **implemented** for Files Repository V1 object storage)
8. Calendar — physical/behavior packet **Accepted** ([D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)); backend and `20260909194410_AddCalendarEntries` **implemented**
9. Meeting Details — backend **implemented**; [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) **Accepted / owner-ratified** (migration `20260910165614_AddMeetingDetails`)
10. Vendor Directory — backend **implemented**; physical/behavior packet **Accepted** ([D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md)); migration `20260918202831_AddVendorDirectory`
11. Task Management — physical/behavior packet **Accepted** ([D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md)); backend and `20260920005925_AddTaskManagement` **implemented**; optional Meeting Details action-item link remains deferred
12. Files Repository — physical/behavior packet **Accepted** ([D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md)); backend and `20260920151313_AddFilesRepository` **implemented**; automated validation complete; manual acceptance pending
13. Employment Portal — physical/behavior packet **Accepted** ([D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)); backend **implemented**; migration `20260921153136_ExpandEmploymentPortalOperations`; module root `src/Modules/EmploymentPortal`; Bootstrap/D-011 remains under `src/Modules/Employment`
14. Remaining modules according to their dependencies

## Reports and Notes ownership addition

Reports is the sole writer of `reports`, `report_recipients`, and `report_attachments`; it obtains stored objects through File Storage contracts and never writes `stored_file_objects`. Notes is the sole writer of `personal_notes`, and no other module has a Notes read contract. Central Persistence supplies both modules' command/query implementations, Shared Audit validation, and cross-module restrictive foreign keys. See [D-047](decisions/D-047-REPORTS-AND-PRIVATE-NOTES.md).

# 6. Change control

Moving a table to another owner requires an approved decision record covering data migration, API/application-contract changes, deployment order and rollback. Convenience is not sufficient justification for cross-module writes.
