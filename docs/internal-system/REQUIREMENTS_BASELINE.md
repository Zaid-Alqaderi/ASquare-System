---
title: A Square Internal System Requirements Baseline
version: 1.4
status: locked
last_updated: 2026-09-20
authority: product-owner-approved requirements baseline
---

# 1. Purpose and approval status

This document consolidates the functional behavior and authorization decisions approved for the A Square internal company-management system. It is the normative product requirements baseline for database design and ASP.NET Core module implementation.

| **Authority of this document:** When earlier discussion notes conflict with this baseline, this baseline governs unless the team records and approves a later change. |
|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------|

## Scope

- The company has three departments: IT Solutions, Marketing and Events.

- The system covers thirteen functional areas, from public-site administration to internal chat.

- Authentication and the Cloudflare Access boundary are implemented by another team member; this document defines the backend identity handoff and authorization behavior that ASP.NET Core must enforce.

- The shared PostgreSQL foundation has been ratified and implemented. Shared Audit, Profiles V1, Calendar, Meeting Details, and Vendor Directory backends are implemented. Vendor Directory physical model and behavior are **Accepted / owner-ratified** in [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md); migration `20260918202831_AddVendorDirectory` is generated. Task Management physical model and behavior are **Accepted / owner-ratified** in [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260920005925_AddTaskManagement`). Files Repository physical model and behavior are **Accepted / owner-ratified** in [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260920151313_AddFilesRepository`; automated validation complete; manual acceptance pending; inventory **8 / 8 / 1 / 1 / 1**). Employment Portal physical model and behavior are **Accepted / owner-ratified** in [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; migration `20260921153136_ExpandEmploymentPortalOperations`; automated validation complete; manual acceptance pending). Recurrence remains deferred. Other later feature physical models still require focused approval before implementation or migration.

## Current implementation context

- The combined `a2mbyd/ASquare-System` repository contains the Next.js frontend under `frontend/` and the shared ASP.NET Core foundation under the root solution, `src/`, and `tests/` structure.

- The root `features/` directory contains coordination documentation only. Shared Audit + Profiles V1 + Calendar + Meeting Details + Vendor Directory backends and Careers create-and-publish management are **implemented**. Careers management is governed by Accepted D-046 (permission-only migration `20261002020128_AddCareersManagementPermission`). Vendor Directory is governed by Accepted D-012; approved post-migration inventory is **6 / 6 / 1 / 1 / 1**. Task Management is governed by Accepted D-013 (backend **implemented**; migration `20260920005925_AddTaskManagement`). Files Repository is governed by Accepted D-014 (backend **implemented**; migration `20260920151313_AddFilesRepository`; automated validation complete; manual acceptance pending). Employment Portal is governed by Accepted D-015 (backend **implemented**; automated validation complete; manual acceptance pending). Other business features remain unimplemented unless explicitly updated.

- An exported snapshot of the public website backend has been inspected and includes `PublicWebsiteDbContext`, its EF Core migration history and the Departments, Services, Careers, Company Content, Portfolio and Submissions modules.

- Public-site schema reconciliation remains open. Existing public tables and migrations must be mapped and assigned ownership before the internal repository generates overlapping physical tables or migrations.

## Document map

| **Part**   | **Coverage**                                                    |
|------------|-----------------------------------------------------------------|
| Foundation | Organization model, system-wide rules and authorization summary |
| Wave 2     | Website content, careers, services and public submissions       |
| Wave 3     | Calendar, Meeting Details and Employee Profiles                 |
| Wave 4     | Tasks, Vendors, Files, Employment, Chat and next checkpoint     |

# 2. Organizational and authorization model

Authorization distinguishes security roles from organizational-group membership. The five members of the Administration Committee do not all receive the same security role.

| **Person type**      | **Security role assignments** | **Committee membership** | **Department scope**   |
|----------------------|-------------------------------|--------------------------|------------------------|
| Regular employee     | Employee                      | No                       | Their department       |
| Department Head      | Employee + HeadOfDepartment   | Yes                      | Their department       |
| Global administrator | Employee + Administration     | Yes                      | Global / no department |
| CEO                  | CEO                           | Not required             | Global                 |

## Administration Committee

The Administration Committee has explicit membership and normally includes the department Heads and designated global administrators. Committee membership grants only the permissions explicitly assigned to the committee, such as global submission visibility and client-meeting access. Administration role assignment alone never implies committee membership.

## Role assignment rules

- HeadOfDepartment assignments are department-scoped.

- Administration assignments are global, require no department, and have no fixed holder-count limit.

- CEO is a global role and only one active CEO assignment is allowed.

- Normally, only one active Head assignment is allowed per department.

- Roles are capability labels, not numeric authority levels.

| **CEO authority:** The CEO has the highest business authority and receives the global authorization override, except for the explicit private-chat boundary. Authentication, validation, concurrency and auditing always remain mandatory. |
|--------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

# 3. System-wide requirements

