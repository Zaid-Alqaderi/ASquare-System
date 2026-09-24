---
title: A Square Internal System Module and Table Ownership
version: 1.8
status: shared-foundation-ratified; shared-audit-profiles-v1-calendar-meeting-details-vendor-directory-task-management-and-files-repository-implemented; employment-portal-d015-documentation-ready
last_updated: 2026-09-21
---

# 1. Rule

Every physical table and migration has one write owner. A dependent module may read through an application contract or reference an owner-issued key, but must not update another module's table directly.

The 11 shared-foundation table owners are ratified and implemented. Shared Audit (`shared_audit_events`) and Profiles V1 (`employee_profiles`) physical models are **owner-ratified (design)** and **implemented** (migrations generated and applied in disposable PostgreSQL validation). Calendar physical tables are **Accepted / owner-ratified** in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) and Calendar backend is **implemented** (migration `20260909194410_AddCalendarEntries`). Meeting Details backend is **implemented** under Accepted D-010 (migration `20260910165614_AddMeetingDetails`). Vendor Directory tables and behavior are **Accepted / owner-ratified** under [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md); backend is **implemented** (migration `20260918202831_AddVendorDirectory`). Task Management tables and behavior are **Accepted / owner-ratified** under [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260920005925_AddTaskManagement`). Files Repository / File Storage physical and behavior design is **Accepted / owner-ratified** under [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260920151313_AddFilesRepository`; automated validation complete; manual acceptance pending). Employment Portal V1 behavior and ownership contracts are **Accepted / owner-ratified** under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260921153136_ExpandEmploymentPortalOperations`; automated validation complete; manual acceptance pending). Inventory **9 / 9 / 1 / 1 / 1**. Recurrence remains deferred.

# 2. Ownership matrix

| Owner | Logical / physical tables | Main dependants |
|---|---|---|
| Shared Organization | `departments`, `organizational_groups`, `organizational_group_memberships` | Every internal module; Employment Portal committee changes only via Organization-owned contract ([D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)) |
| Employment Portal | `employees`, `employee_status_history`, `employee_job_assignments`, `employee_department_memberships`, `employee_role_assignments`, `employment_change_sets` (logical production write owner; physical entities remain Organization Domain; module root `src/Modules/EmploymentPortal`; existing `src/Modules/Employment` remains Bootstrap/D-011 contracts only; backend **implemented** under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)) | Profiles, Calendar, Tasks, Chat, actor attribution |
| Authentication integration | `employee_identity_links` | Request identity resolution |
| Authorization foundation | `roles` and policy-query contracts | Every protected module |
| Identity — worker/machine authentication | `identity_workers`, `identity_machine_clients`, `identity_machine_client_credentials`, `identity_machine_client_scopes` | Human Identity Worker, MFA Worker and Machine Identity Worker (Layer 1 worker auth); external machine clients (Layer 2/3 client auth and scope checks) |
| Careers | `career_opportunities`, `opportunity_skills` | Website.Submissions |
| Services | `services`, `service_revisions`, `service_catalogs`, `service_catalog_revisions`, `service_catalog_entries`, `service_publication_events`, `service_catalog_publication_events` | Website.Submissions; Organization service management |
| Website.Content | `website_departments` (DepartmentPageContent), `department_*`, company/contact/home/legal CMS roots and revisions, `portfolio_*` | Public read APIs |
| Website.Cms | website `*_publication_events`, `content_authorization_audit_events`, `content_baseline_applications`, CMS draft/publish API and development seeding | Website.Content roots |
| Website.Submissions | `career_applications`, `cv_files`, `service_requests`, attachments, status histories, `meeting_bookings`, `notification_outbox` | Workers/email (future) |
| **Shared Audit/Integration** | **`shared_audit_events`** (owner-ratified and **implemented**; migration `20260908212048_AddSharedAuditFoundation`) | Profiles V1 and later sensitive modules via **contract-only** writes |
| Profiles | `employee_profiles` (V1 owner-ratified and **implemented**; migration `20260908212823_AddEmployeeProfiles`); logical `employee_profile_skills` and photograph relationship remain approved requirements deferred from V1 by [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) (Accepted / owner-ratified) | Directory, participant display projections |
| Calendar | `calendar_entries`, `calendar_entry_participants`, `calendar_external_participants` (**Accepted** physical model in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; migration `20260909194410_AddCalendarEntries`) | Meeting Details |
| Meeting Details | `meeting_details`, `meeting_discussion_points`, `meeting_decisions`, `meeting_action_items` (**Accepted** physical model in [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; migration `20260910165614_AddMeetingDetails`) | Tasks through optional explicit link (deferred from Meeting Details V1 physical per Accepted D-010) |
| Tasks / **Task Management** | `tasks`, `task_assignments`, `task_assignment_status_history` (**Accepted** physical/behavior model in [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; migration `20260920005925_AddTaskManagement`) | Meeting action-item traceability (link deferred) |
| **Vendor Directory** | `vendors`, `vendor_contacts`, `vendor_service_offerings`, `vendor_links` (**Accepted** physical model in [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; migration `20260918202831_AddVendorDirectory`) | Events workflows |
| File Storage foundation | `stored_file_objects` (**Accepted** ownership in [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; migration `20260920151313_AddFilesRepository`) | Profiles (future photograph), Files Repository, Chat |
| Files Repository | `repository_files`, `repository_file_versions`, `repository_file_access_audit_events` (**Accepted** physical/behavior model in [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; migration `20260920151313_AddFilesRepository`) | All active employees |
| Chat | `chat_conversations`, `chat_conversation_members`, `chat_messages`, `chat_message_events`, `chat_attachments` | File Storage foundation |
| Public website migration stream | Existing public Departments, Services, Careers, Content, Portfolio, Submissions, attachments and notification-outbox roots | Internal management adapters/contracts |

# 3. Shared references

- All internal business foreign keys use local `employee_id` for actor and employee references.
- Provider subjects remain isolated in `employee_identity_links`.
- Authentication integration is the sole write owner of `employee_identity_links`. Under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), Employment Portal V1 exposes no identity-link mutation or handoff-request HTTP endpoints and may use an approved Authentication application contract only to **verify** active identity-link existence. It must not write that table directly.
- Profiles do not own name, email, title, department, roles or employment status.
- **Profiles is the sole writer of `employee_profiles`.** Employment Portal must never write `employee_profiles` directly. Future employee creation provisions a profile through a **Profiles-owned** application contract in the **same database transaction**.
- **Shared Audit/Integration is the sole writer of `shared_audit_events`.** Consumers append only through the Shared Audit application contract. Profiles must not write `employment_change_sets`, `employee_status_history`, or any other Employment-owned table for profile auditing. Successful Employment Portal mutations write employment change sets (and status history when status changes) without duplicate Shared Audit success rows; active non-CEO Portal denials write exactly one privacy-safe Shared Audit denial and no employment change set ([D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)).
- **Shared Organization remains sole writer of `organizational_group_memberships`.** Employment Portal may change Administration Committee membership only through an Organization-owned application contract and must not map or own organizational-group entities ([D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)).
- **Bootstrap.Cli / D-011** remain separate non-HTTP Development/non-production workforce workflows under `src/Modules/Employment` Application contracts. They are not replaced by Employment Portal HTTP ([D-011](decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md), [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)).
- Profiles Domain stores profile `EmployeeId` as a scalar and must not reference Organization Domain. Cross-module employee foreign keys for Profiles (and Shared Audit actor FK when required) are configured in **central Persistence** after contributors register entities. No `Profiles.Persistence` → `Organization.Domain` dependency is introduced.
- Calendar does not own employee or department records.
- Careers, Services, Portfolio items, and service requests FK Organization `departments` (canonical HR IDs). Website department page CMS uses `website_departments.organization_department_id`.
- Website.Submissions does not own Careers or Services; applications/requests reference those modules.
- Calendar owns both Department and CompanyWide Project entries within `calendar_entries`; this requirement introduces no `projects` table, multi-department association, separate Project module or write owner, and no project-management status, budgets, members, files, tasks or progress tracking.
- Meeting Details does not duplicate calendar authorization or visibility fields.
- Tasks own formal tasks; Meeting Details own meeting action items.
- Task Management owns all three task tables. Central Persistence owns Task Management command/query implementations, Shared Audit validation, and cross-module employee/department FKs. Its EF mappings live in the mapping-only `TaskManagement.Persistence` project ([D-016](decisions/D-016-PERSISTENCE-PROJECT-LAYOUT.md), accepted). Module root: `src/Modules/TaskManagement` (Api, Application, Domain, Infrastructure, Persistence). See [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md).
- Vendor Directory owns all four vendor tables. Central Persistence owns Vendor Directory command/query implementations, Shared Audit validation, and `vendors.created_by_employee_id` / `archived_by_employee_id` cross-module FKs. Its EF mappings live in the mapping-only `VendorDirectory.Persistence` project ([D-016](decisions/D-016-PERSISTENCE-PROJECT-LAYOUT.md), accepted).
- **File Storage foundation is the sole writer of `stored_file_objects`.** Files Repository, Profiles (future photograph), and Chat obtain stored objects through application contracts and must not own provider credentials. See [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md).
- **Files Repository is the sole writer of `repository_files`, `repository_file_versions`, and `repository_file_access_audit_events`.** Central Persistence owns Files Repository command/query implementations, Shared Audit validation, and cross-module employee/stored-object FKs. Its EF mappings live in the mapping-only `FilesRepository.Persistence` project ([D-016](decisions/D-016-PERSISTENCE-PROJECT-LAYOUT.md), accepted). Module root: `src/Modules/FilesRepository`. Backend is **implemented**.

| **Accepted D-010:** Central `CrossModuleRelationshipConfiguration` owns Meeting Details→Calendar and employee FKs; the Meeting Details contributor owns tables, same-module child FKs, CHECKs, ratified indexes, and concurrency. Meeting Details Domain must not reference Calendar.Domain or Organization.Domain. Calendar.Application owns `ICalendarMeetingDetailsParentAccess` (central Persistence implements it); MeetingDetails.Application may consume that narrow contract only; Calendar.Application must not reference Meeting Details. See [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). |
|---|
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

# 6. Change control

Moving a table to another owner requires an approved decision record covering data migration, API/application-contract changes, deployment order and rollback. Convenience is not sufficient justification for cross-module writes.
