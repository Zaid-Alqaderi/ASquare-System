---
title: A Square Canonical Internal Data Model
version: 1.5
status: locked-logical-model
last_updated: 2026-09-20
authority: checkpoint-3c-approved
---

# 1. Purpose, scope and authority

This document is the approved logical database baseline for the internal A Square company-management system. It translates the locked functional and RBAC requirements into shared PostgreSQL tables, relationships, ownership boundaries and lifecycle constraints before ASP.NET Core implementation begins.

| **Implementation boundary:** This remains the locked logical model. D-007 and the physical foundation documents ratify the 11 dedicated-internal foundation tables; Shared Audit and Profiles V1 physical models are additionally **owner-ratified and implemented** (V1 bio/phone under D-008; photo/skills deferred). Calendar physical tables and V1 behavior clarifications are **Accepted / owner-ratified** in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md); Calendar backend is **implemented**. Meeting Details backend is **implemented**. [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (migration `20260910165614_AddMeetingDetails`). Vendor Directory is **Accepted / owner-ratified** in [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md) and **implemented**. Task Management physical/behavior design is **Accepted / owner-ratified** in [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260920005925_AddTaskManagement`). Files Repository / File Storage physical/behavior design is **Accepted / owner-ratified** in [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260920151313_AddFilesRepository`; automated validation complete; manual acceptance pending). Employment Portal physical/behavior design is **Accepted / owner-ratified** in [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260921153136_ExpandEmploymentPortalOperations`). Public table reuse/adapters remain gated by `PUBLIC_SITE_RECONCILIATION.md`; other logical tables still require focused physical ratification before migration. |
|---|

## 1.1 Included modules

- Shared employee, department, role and organizational-group foundation.

- Employee Profiles.

- Calendar and Meeting Details.

- Task Management with independent assignments.

- Vendor Directory and Files Repository.

- CEO-only Employment Portal.

- Private direct and custom group Chat.

- Shared auditing, concurrency, file-storage and historical-record rules.

## 1.2 Excluded or deferred

- Recreating or renaming public website tables already owned by the public-site migration stream.

- ~~Employee password storage or authentication-provider implementation.~~ **Withdrawn 2026-09-25** ([D-028](decisions/D-028-IDENTITY-VS-ORGANIZATION.md), [D-035](decisions/D-035-REQUEST-IDENTITY-ADAPTER.md), [D-037](decisions/D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md)): the backend owns human authentication (activation → credentials → MFA → access). Identity owns credentials, password hashes, sessions, MFA enrollment, workers and machine clients; Organization owns employees, roles and departments; the JWT `sub` is `employees.id`; Cloudflare is not an identity source. `employee_identity_links` is kept at launch (D-028 exception) and dropped later. WebAuthn and worker mTLS are deferred, not rejected.

- Automatic company, department or committee Chat rooms in version one.

- Recurring calendar series in version one.

- Exact file-size, file-type, malware-scanning and Blob-container configuration for modules other than Files Repository V1 (Files V1 values are ratified in [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md)).

- Physical mappings for modules beyond the ratified shared foundation and Accepted feature packets (including Accepted D-014 for Files Repository / File Storage).

# 2. Locked canonical modeling rules

- PostgreSQL is the canonical business-data store; UUIDs identify aggregates and timestamptz stores UTC instants.

- Table and column names use lowercase snake_case.

- Business and audit history is archived, ended or deactivated rather than normally hard-deleted.

- Foreign-key deletion defaults to RESTRICT or NO ACTION for historical and business records.

- Every editable aggregate uses an optimistic-concurrency token such as row_version.

- Sensitive create, update, archive, restore, status, role, download and employment operations are audited.

- The CEO has the global business-authority override except for the explicit private-Chat membership boundary.

- Security roles and organizational-group memberships are separate concepts and separate tables.

- Every employee has at most one active department membership; historical memberships remain stored.

- Global administrators may have no active department.

- One task may have multiple assignees, but every assignment has an independent lifecycle.

- Authorization derives scope from trusted database relationships and stored resource context, never from client-supplied scope alone.

# 3. Module ownership and dependency overview

Each table has one write owner. Other modules reference it through keys or application contracts; they do not write another module's tables directly.

| **Module / foundation**   | **Owned tables**                                                               | **Primary dependants**                   |
|---------------------------|--------------------------------------------------------------------------------|------------------------------------------|
| Shared Organization        | departments; organizational_groups; organizational_group_memberships           | Every internal module                    |
| Employment Portal          | employees; employee_status_history; employee_job_assignments; employee_department_memberships; employee_role_assignments; employment_change_sets | Profiles, Calendar, Tasks, Chat and audit attribution |
| Authentication integration | employee_identity_links                                                        | Request identity resolution; Employment onboarding through an approved contract |
| Authorization foundation   | roles and policy-query contracts                                               | Every protected module                   |
| Profiles                  | employee_profiles; employee_profile_skills (D-008 Accepted / owner-ratified: skills deferred from V1) | Directory queries; Calendar participants |
| Calendar                  | calendar_entries; internal/external participants                               | Meeting Details                          |
| Meeting Details           | meeting_details; discussion points; decisions; action items                    | Tasks through optional link (deferred from Meeting Details V1 physical per Accepted D-010) |
| Tasks                     | tasks; task_assignments; assignment status history                             | Meeting action-item traceability         |
| Vendors                   | vendors; contacts; offerings; links                                            | Events workflows                         |
| File Storage              | stored_file_objects                                                            | Repository, Profiles (future photograph) and Chat |
| Files Repository          | repository_files; versions; access audit                                       | All active employees                     |
| Chat                      | conversations; memberships; messages; events; attachments; notification preferences | File Storage foundation              |
| Shared audit/integration  | shared_audit_events (physical model owner-ratified (design) and implemented); notification outbox where applicable | Sensitive modules via contract-only writes |
| Reports                   | reports; report_recipients; report_attachments                                 | Organization hierarchy; File Storage     |
| Notes                     | personal_notes                                                                 | Active employee owner only               |

# 4. Shared organization and employment foundation

## 4.1 departments

Canonical company departments, including IT Solutions, Marketing and Events. Existing public-site ownership must be preserved during reconciliation.

**Owner:** Shared Organization

| **Column**             | **Meaning and rule**                                          |
|------------------------|---------------------------------------------------------------|
| id                     | UUID primary key.                                             |
| code                   | Stable unique business code.                                  |
| display_name           | Human-readable department name.                               |
| is_active              | Controls new assignment eligibility without deleting history. |
| created_at, updated_at | UTC record timestamps.                                        |

## 4.2 employees

Permanent local employee identity used by every internal business table. It is not a password or authentication-account table.

**Owner:** Employment Portal

| **Column**             | **Meaning and rule**                                              |
|------------------------|-------------------------------------------------------------------|
| id                     | Internal UUID referenced throughout the system.                   |
| employee_number        | Stable unique company identifier.                                 |
| display_name           | Official internal display name.                                   |
| work_email             | Unique Purelymail company email.                                  |
| employment_status      | PendingOnboarding, Active or Deactivated.                         |
| hired_at               | Initial hiring date.                                              |
| activated_at           | First system activation timestamp.                                |
| deactivated_at         | Most recent deactivation timestamp, nullable.                     |
| created_by_employee_id | CEO who created the record; nullable only for reviewed bootstrap. |
| created_at, updated_at | UTC record timestamps.                                            |
| row_version            | Optimistic-concurrency token.                                     |

| **Corrected job-title rule:** employees does not contain a current job_title column. The current title is derived from the single active employee_job_assignments row where ended_at is null. Profiles and directory queries join that active row, so promotions cannot create two competing authoritative values. |
|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

## 4.3 employee_identity_links

Connects a local employee to the stable subject supplied by the authentication owner. The backend stores no password.

**Owner:** Authentication integration

Authentication integration is the sole write owner. Only that module may create, update, link or unlink `employee_identity_links` records. The Employment Portal owns `employees`. Under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), Employment Portal V1 exposes **no** identity-link mutation or handoff-request HTTP endpoints and may use an approved Authentication application contract only to **verify** that an active identity link exists (activate/reactivate/handover prerequisites). It must not write `employee_identity_links` directly.

| **Column**             | **Meaning and rule**                                  |
|------------------------|-------------------------------------------------------|
| id                     | Identity-link UUID.                                   |
| employee_id            | FK to employees.                                      |
| identity_provider      | Agreed provider identifier.                           |
| tenant_id              | External tenant identifier when applicable.           |
| subject_id             | Stable external subject; unique with provider/tenant. |
| linked_at, unlinked_at | Effective link period.                                |
| linked_by_employee_id  | Authorized actor or provisioning process identity.    |

## 4.4 employee_job_assignments

Authoritative current job title and complete promotion/title history.

**Owner:** Employment Portal

| **Column**              | **Meaning and rule**                           |
|-------------------------|------------------------------------------------|
| id                      | Job-assignment UUID.                           |
| employee_id             | FK to employees.                               |
| job_title               | Title valid for this effective period.         |
| started_at, ended_at    | Effective period; ended_at null means current. |
| change_reason           | Hiring, promotion or another approved reason.  |
| assigned_by_employee_id | CEO actor.                                     |
| created_at              | UTC insertion time.                            |

Constraint: one active job assignment per employee, enforced by a partial unique index where ended_at is null.

## 4.5 employee_department_memberships

Preserves department assignment and transfer history.

**Owner:** Employment Portal

| **Column**              | **Meaning and rule**                    |
|-------------------------|-----------------------------------------|
| id                      | Membership UUID.                        |
| employee_id             | FK to employees.                        |
| department_id           | FK to departments.                      |
| started_at, ended_at    | Effective period.                       |
| assigned_by_employee_id | CEO actor.                              |
| change_reason           | Optional transfer or correction reason. |
| created_at              | UTC insertion time.                     |

Constraint: at most one active department per employee. Global administrators may legitimately have no active department.

## 4.6 roles and employee_role_assignments

Seeded application roles and their dated assignments.

**Write owners:**

- `roles`: Authorization foundation
- `employee_role_assignments`: Employment Portal

| **Column**                   | **Meaning and rule**                                                                     |
|------------------------------|------------------------------------------------------------------------------------------|
| roles                        | id, stable code and display name for Employee, HeadOfDepartment, Administration and CEO. |
| employee_role_assignments.id | Assignment UUID.                                                                         |
| employee_id, role_id         | Employee and seeded role.                                                                |
| scope_department_id          | Required only for HeadOfDepartment; null for Administration and CEO.                     |
| started_at, ended_at         | Effective period.                                                                        |
| assigned_by_employee_id      | CEO actor.                                                                               |
| reason, created_at           | Business reason and insertion time.                                                      |

- Only one active CEO assignment is permitted.

- Normally one active Head is permitted per department.

- A Head's scoped department must match that employee's active department.

- Overlapping duplicate assignments are prohibited.

- Revocation ends an assignment rather than deleting it.

## 4.7 organizational_groups and organizational_group_memberships

Explicit organizational membership, kept separate from RBAC role assignments. The Administration Committee is the first required group.

**Owner:** Shared Organization

| **Column**                           | **Meaning and rule**                                     |
|--------------------------------------|----------------------------------------------------------|
| organizational_groups                | id, stable code, display name, is_active and created_at. |
| organizational_group_memberships.id  | Membership UUID.                                         |
| organizational_group_id, employee_id | Group and member.                                        |
| started_at, ended_at                 | Effective period.                                        |
| assigned_by_employee_id              | CEO actor.                                               |
| reason, created_at                   | Optional reason and insertion time.                      |

Normal committee composition includes the active Department Heads and designated active global administrators. Explicit rows are authoritative; role assignment never implies membership, and temporary vacancies remain possible so deactivation is never blocked. Under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), Employment Portal may change Administration Committee membership only through an Organization-owned application contract and must not map or own organizational-group entities.

## 4.8 Committee permissions ([D-042](decisions/D-042-COMMITTEE-PERMISSIONS.md))

**Owner:** Shared Organization

- `organizational_groups` gains `description` (nullable) and `is_system` (true for the Administration Committee, which cannot be renamed or deactivated).
- `permissions`: seeded reference catalog (`code`, `module`, `display_name`, `description`), generated from `PermissionCodes`.
- `organizational_group_permission_grants`: dated committee grants (`granted_at/by`, `revoked_at/by`); one active grant per committee and code.
- `organizational_group_membership_permission_grants`: dated member-specific grants on a membership; one active grant per membership and code.
- Effective permissions are additive and only come from active grants on active committees and active memberships. Grants are revoked, never deleted.

# 5. Employee Profiles

| **V1 physical delivery ([D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md), Accepted / owner-ratified):** Profiles V1 physically stores only `professional_biography` and `work_phone` on `employee_profiles`. Logical photograph and skills requirements below remain approved product requirements **deferred** by D-008 (not cancelled). See [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) (**owner-ratified (design)** and **implemented** for Shared Audit + Profiles V1). Do **not** implement photograph or skills in Profiles V1. |
|---|

## 5.1 employee_profiles

Employee-editable profile content. Authoritative employment fields remain outside this table.

**Owner:** Profiles

| **Column**                   | **Meaning and rule**                                    |
|------------------------------|---------------------------------------------------------|
| employee_id                  | Primary key and FK to employees.                        |
| profile_photo_file_object_id | Nullable FK to a clean private stored_file_objects row. **Locked logical requirement; omitted from Profiles V1 physical table by D-008 (Accepted / owner-ratified).** |
| work_phone                   | Employee-editable work number. **V1 physical field.** |
| professional_biography       | Normalized professional biography. **V1 physical field.** |
| created_at, updated_at       | UTC record timestamps.                                  |
| row_version                  | Optimistic-concurrency token.                           |

V1 physical table must **not** include `updated_by_employee_id`. Profile mutations are audited through Shared Audit (`shared_audit_events`), not an updated-by column on the profile row.

## 5.2 employee_profile_skills

Flexible normalized skill rows instead of arrays or comma-separated text.

**Owner:** Profiles

| **Column**    | **Meaning and rule**        |
|---------------|-----------------------------|
| id            | Skill-entry UUID.           |
| employee_id   | Profile owner.              |
| skill_name    | Normalized free-text skill. |
| display_order | Profile ordering.           |
| created_at    | UTC insertion time.         |

Unique normalized (employee_id, skill_name) prevents duplicates.

**Deferred from Profiles V1 by D-008 (Accepted / owner-ratified).** Restoration uses a later migration after V1; do not rewrite the Profiles V1 migration. This logical table remains an approved product requirement.

| **Directory projection:** The profile read model joins employees, the active employee_job_assignments row, the active department membership and employee_profiles. Name, work email, current title, department, roles and employment status are not self-service fields. Profiles V1 HTTP responses omit roles, committee membership, identity subjects, employment history and `employee_number`. Active roles may still be loaded for authorization elsewhere and are not exposed on normal Profiles endpoints ([§11.3](#113-locked-employment-behavior)). |
|---|

## 5.3 shared_audit_events (cross-cutting; Profiles consumer)

Reusable append-only audit store. **Owner:** Shared Audit/Integration. Physical model is **owner-ratified (design)** and **implemented** in [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md).

Logical columns: `id`; `occurred_at`; `correlation_id` (server-generated operation UUID, not an external trace/Ray id); `actor_employee_id`; `module_code`; `action_code`; `resource_type`; opaque nullable `resource_id` (no target-employee FK); `outcome` (`Succeeded` \| `Denied`); nullable `before_snapshot` / `after_snapshot` JSONB (non-null values are JSON objects); nullable `snapshot_schema_version` (NULL when both snapshots are NULL; **NOT NULL and ≥ 1** when either snapshot is present—PostgreSQL CHECK must use an explicit `IS NOT NULL` limb).

Generic table rules do **not** tie `outcome` to snapshot presence. Profiles V1 application-contract rules still require both Profiles-only snapshots for `ProfileSelfUpdated` / `ProfileCeoUpdated`, and both snapshots null for `ProfileUpdateDenied`.

Writes are **contract-only**. Profiles must not write Employment-owned audit/history tables. Profiles V1 snapshot allowlist is only professional biography and work phone.

# 6. Calendar

| **Physical ratification gate:** Calendar physical tables and V1 behavior clarifications are Accepted in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md), with active global Administration authority amended by [D-048](decisions/D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md). Exact CHECKs and indexes are Accepted in [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md). Calendar and Meeting Details backends are implemented; recurrence remains deferred. | |
|---|---|

## 6.1 calendar_entries

One aggregate supports DepartmentMeeting, EventDate, Project, ClientMeeting and OnSiteMeeting without storing a user-selected visibility role. Under D-049, an active internal participant relationship contributes read visibility to its ClientMeeting while remaining separate from management authority.

**Owner:** Calendar

| **Column**                             | **Meaning and rule**                                                     |
|----------------------------------------|--------------------------------------------------------------------------|
| id                                     | Calendar-entry UUID.                                                     |
| entry_type                             | DepartmentMeeting, EventDate, Project, ClientMeeting or OnSiteMeeting.   |
| title, description                     | Required title and optional normalized description.                      |
| project_scope                          | For Project only: Department or CompanyWide; null for other entry types.             |
| department_id                          | For Project: exactly one department when scope is Department and null when CompanyWide; no multi-department association. Required for DepartmentMeeting; Events context for EventDate. |
| client_name_snapshot                   | Required only for ClientMeeting.                                         |
| is_all_day                             | Selects all-day versus timed representation; must be true for Project.   |
| start_date, end_date                   | Used only for all-day entries; for Project these are the start and inclusive deadline. |
| starts_at, ends_at                     | UTC instants used only for timed entries; Project does not use them.     |
| time_zone_id                           | Original applicable IANA time-zone identifier for timed entries; per D-009 decision G, all-day entries (including non-Project all-day types) and Project dates use date-only intent and store `time_zone_id = NULL`. |
| location_type                          | Physical, Online, Hybrid or Unspecified.                                 |
| location_text, online_meeting_url      | Conditional location information.                                        |
| status                                 | Scheduled, Cancelled or Archived.                                        |
| created_by_employee_id                 | Authorized creator.                                                      |
| cancelled_by_employee_id, cancelled_at | Cancellation attribution.                                                |
| archived_by_employee_id, archived_at   | Archive attribution.                                                     |
| created_at, updated_at, row_version    | Timestamps and concurrency token.                                        |

| **Locked time model:** Calendar supports both all-day and timed entries. Database checks require exactly the appropriate date or timestamp pair. Project requires PostgreSQL `date` values for `start_date` and inclusive-deadline `end_date`, requires `end_date >= start_date`, permits equality for one day, and stores no time or time-zone value. |
|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

A Project entry is a Calendar-owned date range, not a new aggregate, authoritative project-management record or `projects` table. Its title identifies the project for calendar presentation. Do not add project status, budgets, members, files, tasks, progress tracking or other project-management functionality. It uses only the ordinary Calendar status and lifecycle.

## 6.2 calendar_entry_participants

Explicit internal organizers and attendees without materializing every employee in broad audiences.

**Owner:** Calendar

| **Column**                     | **Meaning and rule**                |
|--------------------------------|-------------------------------------|
| calendar_entry_id, employee_id | Parent entry and internal employee. |
| participant_role               | Organizer or Attendee.              |
| added_by_employee_id, added_at | Addition attribution.               |
| removed_at                     | Historical removal timestamp.       |

## 6.3 calendar_external_participants

Optional external attendees, primarily for client meetings; they are not employees and cannot authenticate.

**Owner:** Calendar

| **Column**        | **Meaning and rule**          |
|-------------------|-------------------------------|
| id                | External-participant UUID.    |
| calendar_entry_id | Parent entry.                 |
| display_name      | External attendee name.       |
| organization_name | Optional client organization. |
| email             | Optional contact email.       |
| removed_at                     | Historical external-participant removal timestamp. **Introduced by D-009 decision M**; active external participants have `removed_at IS NULL`, and removal is soft-removal with history retained. |
| created_at        | UTC insertion time.           |

## 6.4 Type-specific authority

| **Entry type**     | **Create**                  | **View**                    | **Modify/archive**              |
|--------------------|-----------------------------|-----------------------------|---------------------------------|
| Department meeting | Matching Head; global Administration; CEO | All active employees | Creating Head within scope; global Administration; CEO |
| Event date         | Events Head; global Administration; CEO | All active employees | Events Head; global Administration; CEO |
| Project            | Matching Head for own Department scope; active global `Administration` role holders and CEO for either scope | Department: CEO, active global `Administration` role holders and current active department members; CompanyWide: every active employee | Matching Head for own Department scope; active global `Administration` role holders and CEO for either scope |
| Client meeting     | Active committee members; global Administration; CEO | Active committee members; global Administration; CEO | Global Administration; CEO; creator only while the creator remains an active Administration Committee member |
| On-site meeting    | Global Administration; CEO  | All active employees        | Global Administration; CEO      |

For Project entries, manage means create, edit, reschedule and cancel. Cancellation preserves history; ordinary hard deletion is unavailable. A Head cannot manage CompanyWide Projects, Employee alone cannot manage Projects, and global administrator authority comes from an active global `Administration` role assignment—not from Administration Committee membership.

Department Project visibility uses the employee's current active department only. Other-department Employee or Head roles, committee membership and historical department membership grant no visibility. CompanyWide Projects are visible to every active employee; inactive or former employees have no normal Calendar access.

The All filter means all entries visible to the current employee. It must not reveal hidden client meetings through counts, identifiers, search, exports or related records.

# 7. Meeting Details

| **Accepted D-010:** Physical columns, soft-removal, date-only `due_date`, deferred Task link, validation, API, locking, and audit are governed by [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). Meeting Details backend is **implemented** (migration `20260910165614_AddMeetingDetails`; inventory **5 / 5 / 1 / 1 / 1**). **Revision-history limitation (MD-16):** updating summary/notes overwrites live values; Shared Audit does not store raw text; V1 cannot reconstruct earlier summary/note versions. |
|---|

## 7.1 meeting_details

One-to-one meeting record. Visibility is inherited exclusively from its parent calendar entry.

**Owner:** Meeting Details

| **Column**                          | **Meaning and rule**                                              |
|-------------------------------------|-------------------------------------------------------------------|
| id                                  | Meeting-details UUID.                                             |
| calendar_entry_id                   | Unique FK to a DepartmentMeeting, ClientMeeting or OnSiteMeeting. |
| summary                             | Main meeting summary.                                             |
| additional_notes                    | Optional general notes.                                           |
| recorded_by_employee_id             | Original recorder.                                                |
| created_at, updated_at, row_version | Timestamps and concurrency token.                                 |

EventDate and Project cannot receive Meeting Details. This invariant is enforced transactionally and covered by integration tests. (`Event` is the product label for Calendar value `EventDate`.)

| **Accepted D-010:** Eligibility remains application-owned inside the locking transaction; the FK proves parent existence only, not eligible type. `recorded_by_employee_id` is set once from the authenticated POST actor, is immutable thereafter, is not accepted in POST/PATCH JSON, remains preserved if that employee later becomes inactive, and is returned only as `recordedByEmployeeId` (no employee display data). |
|---|

## 7.2 meeting_discussion_points and meeting_decisions

Structured, ordered child records for reference and searching.

**Owner:** Meeting Details

| **Column**         | **Meaning and rule**               |
|--------------------|------------------------------------|
| id                 | Child UUID.                        |
| meeting_details_id | Parent Meeting Details.            |
| content            | Discussion point or decision text. |
| display_order      | Stable presentation order.         |
| created_at         | UTC insertion time.                |

| **Accepted D-010:** Add nullable `removed_at` for soft-removal history. Active rows have `removed_at IS NULL`. V1 responses return active rows only. Clients do not submit `displayOrder`; array position assigns zero-based order on replace. |
|---|

## 7.3 meeting_action_items

Structured follow-up item. Creating a meeting action item does not automatically create a Task.

**Owner:** Meeting Details

| **Column**                | **Meaning and rule**           |
|---------------------------|--------------------------------|
| id                        | Action-item UUID.              |
| meeting_details_id        | Parent Meeting Details.        |
| description               | Required follow-up action.     |
| owner_employee_id         | Optional responsible employee. |
| due_at                    | Optional deadline (logical name in Locked model). |
| linked_task_id            | Optional FK to tasks (logical future link). |
| display_order, created_at | Ordering and insertion time.   |

| **Locked conversion rule:** Creating a meeting action item does not automatically create a Task. A later authorized action may create and link a formal Task without losing the meeting origin. |
|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

| **Accepted D-010 V1 physical alignment:** Use PostgreSQL `due_date` (`date`) instead of `due_at`/`timestamptz`. Omit `linked_task_id` from the first Meeting Details migration (Task link deferred until Tasks exists). Add nullable `removed_at`. Non-null `ownerEmployeeId` must be a well-formed non-empty UUID string; non-string/malformed/empty UUID and missing/inactive employees share the same fixed 400 detail (`Action-item owner must reference an active employee.`). Assignment grants no visibility; later inactivity preserves the historical FK. Canonical edge trim uses exactly U+0020/U+0009/U+000A/U+000D (any number of consecutive edge occurrences); parameterless `Trim()`/`btrim` forbidden. |
|---|

# 8. Task Management

| **Accepted D-013:** Exact physical columns, nullability (including nullable `assignee_department_id_snapshot`), UUID concurrency, optional description, archive actor pairing, constraints, indexes, API, authorization, lifecycle, and Shared Audit privacy are governed by [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md). The logical summary below remains the product vocabulary; where it conflicts with D-013, **D-013 wins**. Backend is **implemented** (migration `20260920005925_AddTaskManagement`). |
|---|

## 8.1 tasks

Shared task information. Overall workflow and timeline results are system-derived from assignments and are **not** redundantly persisted.

**Owner:** Task Management

| **Column**                             | **Meaning and rule**                            |
|----------------------------------------|-------------------------------------------------|
| id                                     | Task UUID.                                      |
| title                                  | Required normalized title (max 255).            |
| description                            | Optional normalized description (max 4000).     |
| priority                               | Low, Normal, High or Urgent.                    |
| deadline_at, time_zone_id              | Shared UTC deadline and required IANA time-zone identifier (display/context only). |
| created_by_employee_id                 | Authorized creator.                             |
| created_at, updated_at                 | UTC record timestamps.                          |
| cancelled_at, cancelled_by_employee_id | Whole-task cancellation attribution (paired).   |
| archived_at, archived_by_employee_id   | Optional archive attribution (paired).          |
| row_version                            | UUID optimistic-concurrency token.              |

## 8.2 task_assignments

One independent lifecycle row per assignee. A task may have multiple assignments.

**Owner:** Task Management

| **Column**                             | **Meaning and rule**                                                                 |
|----------------------------------------|--------------------------------------------------------------------------------------|
| id                                     | Assignment UUID.                                                                     |
| task_id                                | Parent task.                                                                         |
| assignee_employee_id                   | Assigned employee.                                                                   |
| assignee_department_id_snapshot        | Nullable immutable department context when assigned; NULL when the assignee had no active department; non-null values FK to departments. |
| status                                 | PendingAcceptance, Accepted, InProgress, Completed, Rejected, Withdrawn or Replaced. |
| assigned_by_employee_id, assigned_at   | Assignment attribution.                                                              |
| accepted_at, started_at, completed_at  | Positive workflow timestamps.                                                        |
| rejected_at, rejection_reason          | Rejection data; reason required when Rejected.                                       |
| withdrawn_at, withdrawn_by_employee_id | Authorized resolution/removal.                                                       |
| replacement_assignment_id              | Optional replacement link (not self).                                                |
| row_version                            | Independent UUID concurrency token.                                                  |

A partial unique constraint prevents duplicate unresolved assignments for the same employee and task.

## 8.3 task_assignment_status_history

Append-only assignment transition history written in the same transaction as the assignment update.

**Owner:** Task Management

| **Column**                    | **Meaning and rule**                        |
|-------------------------------|---------------------------------------------|
| id, task_assignment_id        | History UUID and affected assignment.       |
| previous_status, new_status   | Transition endpoints.                       |
| changed_by_employee_id        | Actor.                                      |
| reason                        | Required for rejection; optional otherwise. |
| operation_id                  | Idempotency identifier (UUID).              |
| version_before, version_after | Exact UUID concurrency tokens before/after (not numeric increments). |
| changed_at                    | UTC transition time.                        |

## 8.4 Independent lifecycle and derived status

- Only the assignee accepts, rejects, starts or completes that assignee's assignment.

- A rejection affects only that assignment and must be resolved by withdrawal or replacement.

- The task cannot complete while an unresolved rejection remains.

- The task completes only when every active assignment is completed.

- Per-assignment and overall timeline outcomes are OnTrack, Overdue, CompletedOnTime or CompletedLate and are never manually selected.

- The overall task is CompletedOnTime only when all required assignments complete by the shared deadline.

- Archive is limited to Cancelled or fully Completed tasks; restore clears archive metadata without reopening. Withdrawing the final unresolved assignment is forbidden; replacing it atomically is allowed. Department snapshots are nullable. See D-013.

## 8.5 Visibility and management

| **Actor**            | **View**                                                         | **Manage**                                                  |
|----------------------|------------------------------------------------------------------|-------------------------------------------------------------|
| Assigned employee    | Current and historical assigned tasks; complete assignee list    | Own assignment workflow only                                |
| Department Head      | Snapshot-in-scope tasks (**non-null** snapshots only) **or** personally assigned tasks | Only when every assignment snapshot is non-null and in Head scope |
| Global administrator | All company tasks                                                | Global edit/reassignment/archive/restore; cancel only when original creator |
| CEO                  | All company tasks                                                | Full authority                                              |

| **Cross-department protection:** A Head may view a cross-department task involving the Head's department and may see its complete assignee list, but cannot modify that task or its assignments. Historical employee access remains after withdrawal, replacement, completion or transfer. Head list/GET visibility also includes personally assigned tasks. Creator cancel remains action-specific. |
|---|

# 9. Vendor Directory

## 9.1 vendors

Main internal vendor record, archived rather than permanently deleted.

**Owner:** Vendor Directory

| **Column**                           | **Meaning and rule**                                        |
|--------------------------------------|-------------------------------------------------------------|
| id                                   | Vendor UUID.                                                |
| display_name                         | Vendor or company name.                                     |
| category                             | General vendor category.                                    |
| description, address                 | Internal description and location.                          |
| internal_notes                       | Internal collaboration notes visible to authorized viewers. |
| status                               | Active, Inactive or Archived.                               |
| created_by_employee_id               | Events Head or CEO.                                         |
| created_at, updated_at               | UTC record timestamps.                                      |
| archived_at, archived_by_employee_id | Archive attribution.                                        |
| row_version                          | Optimistic-concurrency token.                               |

## 9.2 vendor_contacts, vendor_service_offerings and vendor_links

Normalized child tables prevent repeating groups and comma-separated values.

**Owner:** Vendor Directory

| **Column**               | **Meaning and rule**                                                              |
|--------------------------|-----------------------------------------------------------------------------------|
| vendor_contacts          | id, vendor_id, full_name, job_title, email, phone_number, is_primary, timestamps. |
| vendor_service_offerings | id, vendor_id, service_name, description and created_at.                          |
| vendor_links             | id, vendor_id, link_type, validated HTTPS url and created_at.                     |

At most one active primary contact is permitted per vendor.

## 9.3 Vendor authorization

| **Actor**              | **View full record**             | **Create/update/archive/restore** |
|------------------------|----------------------------------|-----------------------------------|
| Active Events employee | Yes                              | No                                |
| Events Head            | Yes                              | Yes                               |
| Other Heads            | Yes through committee membership | No                                |
| Global administrators  | Yes through committee membership | No                                |
| CEO                    | Yes                              | Yes                               |
| Other employees        | No                               | No                                |

# 10. File storage and Files Repository

| **Accepted D-014:** Physical columns, constraints, company-wide V1 authorization (no per-file visibility scopes), UUID concurrency, Shared Audit / access-audit split, storage providers, allow-list, and migration `20260920151313_AddFilesRepository` are governed by [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md). Backend is **implemented**. Automated validation complete. Manual acceptance pending. |
|---|

## 10.1 stored_file_objects

Private object-storage metadata shared by Repository, Profiles (future photograph) and Chat. PostgreSQL does not store file bytes.

**Owner:** File Storage foundation

| **Column**               | **Meaning and rule**                                                |
|--------------------------|---------------------------------------------------------------------|
| id                       | Stored-object UUID.                                                 |
| blob_container, blob_key | Private internal storage coordinates; never exposed as public URLs. |
| content_type, size_bytes | Validated allow-listed media type and size (1..104857600).          |
| sha256_hash              | Integrity hash (64 lowercase hex); not exposed in ordinary APIs.    |
| scan_status              | Pending, Clean, Infected or Failed.                                 |
| scanned_at, created_at   | Scan completion and upload times.                                   |

Only Clean objects may become downloadable. V1 downloads stream through the authorized backend; public blob URLs and SAS URLs are not used in V1.

## 10.2 repository_files

Logical company-wide repository file. Ownership remains with the original uploader.

**Owner:** Files Repository

| **Column**                           | **Meaning and rule**                                      |
|--------------------------------------|-----------------------------------------------------------|
| id                                   | Repository-file UUID.                                     |
| display_name, description            | User-facing metadata.                                     |
| owner_employee_id                    | Original uploader; never silently changed by replacement. |
| current_version_id                   | Current repository_file_versions row (same logical file). |
| created_at, updated_at               | UTC record timestamps.                                    |
| archived_at, archived_by_employee_id | Archive attribution (paired).                             |
| row_version                          | UUID optimistic-concurrency token.                        |

V1 has **no** per-file visibility scope or visibility-department columns. Future scoped visibility requires a separately approved additive migration.

## 10.3 repository_file_versions

Immutable version history. Replacement creates a new stored object and a new version row.

**Owner:** Files Repository

| **Column**                           | **Meaning and rule**                              |
|--------------------------------------|---------------------------------------------------|
| id                                   | Version UUID.                                     |
| repository_file_id                   | Logical parent.                                   |
| version_number                       | Sequential number unique within the logical file. |
| stored_file_object_id                | Immutable stored-object reference (1:1).          |
| original_file_name                   | Original uploaded name (metadata only).           |
| uploaded_by_employee_id, uploaded_at | Version attribution.                              |

## 10.4 repository_file_access_audit_events

Append-only download audit without file bytes, URLs, storage keys, filenames, or hashes.

**Owner:** Files Repository

| **Column**                                     | **Meaning and rule**                     |
|------------------------------------------------|------------------------------------------|
| id                                             | Audit UUID.                              |
| repository_file_id, repository_file_version_id | Requested logical file and version.      |
| actor_employee_id                              | Requester.                               |
| outcome                                        | Succeeded, Denied, NotClean or NotFound. |
| correlation_id, accessed_at                    | Request identifier and UTC access time.  |

## 10.5 Repository authorization

- Every active employee may upload, list, view, and download clean non-archived repository files company-wide.

- Only the original uploader and CEO may rename, replace, archive or restore a repository file.

- Global administrators receive no extra file-management authority unless they are the uploader or CEO.

- Every active employee may view immutable version history for active files; archived direct access follows uploader/CEO rules in D-014.

- Chat attachments and profile photographs reuse stored_file_objects but are not automatically Repository files.

# 11. CEO-only Employment Portal

| **Accepted D-015:** Exact authorization/disclosure, audit, concurrency/idempotency, lifecycle, reactivation, CEO handover, Organization-owned committee contract, twelve-value `operation_type` catalog, migration `20260921153136_ExpandEmploymentPortalOperations`, and `/api/v1/employment` are governed by [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md). Where this section conflicts with D-015, **D-015 wins**. Backend is **implemented**. Physical workforce tables remain the shared foundation tables; do not recreate them. |
|---|

## 11.1 employee_status_history

Append-only onboarding, activation, deactivation and reactivation history.

**Owner:** Employment Portal

| **Column**                         | **Meaning and rule**              |
|------------------------------------|-----------------------------------|
| id, employee_id                    | History UUID and target employee. |
| previous_status, new_status        | Lifecycle transition. Initial hire uses `PendingOnboarding → PendingOnboarding` because null `previous_status` is forbidden. |
| reason                             | Required for deactivation.        |
| changed_by_employee_id, changed_at | Required CEO actor and UTC time.  |
| operation_id                       | Idempotency identifier for status-changing mutations. |

## 11.2 employment_change_sets

Atomic audit envelope for related hiring, promotion, transfer, role, committee, correction and handover changes.

**Owner:** Employment Portal

| **Column**                      | **Meaning and rule**                                                                      |
|---------------------------------|-------------------------------------------------------------------------------------------|
| id                              | Change-set UUID.                                                                          |
| target_employee_id              | Employee being changed.                                                                   |
| operation_type                  | Exactly: Hire, Activate, Deactivate, Reactivate, Promote, Transfer, RevokeDepartment, AssignRole, RevokeRole, CommitteeChange, UpdateEmployee, CeoHandover (twelve values; planned migration 9 expands the foundation CHECK). |
| performed_by_employee_id        | Required CEO actor.                                                                       |
| reason                          | Business reason.                                                                          |
| before_snapshot, after_snapshot | Server-generated, allowlisted employment values for audit; no caller-supplied JSON or authentication secrets. |
| correlation_id, performed_at    | Request identifier and UTC time.                                                          |

## 11.3 Locked employment behavior

- A new employee begins in PendingOnboarding and cannot access the system until identity linking is complete and the CEO activates the record. Employment Portal V1 exposes no identity-link mutation endpoints; Authentication owns link writes; Portal only verifies active-link existence for activate/reactivate/handover.

- Promotions, transfers, role changes and committee changes preserve dated history. Reactivation creates new job/department/role rows and never reopens ended rows; committee membership is not auto-restored.

- Normal Profiles endpoints do not expose sensitive employment or role history. Portal V1 may PATCH `displayName` / `workEmail` only (`UpdateEmployee`); employee number is immutable after hire.

- Role and committee changes are separate authoritative writes that the CEO interface may submit together in one transaction. Committee membership writes go through the Organization-owned application contract; Shared Organization remains sole write owner of `organizational_group_memberships`.

- Normal committee composition includes the active Heads and designated active global administrators, while explicit membership and temporary vacancies are permitted.

- Deactivation ends active job, role, department and committee memberships but preserves every historical reference. The active CEO cannot be deactivated; handover must occur first.

| **CEO bootstrap and succession:** The first CEO is established through a reviewed seed or migration (D-011 bootstrap remains separate from Portal HTTP). A later handover atomically ends the outgoing CEO assignment, creates the incoming assignment, applies the outgoing CEO’s explicit post-handover facets, and records one `CeoHandover` employment change set while maintaining exactly one active CEO at commit. |
|---|

# 12. Chat System

| **Explicit privacy exception:** The CEO does not automatically receive access to employee private conversations. Chat content, attachments, identifiers, search results and unread counts require explicit active membership. |
|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

## 12.1 chat_conversations

Private direct and custom group conversation root for version one.

**Owner:** Chat

| **Column**                                          | **Meaning and rule**                             |
|-----------------------------------------------------|--------------------------------------------------|
| id                                                  | Conversation UUID.                               |
| conversation_type                                   | Direct or Group.                                 |
| title                                               | Required for Group; null for Direct.             |
| created_by_employee_id                              | Conversation creator.                            |
| direct_first_employee_id, direct_second_employee_id | Canonical ordered pair required only for Direct. |
| created_at, archived_at                             | Creation and optional archive time.              |
| row_version                                         | Optimistic-concurrency token.                    |

A unique canonical participant pair permits only one Direct conversation for the same two employees. Direct membership is immutable.

## 12.2 chat_conversation_members

Explicit membership and sequence visibility. External identity identifiers are not duplicated here.

**Owner:** Chat

| **Column**                   | **Meaning and rule**                            |
|------------------------------|-------------------------------------------------|
| id                           | Membership UUID.                                |
| conversation_id, employee_id | Conversation and local employee.                |
| member_role                  | Owner, Administrator or Member.                 |
| added_by_employee_id         | Actor who added the member.                     |
| joined_at, left_at           | Membership period.                              |
| visible_from_sequence        | First message sequence readable by this member. |
| last_read_sequence           | Monotonic read cursor used for unread counts.   |
| created_at                   | UTC insertion time.                             |

A newly added group member sees messages from the joining point forward. A removed member immediately loses all conversation and attachment access, including earlier history.

## 12.3 chat_messages

Ordered current message state with idempotent client submission.

**Owner:** Chat

| **Column**                        | **Meaning and rule**                                                                                 |
|-----------------------------------|------------------------------------------------------------------------------------------------------|
| id                                | Message UUID.                                                                                        |
| conversation_id, sequence         | Parent and monotonic conversation order.                                                             |
| sender_employee_id                | Local employee FK.                                                                                   |
| sender_display_name_snapshot      | Historical presentation snapshot, not authority.                                                     |
| client_message_id                 | Sender-supplied idempotency identifier.                                                              |
| body                              | Normalized current text, maximum 4,000 characters; nullable for attachment-only or removed messages. |
| created_at, edited_at, deleted_at | Message lifecycle timestamps.                                                                        |
| row_version                       | Optimistic-concurrency token.                                                                        |

## 12.4 chat_message_events and chat_attachments

Metadata-only message audit and private clean attachments.

**Owner:** Chat

| **Column**          | **Meaning and rule**                                                                                               |
|---------------------|--------------------------------------------------------------------------------------------------------------------|
| chat_message_events | id, message_id, Created/Edited/Removed operation, actor, time, correlation and versions; no previous body content. |
| chat_attachments    | id, message_id, stored_file_object_id, original_file_name and created_at.                                          |

## 12.5 Locked Chat behavior

The employee-level desktop-notification opt-in is stored in Chat-owned `chat_notification_preferences` as specified by [D-044](decisions/D-044-CHAT-NOTIFICATION-PREFERENCES.md). A missing row means disabled; per-conversation mute remains separate.

- All active employees may create Direct and custom Group conversations.

- The Group creator becomes Owner; Owners may appoint Administrators.

- Ownership must be transferred before the final owner leaves or is removed.

- Owners and Administrators may add or remove members; removed members lose access immediately.

- Only the sender may edit within 15 minutes or remove a message from normal display.

- Removal leaves a tombstone; previous message content is not retained in ordinary audit tables.

- Automatic General, Department and Administration Committee rooms are deferred from version one.

- Chat tables reference employee_id; provider subjects remain isolated in employee_identity_links.

# 13. Cross-module relationships

| **Source**              | **Relationship** | **Target / invariant**                              |
|-------------------------|------------------|-----------------------------------------------------|
| employee_profiles       | 1:1              | employees; profile cannot exist without employee    |
| employee_profile_skills | many:1           | employee_profiles / employees; **deferred from V1 by D-008 (Accepted / owner-ratified)** |
| shared_audit_events     | many:1 actor     | employees via `actor_employee_id`; opaque `resource_id` has no target FK; physical model owner-ratified (design) and implemented |
| calendar_entries        | many:1           | creator employee; conditional department            |
| calendar participants   | many:many        | calendar entries and employees                      |
| meeting_details         | 1:1              | eligible meeting-type calendar entry; no EventDate or Project |
| meeting_action_items    | 0..1 link        | tasks; link is optional and explicit                |
| task_assignments        | many:1           | task and employee; department snapshot retained     |
| vendor child rows       | many:1           | vendors                                             |
| repository versions     | many:1           | repository file and stored file object              |
| profile photo           | 0..1 link        | clean stored file object; not repository visibility; **deferred from V1 by D-008 (Accepted / owner-ratified)** |
| chat membership         | many:many        | conversation and employee                           |
| chat attachment         | many:1           | message and clean stored file object                |

## 13.1 Authorization evaluation order

- Resolve the authenticated external subject to one active local employee.

- Load active role assignments, active department membership and active organizational-group memberships.

- Load the target resource and its stored scope context from PostgreSQL.

- Apply the feature-specific policy, including creator, assignee, department, committee or membership rules.

- Apply the CEO global override unless the target is private Chat content.

- Record sensitive outcomes in the appropriate audit mechanism.

# 14. Database constraints and indexing baseline

## 14.1 Required constraint patterns

- Partial unique indexes for one active job assignment, department membership and non-overlapping active membership where applicable.

- One active CEO and normally one active Head per department.

- Conditional CHECK constraints for calendar type, date representation, location data and client snapshots. Project checks require exactly one `Department` or `CompanyWide` scope, require exactly one department only for Department scope, forbid a department for CompanyWide scope, require date-only start/deadline values with `end_date >= start_date`, and forbid timed/time-zone values.

- Unique task assignment operation IDs and version_after = version_before + 1.

- Unique repository version numbers per logical file.

- Unique canonical Direct conversation pair and unique per-conversation message sequence.

- Unique message idempotency tuple using conversation, sender and client_message_id.

- RESTRICT/NO ACTION delete behavior for business, employment, audit and message history.

## 14.2 Initial query-index candidates

- Active employees by work_email and external identity subject.

- Active role, department and organizational-group assignments by employee.

- Visible calendar entries by date range, type, Project scope, status and department.

- Meeting Details by parent calendar entry.

- Tasks by assignee, department snapshot, deadline and assignment status.

- Vendors by status, category and normalized display name.

- Repository files by active/archive state and owner; versions by file/version number.

- Chat messages by conversation and descending sequence; memberships by employee and active state.

The implemented shared-foundation indexes are named in `DATABASE_CONSTRAINTS_AND_INDEXES.md` and validated in PostgreSQL integration tests. Future feature indexes must be validated against actual query plans; public-integrated indexes also require reconciled public-site evidence before migration approval.

# 15. Deferred reconciliation and next checkpoint

## 15.1 Public-site reconciliation

Checkpoint 3B/3C.6 remains open. An exported public-backend snapshot has been obtained and its solution, `PublicWebsiteDbContext`, EF Core migrations, model snapshot and module sources are available for reconciliation. The internal migration stream must not recreate public tables or introduce duplicate department, service, career, submission, attachment, content or outbox roots.

- Record the exported public-backend snapshot version or exact Git commit used for reconciliation.

- Inventory exact existing table, column, constraint, index and migration names.

- Map public Careers, Services, content and submissions to the internal management modules.

- Confirm whether internal `stored_file_objects` (File Storage foundation per [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md)) can be shared or needs adapters to existing public attachment tables.

- Record every preserved table owner and migration boundary.

## 15.2 Next checkpoint: public integration and feature physical models

D-007 and the foundation documents ratify the dedicated internal database, central `DbContext`/migration stream and the 11 shared physical tables. The team must still complete public reconciliation before public-integrated work and must ratify each later feature's physical fields, constraints, indexes, sole owners and migration ordering before implementation.

| **Implementation gate:** Do not generate or apply a later EF Core migration from this logical document alone. Dedicated-internal changes require focused physical ratification; public-overlapping changes additionally require completed public reconciliation. |
|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

## 15.3 Team approval record

| **Representative**    | **Name** | **Decision**               | **Date** |
|-----------------------|----------|----------------------------|----------|
| CEO                   |          | Approve / changes required |          |
| IT Head               |          | Approve / changes required |          |
| Marketing Head        |          | Approve / changes required |          |
| Events Head           |          | Approve / changes required |          |
| Global Administration |          | Approve / changes required |          |