*Approved Requirements Wave 1*

## 3.1 Active employees only

Only active employees may use the internal system. Deactivation immediately prevents access while preserving historical records.

## 3.2 No normal permanent deletion

Business records are archived, cancelled or deactivated. Hard deletion is limited to legally required removal or specifically authorized maintenance.

## 3.3 Historical attribution

Employee records are deactivated rather than deleted so created-by, assigned-to, message and meeting history remains attributable.

## 3.4 CEO authority

The CEO may perform every business operation unless an explicit requirement states otherwise. Authentication, validation, concurrency and auditing cannot be bypassed.

## 3.5 Update and archive defaults

A user authorized to create a record may normally update or archive it within the same scope. Feature-specific rules may narrow this default.

## 3.6 Restore defaults

A user authorized to archive a record may restore it within the same scope; the CEO may restore any eligible record.

## 3.7 Auditing

Sensitive create, update, archive, restore, approval, status, role, download and employment actions record the actor, timestamp, target and relevant before/after values.

## 3.8 UTC storage

All timestamps are stored in UTC. Timed Calendar entries retain their applicable IANA time-zone identifier, while all-day entries (including Projects) use date-only intent and store `time_zone_id = NULL` per D-009 decision G.

## 3.9 Optimistic concurrency

Editable records use a concurrency token to prevent silent overwrites.

## 3.10 Archive behavior

Archived records disappear from normal active lists but remain available through an authorized archive filter.

## 3.11 Database-derived scope

Authorization uses active database role assignments and the resource's stored department_id. Client-supplied scope is never trusted by itself.

## 3.12 Committee separation

Administration Committee membership is distinct from the global Administration security role.

# 4. Authorization summary

The following matrix is the quick meeting reference. Detailed behavior and exceptions appear in later sections.

| **Feature**         | **Visibility**                                     | **Create / manage**                           | **Status / approval**       |
|---------------------|----------------------------------------------------|-----------------------------------------------|-----------------------------|
| Website content     | Public when published                              | CEO + global administrators                   | Same managers               |
| Careers             | Published careers: public                          | CEO; global Administration; Head for own department; `Careers.ManageAll` permission holder ([D-046](decisions/D-046-CAREERS-MANAGEMENT-AND-COMMITTEE-PERMISSION.md), [D-049](decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md)) | Same managers               |
| Career submissions  | CEO + global Administration + all active committee members | Public applicant creates                | CEO + global Administration |
| Services            | Published services: public                         | CEO; Head for own department                  | Same managers               |
| Service requests    | CEO + global Administration + all active committee members | Public client creates                   | CEO + global Administration |
| Department meetings | All active employees                               | CEO; global Administration; matching Head     | Same scope within rules     |
| Event dates         | All active employees                               | CEO; global Administration; Events Head       | Same managers               |
| Project entries     | Department: current department members, active global `Administration` role holders and CEO; CompanyWide: all active employees | CEO and active global `Administration` role holders for either scope; matching Head for own Department scope | Same scope as create; cancellation preserves history |
| Client meetings     | CEO + global Administration + active committee members + active internal participants | Committee/Admin/CEO create; participant is view-only | CEO; global Administration; or creator while still an active committee member |
| On-site meetings    | All active employees                               | CEO + global Administration                   | Same managers               |
| Meeting Details     | Inherited from parent calendar entry               | Parent-specific manager                       | Parent-specific manager     |
| Profiles            | All active employees: directory fields             | Self-service fields; CEO all (V1 bio/phone scope: D-008 Accepted / owner-ratified) | Employment fields: CEO only |
| Tasks               | Assignee (incl. historical); Head by snapshot or personal assignment; global Admin/CEO all | CEO/global Admin globally; Head when every assignment snapshot in scope | Assignee accepts/progresses; cancel creator/CEO; archive/restore per D-013 |
| Vendors             | Events employees + committee + global Administration + CEO | Events Head + global Administration + CEO | Same managers               |
| Files               | All active employees (company-wide V1; no per-file scopes) | All upload; uploader/CEO manage | Soft archive per D-014 |
| Employment Portal   | Active CEO only                                    | Active CEO only                               | Active CEO only; generic 403 + Shared Audit denial for active non-CEO per D-015 |
| API Ecosystem       | Active CEO only                                    | Active CEO only                               | Active CEO only; authority is not grantable ([D-045](decisions/D-045-API-ECOSYSTEM-CEO-ONLY.md)) |
| Chat                | Conversation members only                          | Active employees                              | Sender/member rules         |

# 5. Public content, careers, services and submissions

*Approved Requirements Wave 2*

## 5.1 Website content

- CEO and active global administrators may edit existing public content and create new content items supported by the website.

- They may publish, unpublish, archive and restore content.

- Department Heads cannot change website content.

- Every change is audited and editable records use optimistic concurrency.

- Permanent deletion is unavailable through normal operations.

## 5.2 Career lifecycle

