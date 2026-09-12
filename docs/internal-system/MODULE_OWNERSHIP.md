---
title: A Square Internal System Module and Table Ownership
version: 1.4
status: shared-foundation-ratified; shared-audit-profiles-v1-calendar-and-meeting-details-implemented
last_updated: 2026-09-10
---

# 1. Rule

Every physical table and migration has one write owner. A dependent module may read through an application contract or reference an owner-issued key, but must not update another module's table directly.

The 11 shared-foundation table owners are ratified and implemented. Shared Audit (`shared_audit_events`) and Profiles V1 (`employee_profiles`) physical models are **owner-ratified (design)** and **implemented** (migrations generated and applied in disposable PostgreSQL validation). Calendar physical tables are **Accepted / owner-ratified** in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) and Calendar backend is **implemented** (migration `20260909194410_AddCalendarEntries`). Meeting Details backend is **implemented**; [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (migration `20260910165614_AddMeetingDetails`; inventory **5 / 5 / 1 / 1 / 1**). Recurrence remains deferred. [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) is **Accepted / owner-ratified**: V1 photograph/skills deferral governs Profiles V1 delivery scope.

# 2. Ownership matrix

| Owner | Logical / physical tables | Main dependants |
|---|---|---|
| Shared Organization | `departments`, `organizational_groups`, `organizational_group_memberships` | Every internal module |
| Employment Portal | `employees`, `employee_status_history`, `employee_job_assignments`, `employee_department_memberships`, `employee_role_assignments`, `employment_change_sets` | Profiles, Calendar, Tasks, Chat, actor attribution |
| Authentication integration | `employee_identity_links` | Request identity resolution |
| Authorization foundation | `roles` and policy-query contracts | Every protected module |
| **Shared Audit/Integration** | **`shared_audit_events`** (owner-ratified and **implemented**; migration `20260908212048_AddSharedAuditFoundation`) | Profiles V1 and later sensitive modules via **contract-only** writes |
| Profiles | `employee_profiles` (V1 owner-ratified and **implemented**; migration `20260908212823_AddEmployeeProfiles`); logical `employee_profile_skills` and photograph relationship remain approved requirements deferred from V1 by [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) (Accepted / owner-ratified) | Directory, participant display projections |
| Calendar | `calendar_entries`, `calendar_entry_participants`, `calendar_external_participants` (**Accepted** physical model in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; migration `20260909194410_AddCalendarEntries`) | Meeting Details |
| Meeting Details | `meeting_details`, `meeting_discussion_points`, `meeting_decisions`, `meeting_action_items` (**Accepted** physical model in [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md); backend **implemented**; migration `20260910165614_AddMeetingDetails`) | Tasks through optional explicit link (deferred from Meeting Details V1 physical per Accepted D-010) |
| Tasks | `tasks`, `task_assignments`, `task_assignment_status_history` | Meeting action-item traceability |
| Vendors | `vendors`, `vendor_contacts`, `vendor_service_offerings`, `vendor_links` | Events workflows |
| File-storage foundation | `stored_file_objects` | Profiles (future photograph), Files Repository, Chat |
| Files Repository | `repository_files`, `repository_file_versions`, `repository_file_access_audit_events` | All active employees |
| Chat | `chat_conversations`, `chat_conversation_members`, `chat_messages`, `chat_message_events`, `chat_attachments` | File-storage foundation |
| Public website migration stream | Existing public Departments, Services, Careers, Content, Portfolio, Submissions, attachments and notification-outbox roots | Internal management adapters/contracts |

# 3. Shared references

- All internal business foreign keys use local `employee_id` for actor and employee references.
- Provider subjects remain isolated in `employee_identity_links`.
- Authentication integration is the sole write owner of `employee_identity_links`. Employment Portal may initiate an onboarding or linking request through an approved application contract, but it must not write that table directly.
- Profiles do not own name, email, title, department, roles or employment status.
- **Profiles is the sole writer of `employee_profiles`.** Employment Portal must never write `employee_profiles` directly. Future employee creation provisions a profile through a **Profiles-owned** application contract in the **same database transaction**.
- **Shared Audit/Integration is the sole writer of `shared_audit_events`.** Consumers append only through the Shared Audit application contract. Profiles must not write `employment_change_sets`, `employee_status_history`, or any other Employment-owned table for profile auditing.
- Profiles Domain stores profile `EmployeeId` as a scalar and must not reference Organization Domain. Cross-module employee foreign keys for Profiles (and Shared Audit actor FK when required) are configured in **central Persistence** after contributors register entities. No `Profiles.Persistence` → `Organization.Domain` dependency is introduced.
- Calendar does not own employee or department records.
- Calendar owns both Department and CompanyWide Project entries within `calendar_entries`; this requirement introduces no `projects` table, multi-department association, separate Project module or write owner, and no project-management status, budgets, members, files, tasks or progress tracking.
- Meeting Details does not duplicate calendar authorization or visibility fields.
- Tasks own formal tasks; Meeting Details own meeting action items.

| **Accepted D-010:** Central `CrossModuleRelationshipConfiguration` owns Meeting Details→Calendar and employee FKs; the Meeting Details contributor owns tables, same-module child FKs, CHECKs, ratified indexes, and concurrency. Meeting Details Domain must not reference Calendar.Domain or Organization.Domain. Calendar.Application owns `ICalendarMeetingDetailsParentAccess` (central Persistence implements it); MeetingDetails.Application may consume that narrow contract only; Calendar.Application must not reference Meeting Details. See [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). |
|---|
- File-storage owns Blob-object metadata; Repository, Profiles (future photograph) and Chat own their respective business relationships.

# 4. Migration ownership

D-007 ratifies one `InternalSystemDbContext`, the `A.Square.InternalSystem.Persistence` migrations assembly, one model snapshot, the `internal` schema and a serialized migration sequence controlled by a designated migration maintainer. `InitialInternalFoundation` implements only the ratified shared tables.

Before a later migration, ratify its physical fields, named constraints/indexes, sole owners, sequence and contracts. Feature authors provide mappings through an owner-specific configuration-only project implementing `IInternalModelConfigurationContributor`. Those projects reference the EF-only persistence abstraction and their own Domain model, never the writable `A.Square.InternalSystem.Persistence` assembly. The central assembly explicitly composes approved contributors and remains the sole context, snapshot and migration stream. The migration maintainer designation remains an operational assignment to record before shared-environment deployment.

## Implemented migration stream (Shared Audit + Profiles V1 + Calendar + Meeting Details)

1. `20260903050237_InitialInternalFoundation` (implemented)
2. `20260908212048_AddSharedAuditFoundation` (implemented)
3. `20260908212823_AddEmployeeProfiles` (implemented)
4. `20260909194410_AddCalendarEntries` (implemented)
5. `20260910165614_AddMeetingDetails` (implemented)

Inventory: **5** migrations, **5** designers, **1** model snapshot, **1** production `DbContext`, **1** central migration stream. Do not rewrite or regenerate migrations 1–4 (or published Meeting Details migration history).

Meeting Details backend is **implemented**. [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified**; migration `20260910165614_AddMeetingDetails`. Inventory: **5 / 5 / 1 / 1 / 1**. Recurrence remains deferred.

# 5. Dependency order

1. Shared Organization, Employment, Authorization and authentication-link foundation
2. Authentication provider adapter supplied through the approved handoff contract
3. Public-schema reconciliation before public-integrated modules
4. **Shared Audit foundation** (`shared_audit_events`) before Profiles V1 — **implemented**
5. **Profiles V1** (`employee_profiles` bio/phone only per D-008 Accepted / owner-ratified; photograph/skills deferred approved requirements) — **implemented** (backend)
6. File-storage foundation before Profiles photograph restoration
7. Calendar — physical/behavior packet **Accepted** ([D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)); backend and `20260909194410_AddCalendarEntries` **implemented**
8. Meeting Details — backend **implemented**; [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) **Accepted / owner-ratified** (migration `20260910165614_AddMeetingDetails`)
9. Tasks and optional action-item link
10. Remaining modules according to their dependencies

# 6. Change control

Moving a table to another owner requires an approved decision record covering data migration, API/application-contract changes, deployment order and rollback. Convenience is not sufficient justification for cross-module writes.