| **Lifecycle:** Draft -\> Published -\> Closed -\> Archived |
|------------------------------------------------------------|

- A Head may create and manage careers only for their department.

- The CEO may create and manage careers for every department.

- Active global administrators may create and manage careers for every department by default. Other active employees may receive the additive `Careers.ManageAll` permission through the committee permission system (D-042, D-046, and D-049).

- Only published careers accepting applications appear publicly.

- Closed careers remain internally visible but reject new applications.

- Archiving a career preserves all existing applications.

## 5.3 Service lifecycle

| **Lifecycle:** Draft -\> Published -\> Archived |
|-------------------------------------------------|

- A Head may create and manage services only for their department.

- The CEO may create and manage services for every department.

- Global administrators cannot create or manage services by role alone.

- Only published services appear on the public website.

- Archiving a service preserves all existing service requests.

## 5.4 Public submission behavior

- A public visitor may submit only to a published/open career or a published service.

- Public visitors cannot list or view other submissions.

- A successful submission cannot normally be edited by the visitor.

- Duplicate retries must not create duplicate submissions.

- Submissions are not normally hard-deleted.

- Closing or archiving the related career/service does not remove historical submissions.

## 5.5 Internal visibility and processing

| **Actor**                           | **View submissions** | **Change status** | **Add processing note** |
|-------------------------------------|----------------------|-------------------|-------------------------|
| Regular employee                    | No                   | No                | No                      |
| Any Administration Committee member | All departments      | No                | No                      |
| CEO                                 | All departments      | Yes               | Yes                     |

Only the CEO may approve, reject, progress, assign or otherwise modify a career application or service request. Each status transition records the previous status, new status, CEO reviewer, timestamp and optional internal note.

## 5.6 Assignment and notification

- Reviewer assignment is optional for the first release; status history and reviewer identity are mandatory.

- Status changes do not automatically email the applicant or client unless the CEO explicitly selects a notification action.

- Notifications use an outbox so a temporary email-provider failure cannot lose the requested message.

- Notification history is retained for auditing.

# 6. Calendar

*Approved Requirements Wave 3*

| **Physical ratification gate:** Calendar physical model and V1 behavior clarifications (including D-009 decision A for ClientMeeting manage/view after committee-membership loss, and D-009 decision G that all-day entries (including Projects) store `time_zone_id = NULL`) are **Accepted / owner-ratified** in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md). Calendar backend is **implemented**. Meeting Details backend is **implemented** under Accepted D-010 (migration `20260910165614_AddMeetingDetails`); recurrence remains deferred. | |
|---|---|

## 6.1 Calendar entry model

The calendar uses one shared foundation with five entry types: DepartmentMeeting, EventDate, Project, ClientMeeting and OnSiteMeeting.

- Required information includes title, description, type, location or online link where applicable, applicable department where required by type, organizer/creator, timestamps, cancellation/archive information and concurrency token. Timed entries require start/end UTC instants and the applicable IANA time-zone identifier; all-day entries (including non-Project all-day entries) use inclusive start/end dates and store `time_zone_id = NULL`; Project entries are date-only and store `time_zone_id = NULL` (D-009 decision G).

- A Project entry is only a Calendar date range, not a separate project-management feature or authoritative project-management record. It remains owned by Calendar and is represented through `calendar_entries`; no `projects` table is created.

- Do not add project status, budgets, members, files, tasks, progress tracking or other project-management behavior. A Project uses only the ordinary Calendar entry lifecycle; it has no project-specific lifecycle.

- A Project has exactly one scope: `Department` or `CompanyWide`. A Department Project belongs to exactly one department and requires one `department_id`. A CompanyWide Project applies to the whole company and requires `department_id` to be null. Multiple departments and a project-to-departments association are prohibited.

- Project values are date-only. `start_date` is the first calendar day and `end_date` is the inclusive deadline/final calendar day. `end_date` must equal or follow `start_date`; equality represents a one-day Project. No time-of-day, timestamp or time-zone conversion applies, and a future PostgreSQL mapping uses `date`, not `timestamptz`.

- For example, `start_date = 2026-09-10` and `end_date = 2026-09-20` occupies September 10 through September 20 inclusive, without start or deadline times.

- Calendar visibility is evaluated per entry type before filters are applied.

- The All filter means all entries visible to the authenticated employee; it must never reveal hidden client meetings.

## 6.2 Type-specific authority

| **Entry type**     | **Who may create**         | **Who may view**           | **Who may modify / archive**                        |
|--------------------|----------------------------|----------------------------|-----------------------------------------------------|
| Department meeting | Matching Head; global Administration; CEO | All active employees | Creating Head within scope; global Administration; CEO |
| Event date         | Events Head; global Administration; CEO | All active employees | Events Head; global Administration; CEO |
| Project            | Matching Head for own Department scope; active global `Administration` role holders and CEO for either scope | Department: CEO, active global `Administration` role holders and active employees currently in that department; CompanyWide: every active employee | Matching Head for own Department scope; active global `Administration` role holders and CEO for either scope |
| Client meeting     | All committee members; global Administration; CEO | All committee members; global Administration; CEO | Global Administration; CEO; or creator while an active committee member |
| On-site meeting    | Global Administration; CEO | All active employees       | Global Administration; CEO                          |

For Project entries, manage means create, edit, reschedule and cancel. Cancellation preserves the entry historically; ordinary hard deletion is unavailable. A Head cannot manage CompanyWide Projects. Employee alone cannot manage Projects. Global administrator authority comes from an active global `Administration` role assignment, never from Administration Committee membership.

A Department Project is not visible to employees or Heads from another department merely because they are employees, Heads or committee members. Visibility uses current active department membership; historical membership grants no current access. Inactive and former employees cannot view either scope through normal Calendar access.

## 6.3 Filtering and recurrence

- Supported filters include all visible entries, department meetings by department, event dates, a `Projects` filter, client meetings, on-site meetings, date range, upcoming/past and active/cancelled/archived where authorized. `All` and `Projects` include all and only Project entries visible to the current employee under the scope rules.

- The first release supports individual entries only. Recurring-meeting rules are deferred.

## 6.4 Participants

- Entries may contain explicitly selected participants. Department meetings target their department automatically while allowing additional employees.

- On-site meetings target all active employees. Client meetings record internal participants and optional external client names; external clients are not employees.

# 7. Meeting Details

*Approved Requirements Wave 3*

## 7.1 Eligibility and visibility

- Meeting Details may be attached to DepartmentMeeting, ClientMeeting and OnSiteMeeting entries.

- EventDate and Project do not receive Meeting Details because neither represents a completed meeting.

- Visibility always inherits the parent calendar entry's authorization.

- A hidden client meeting can never be discovered through Meeting Details, searches, counts or identifiers.

## 7.2 Management authority

| **Parent entry**   | **Who may manage Meeting Details** | **Who may view**                          |
|--------------------|------------------------------------|-------------------------------------------|
| Department meeting | Corresponding Head, global Administration and CEO | Anyone allowed to view the meeting |
| Client meeting     | Global Administration; CEO; or meeting creator while still an active Administration Committee member | Anyone allowed to view the client meeting |
| On-site meeting    | Global Administration and CEO      | All active employees                      |

| **Accepted D-010 as amended by D-048 and D-049:** DepartmentMeeting details manage is CEO, active global Administration, or any current active Head of the parent entry's department. Active internal ClientMeeting participants inherit read visibility but no manage authority. Action-item ownership grants no visibility. See [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md), [D-048](decisions/D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md), and [D-049](decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md). |
|---|

## 7.3 Information captured

- Meeting-date reference

- Summary and discussion points

- Decisions made

- Action items

- Additional notes

- Recorded-by employee and recorded/updated timestamps

- Concurrency token

Each eligible meeting-type calendar entry has one main Meeting Details record. Discussion points, decisions and action items may become structured child records during database design when that improves querying and task integration.

| **Accepted D-010:** Meeting-date/title/schedule and other Calendar fields are **composed** through the Calendar parent-access contract (`ICalendarMeetingDetailsParentAccess` in Calendar.Application; central Persistence implements it), not stored on Meeting Details. Structured children are the V1 physical model (`meeting_discussion_points`, `meeting_decisions`, `meeting_action_items`) with soft-removal history. Action-item due field is date-only `due_date` (not `due_at`); V1 has no `linked_task_id`. `recorded_by_employee_id` is set once from the authenticated POST actor and is immutable thereafter. Lifecycle, API, audit (`outcome` Succeeded/Denied), locking, and validation are governed by [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md). Meeting Details backend is **implemented** (migration `20260910165614_AddMeetingDetails`). **Revision-history limitation (MD-16):** updating summary/notes overwrites live values; Shared Audit does not store raw text; V1 cannot reconstruct earlier summary/note versions. |
|---|

# 8. Employee Profiles

*Approved Requirements Wave 3*

| **V1 delivery scope ([D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md), Accepted / owner-ratified):** Profiles V1 stores and ships only professional biography and work phone. Photograph and skills remain **approved product requirements** below, **deferred** by D-008 (not cancelled). Photograph restoration depends on the private file-storage foundation; skills later use normalized `employee_profile_skills` rows via additive migrations. D-008 does not change CEO or self-edit authority. Shared Audit and `employee_profiles` physical models are **owner-ratified (design)** and **implemented** (V1 bio/phone backend). Do **not** implement photograph or skills in Profiles V1. |
|---|

## 8.1 Directory visibility

All active employees may view the following internal-directory fields for other active employees:

- Display name

- Profile photograph *(approved product requirement; deferred from Profiles V1 by [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) — Accepted / owner-ratified)*

- Job title

- Department

- Work email

- Work phone

- Professional biography

- Skills *(approved product requirement; deferred from Profiles V1 by D-008 — Accepted / owner-ratified)*

Profiles V1 directory responses expose the non-deferred directory fields (and omit `employee_number`, roles, committee membership, identity subjects and employment history). Photograph and skills are restored only after later additive migrations.

## 8.2 Self-service editing

| **Employee may edit own** | **Employee may not edit**       |
|---------------------------|---------------------------------|
| Profile photograph *(approved requirement; deferred from Profiles V1 by D-008 — Accepted / owner-ratified)* | Legal/display name              |
| Work phone                | Work email                      |
| Professional biography    | Department or role              |
| Skills *(approved requirement; deferred from Profiles V1 by D-008 — Accepted / owner-ratified)* | Job title or employment status  |
|                           | Hiring or promotion information |

Authoritative employment fields are controlled through the CEO-only Employment Portal under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend implemented; automated validation complete; manual acceptance pending). The CEO may edit any profile under the global authority rule. Profiles V1 editing is limited to biography and work phone; CEO and self-edit authority for Profiles-owned fields remain unchanged. Do **not** implement photograph or skills in Profiles V1.

## 8.3 Lifecycle

- A profile is created when the CEO adds the employee.

- A profile cannot exist without an employee.

- Deactivating an employee hides the profile from the active directory.

- Historical references remain preserved and profiles are not independently hard-deleted.

- The Profiles V1 physical model (**owner-ratified (design)** and **implemented**) provisions one `employee_profiles` row per employee (migration backfill for existing employees; future creates use a Profiles-owned same-transaction contract). Employment Portal never writes `employee_profiles` directly.

## 8.4 Profiles V1 API and audit (design ratified; implemented)

Ratified V1 HTTP surface (**design ratified; implemented** under `/api/v1/profiles`):

- `GET /api/v1/profiles`, `GET /api/v1/profiles/me`, `GET /api/v1/profiles/{employeeId}`
- `PATCH /api/v1/profiles/me` (self) and `PATCH /api/v1/profiles/{employeeId}` (CEO only; authorize before target load)
- PATCH property categories: editable = `professionalBiography`, `workPhone`; required concurrency = `rowVersion` (not editable); all other members unknown/forbidden
- Syntactically valid `rowVersion` = present, non-null, well-formed UUID, not the empty UUID. Matching the current stored token is **not** request-shape validation.
- Syntactically valid PATCH body requires a syntactically valid `rowVersion` **and** at least one editable property. `{ "rowVersion": "..." }` alone, `{}`, and bodies with neither editable field → 400. Missing/null/malformed/empty UUID `rowVersion` → 400. Unknown members → 400 (strict allowlist)
- Employment-owned / authoritative directory properties (including `employeeId`, `employeeNumber`, `displayName`, `workEmail`, `department`, `departmentId`, `jobTitle`, `employmentStatus`, `roles`, identity information) submitted to either PATCH → **400** and are **never ignored**
- Locked processing order: authenticate and resolve active employee → endpoint authorization → non-CEO cross-edit **403** before target load → request-shape / `rowVersion` syntax validation (**400**) → load active target (**404** if missing/inactive) → concurrency compare (well-formed nonempty but stale `rowVersion` → **409**, never malformed/invalid syntax) → normalize editable values (unchanged → **200** no-op, no mutation/audit) → otherwise atomic mutation + audit
- Explicit null clears an editable field; omitted editable fields unchanged; no-op only when an editable property was present and normalized values equal stored → 200 with unchanged `rowVersion` and no success audit
- List: no `rowVersion`; `page` default 1; `pageSize` default 25 max 100; `search` uses canonical edge-trim (U+0020/0009/000A/000D); empty after trim → no filter; nonempty max 100 Unicode scalars; other Unicode whitespace preserved; escape `%`/`_`/escape char with explicit SQL `ESCAPE`; parameterized only; optional `departmentId`; sort display name then employee id
- Status distinctions: syntactic request validity → **400**; unauthenticated → **401**; authenticated unlinked/inactive caller → **403**; non-CEO cross-edit → **403** before target loading; target availability → **404**; current-token mismatch → **409**

Sensitive Profiles mutations use Shared Audit (`shared_audit_events`) through a contract, not Employment-owned audit tables. Successful self-edit (`ProfileSelfUpdated`) and CEO-edit (`ProfileCeoUpdated`) mutations commit with their Succeeded audit row—and both Profiles-only before/after snapshots—in one transaction under a shared server-generated `correlation_id`. Forbidden non-CEO cross-edit (`ProfileUpdateDenied`) records Denied with opaque supplied UUID and null snapshots. Those snapshot presence rules are Profiles action-contract rules, not generic Shared Audit table invariants. Anonymous/unlinked/inactive callers are not Profiles-audited.

# 9. Task Management

*Approved Requirements Wave 4 - corrected visibility rule incorporated; physical/behavior packet **Accepted / owner-ratified** in [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md)*

## 9.1 Creation and assignment

- CEO and active global administrators may create tasks for any active employee, including an employee with no active department (nullable department snapshot per D-013).

- A Head may create tasks only for active employees currently in the Head's scoped department (employees without an active department cannot be Head-assigned).

- A task must have at least one assigned active employee.

- Tasks record required title, optional description, priority, deadline, IANA time-zone identifier, creator and assignees.

- Assignment and reassignment are audited through privacy-safe Shared Audit snapshots (no title, description, or rejection-reason text).

## 9.2 Workflow

| **Workflow:** Pending Acceptance -\> Accepted -\> In Progress -\> Completed; Pending Acceptance may also become Rejected, and active work may become Cancelled. |
|-----------------------------------------------------------------------------------------------------------------------------------------------------------------|

- Only the assigned employee may accept or reject the assignment.

- Rejection requires a reason and returns the assignment to its creator for reassignment or cancellation.

- The assignee may move an accepted assignment to InProgress and Completed.

- The assignee cannot change the deadline or reassign the task.

- The original creator or CEO may cancel the task. Creator cancel authority is action-specific even when ordinary list/GET visibility would hide the task.

- Archive is limited to Cancelled or fully Completed tasks; restore clears archive metadata without reopening. Exact transition, archive, withdraw-last, replace, and idempotency rules are governed by [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md).

## 9.3 Timeline result

| **Condition**                   | **System-calculated timeline status** |
|---------------------------------|---------------------------------------|
| Incomplete before deadline      | OnTrack                               |
| Incomplete after deadline       | Overdue                               |
| Completed on or before deadline | CompletedOnTime                       |
| Completed after deadline        | CompletedLate                         |

Workflow status and timeline status are separate. Users cannot manually select the timeline result. Past deadlines are allowed. `deadlineAt` is an offset-aware RFC 3339 instant normalized to UTC; `timeZoneId` is required IANA display/context metadata and does not shift the instant.

## 9.4 Task visibility - authoritative correction

| **Actor**            | **Tasks visible to the actor**                           |
|----------------------|----------------------------------------------------------|
| Active employee      | Tasks assigned to that employee (including historical assignment rows) |
| Department Head      | Tasks with a **non-null** assignment department snapshot in the Head's active Head scope, **or** tasks personally assigned to the Head (including historical). Null snapshots grant no department-based Head visibility. |
| Global administrator | All company tasks                                        |
| CEO                  | All company tasks                                        |

| **Correction:** The earlier proposal that every employee could view every company task is superseded. Regular employees see only their own assigned tasks. Head visibility uses **non-null** stored assignment department snapshots plus personal assignment history per [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md). Administration Committee membership alone grants no Task authority. |
|---|

## 9.5 Task-management authority

Users with task-creation authority may edit, reassign, archive and restore tasks within their permitted scope under the system-wide default rule as refined by D-013 (Head manage only when every assignment snapshot is inside the Head's active scope). Cancellation is narrower: only the original creator or CEO may cancel. Only the assignee may accept, reject or report progress.

| **Accepted D-013:** Per-ID access without visibility or action-specific cancel authority is an indistinguishable **404** with no denial audit. A visible unauthorized mutation is **403** plus a privacy-safe denial audit. Stale concurrency is **409** with no audit. List filters never expand visibility. Exact physical tables, UUID concurrency, list pagination, and Shared Audit codes are governed by [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md). Backend is **implemented** (migration `20260920005925_AddTaskManagement`). |
|---|

# 10. Vendor Directory and Files Repository

*Approved Requirements Wave 4*

## 10.1 Vendor Directory authority

- Events Head, active global Administration, and CEO may create, update, archive and restore vendors.

- Events employees, all active Administration Committee members, active global Administration, and CEO may view vendors.

- Active global administrators receive default view/open/manage authority. Non-Events Heads receive no Vendor Directory authority unless another independent grant applies.

| **Accepted D-012, amended by D-049:** View additionally has an explicit active Events-scoped `HeadOfDepartment` limb so manage remains usable even without a separate Events membership. Manage is CEO, active global Administration, or active Events-scoped Head; Events membership is not additionally required. Administration Committee authority still comes only from active organizational-group membership and grants view, while the independent global `Administration` role grants default view/open/manage authority. Unauthorized per-ID access is an indistinguishable 404; visible mutation denial is 403 plus audit. See [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md) and [D-049](decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md). |
|---|

- Other employees cannot view the directory.

- Vendor records are archived rather than permanently deleted.

## 10.2 Vendor information

Vendor records capture vendor name, category, services provided, contact person, phone, email, location/address, website or social links, internal notes, active/inactive status and creation/update attribution.

## 10.3 File Repository access

- Every active employee may upload, list, view metadata, view version history, and download clean non-archived repository files company-wide.

- V1 has **no** per-file visibility scopes, department filters, committee-only files, or CEO-only files. Future scoped visibility requires a separately approved additive migration.

- Only the original uploader and CEO may rename/update metadata, replace content, archive, or restore a file.

- Global Administration, Administration Committee membership, Head of Department, and department membership grant no additional Files Repository management authority.

- Other employees cannot modify or archive another employee's file.

- Archived files are hidden from the default list. With `includeArchived=true`, CEO may include every archived file; an ordinary active employee may include only archived files they originally uploaded. Direct metadata, versions, and download access to an archived file is limited to its original uploader or CEO.

- Deactivation immediately removes repository access.

| **Accepted D-014:** Company-wide V1 visibility; uploader/CEO manage; UUID concurrency; Shared Audit for mutations; module-owned download access audit; File Storage owns `stored_file_objects`; explicit 100 MiB allow-list; no public/SAS URLs; migration `20260920151313_AddFilesRepository` generated; backend **implemented**; automated validation complete; manual acceptance pending. See [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md). |
|---|

## 10.4 File storage and security

- File bytes are stored in private object storage (development local-filesystem adapter; production private Azure Blob with managed identity). PostgreSQL stores metadata, storage coordinates, uploader attribution, versions, scan state, and audit history. PostgreSQL does not store file bytes.

- Files remain private and are downloaded only through authorized backend streaming. V1 does not issue public blob URLs or SAS URLs.

- Uploads enforce the ratified extension/MIME allow-list and the 100 MiB size ceiling, compute SHA-256, and require a Clean scan result before a repository version becomes available.

- Replacing a file creates a new immutable version instead of destroying the prior version. Ownership never changes on replacement.

- Upload, replacement, metadata update, archive, and restore actions are audited through Shared Audit. Download outcomes are recorded in the Files Repository–owned access-audit table.

# 11. Employment Portal

*Approved Requirements Wave 4; physical/behavior packet **Accepted / owner-ratified** in [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (backend **implemented**; automated validation complete; manual acceptance pending)*

| **Accepted D-015:** Exact authorization/disclosure, audit boundaries, UUID concurrency and idempotency, create/onboarding, identity-link verify-only boundary, field corrections, lifecycle including reactivation, CEO handover, Organization-owned committee contract, twelve-value `operation_type` catalog, migration `20260921153136_ExpandEmploymentPortalOperations`, and `/api/v1/employment` route family are governed by [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md). Where this section conflicts with D-015, **D-015 wins**. Backend is **implemented**. No frontend in this integration. |
|---|

## 11.1 Authority and lifecycle

- Only an active CEO may access and use the Employment Portal. Active non-CEO callers receive a generic **403** with one privacy-safe Shared Audit denial and no employment change set. Anonymous/unresolved/inactive callers receive **401**.

- The CEO may add, activate, deactivate, reactivate, promote, transfer, revoke department, assign/revoke roles, correct display name/work email, assign/revoke Administration Committee membership through the Organization-owned contract, and perform atomic CEO handover.

- Removing an employee means deactivation, not deletion. Deactivation ends active job, department, role, and committee memberships while preserving history.

- Historical employee actions and authored records remain preserved.

- Only one active CEO and normally one active Head per department are allowed.

- Statuses remain `PendingOnboarding`, `Active`, and `Deactivated` only. No Suspended or Terminated status exists in V1.

## 11.2 Onboarding sequence

1.  CEO creates the employee record as `PendingOnboarding` (immutable employee number; display name; work email; hired-at; initial job title; initial roles; department where required; reason).

2.  Hire writes `PendingOnboarding → PendingOnboarding` status history (null previous status is forbidden), one `Hire` change set, and provisions an empty Profiles row in the same transaction.

3.  The Purelymail work email is recorded and normalized for uniqueness.

4.  The authentication owner provisions or connects the external login identity outside Employment Portal V1 HTTP. Portal exposes no identity-link mutation endpoints and only verifies active-link existence for activate/reactivate/handover prerequisites.

5.  The employee becomes active after required identity setup is complete and the CEO activates the record.

6.  All onboarding mutations are audited through Employment-owned change sets / status history; successful Portal mutations do not duplicate Shared Audit success rows.

The internal backend does not store employee passwords.

## 11.3 Promotions, transfers, corrections, and handover

- A promotion creates a new employment-history record and preserves the previous title, department and roles.

- Changing a Head ends the previous Head assignment before the new active assignment takes effect.

- A department transfer ends the old membership and creates a new membership.

- Historical tasks and meetings retain their original department context.

- V1 includes a strict PATCH for `displayName` and `workEmail` only (`UpdateEmployee`). Employee number is permanently immutable after hire.

- Reactivation requires an active identity link and fresh explicit job, department (per role rules), and role assignments; ended rows are never reopened; committee membership is not automatically restored.

- CEO handover is one atomic transaction that ends the outgoing CEO role, assigns the incoming CEO role, applies the outgoing CEO’s explicit post-handover facets, writes one `CeoHandover` change set, and maintains exactly one active CEO at commit.

# 12. Chat System

*Approved Requirements Wave 4*

## 12.1 Availability and membership

- All active employees may send direct messages to other active employees.

- All active employees may create group conversations.

- Only conversation members may view its messages.

- Deactivation prevents new chat activity but preserves history.

- Group administrators may add or remove members; direct-conversation membership cannot change.

## 12.2 Explicit privacy boundary

| **Private-chat exception:** The CEO does not automatically receive access to employee private conversations. The CEO may read a conversation only when explicitly added as a member. Security/audit metadata may be retained without exposing message content. |
|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

## 12.3 Message behavior

- Messages show sender and UTC timestamp.

- A sender may edit their message for up to 15 minutes; edited messages display an indicator.

- A sender may remove their message from normal display, but an audit-safe tombstone remains.

- Read status and unread counts are supported.

- A conversation may be archived per employee without deleting it for other members.

- Real-time delivery may be implemented using ASP.NET Core SignalR.

## 12.4 Attachments

- Chat attachments reuse the File Repository storage infrastructure.

- Only conversation members may access a chat attachment.

- A globally visible repository file and a private chat attachment use different access scopes.

- Attachments receive the same validation and malware-scanning controls as repository uploads.

# 13. Foundation decisions and remaining gates

## 13.1 Completed and ratified shared-foundation decisions

- The foundation RBAC and organizational model are locked, including separate role and Administration Committee membership, the private-Chat exception to CEO authority and the approved task visibility rule.

- D-007 ratifies the dedicated internal database, `internal` schema, single `InternalSystemDbContext`, central migrations assembly, single model snapshot and serialized migration stream.

- The shared-foundation physical schema, data dictionary, exact constraints and indexes, and sole write owners for its eleven tables are ratified and implemented by `InitialInternalFoundation`.

- The authentication handoff contract is ratified: external subjects resolve through `employee_identity_links`, business data uses local `employee_id`, and the backend stores no passwords.

## 13.2 Remaining gates and implementation-stage work

- Complete public-site repository/schema reconciliation with existing entities, migrations and submission-status definitions before any overlapping or public-integrated feature work.

- Before implementing or migrating a later business feature, ratify its physical model, data dictionary, exact PostgreSQL constraints and indexes, sole table owners, contracts and migration ordering.

- Designate the operational migration and runtime maintainers, deployment process and least-privilege database roles where those assignments remain unresolved.

- Implement and validate the real external authentication-provider adapter through the ratified handoff contract; authentication and Cloudflare Access remain owned by the external integration contributor.

- Complete feature-specific API endpoints, DTOs, validation errors, pagination, filtering, authorization and validation checkpoints.

- Approve exact file-size/type limits, malware-scanning configuration and storage containers before implementing file features.

- Recurring calendar entries remain excluded from the first release.

- Submission reviewer assignment remains optional for the first release.

| **Implementation gate:** D-007 authorizes only the implemented shared foundation. Each later business feature must satisfy its applicable physical-model, ownership, contract and migration gates; public-integrated work must also complete public-site reconciliation. |
|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|

## 13.3 Approval record

| **Role / representative** | **Name** | **Decision**               | **Date** |
|---------------------------|----------|----------------------------|----------|
| CEO                       |          | Approve / changes required |          |
| IT Head                   |          | Approve / changes required |          |
| Marketing Head            |          | Approve / changes required |          |
| Events Head               |          | Approve / changes required |          |
| Global Administration     |          | Approve / changes required |          |

## 13.4 Meeting decisions and action items

| **Decision / action** | **Owner** | **Due date** | **Status** |
|-----------------------|-----------|--------------|------------|
|                       |           |              |            |
|                       |           |              |            |

## 14. Reports and private notes amendment (D-047)

- Every active employee may create and submit reports. Upward routing is Employee to active department Head, Head to active global Administration holders plus CEO, and Administration/committee to CEO. CEO-authored reports route downward in stages: active global Administration holders, then active Heads, then regular active Employees.
- Every recipient in the current downward stage must approve before the report advances to the next populated stage. A return at any stage immediately returns the report to the CEO author with the comment retained and displayed.
- Assigned reviewers approve or return with a required comment. A return immediately reopens the report; final approval requires all recipients in the current submission. Resubmission creates a new immutable recipient/review history.
- Authors edit content and attach files only in Draft or Returned. Submitted and Approved report content is immutable. File Storage provides scan/store/download; only the author, a historical recipient, or the CEO may read attachments.
- Every active employee has owner-only private notes with title/body, archive/restore, no hard delete, and optimistic concurrency. No authority grants access to another employee's notes.
- Both workspaces are visible to active employees; review controls appear only for callers eligible to receive reports.

The exact API, physical model, and behavior are in [D-047](decisions/D-047-REPORTS-AND-PRIVATE-NOTES.md), its owner-directed amendment [D-048](decisions/D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md), and [REPORTS_AND_PRIVATE_NOTES.md](REPORTS_AND_PRIVATE_NOTES.md).
|                       |           |              |            |
|                       |           |              |            |
