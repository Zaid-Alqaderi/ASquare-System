---
title: A Square Internal System Requirements Baseline
version: 1.2
status: locked
last_updated: 2026-09-07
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

- The shared PostgreSQL foundation has been ratified and implemented. Later feature physical models still require focused approval before implementation or migration.

## Current implementation context

- The combined `a2mbyd/ASquare-System` repository contains the Next.js frontend under `frontend/` and the shared ASP.NET Core foundation under the root solution, `src/`, and `tests/` structure.

- The root `features/` directory contains coordination documentation only. Profiles, Calendar, Meeting Details and the other business features remain unimplemented.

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

The Administration Committee consists of the three department Heads and the two global administrators. Committee membership grants only the permissions explicitly assigned to the committee, such as global submission visibility and client-meeting access.

## Role assignment rules

- HeadOfDepartment assignments are department-scoped.

- Administration assignments are global and belong only to the two non-department administrators.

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

All timestamps are stored in UTC. Calendar entries also retain their applicable time-zone identifier.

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
| Careers             | Published careers: public                          | CEO; Head for own department                  | Same managers               |
| Career submissions  | CEO + all five committee members                   | Public applicant creates                      | CEO only                    |
| Services            | Published services: public                         | CEO; Head for own department                  | Same managers               |
| Service requests    | CEO + all five committee members                   | Public client creates                         | CEO only                    |
| Department meetings | All active employees                               | CEO; matching Head                            | Creator/CEO within rules    |
| Event dates         | All active employees                               | CEO + Events Head                             | Same managers               |
| Project entries     | Department: current department members, active global `Administration` role holders and CEO; CompanyWide: all active employees | CEO and active global `Administration` role holders for either scope; matching Head for own Department scope | Same scope as create; cancellation preserves history |
| Client meetings     | CEO + all five committee members                   | CEO + all five committee members              | Creator + CEO modify        |
| On-site meetings    | All active employees                               | CEO only                                      | CEO only                    |
| Meeting Details     | Inherited from parent calendar entry               | Parent-specific manager                       | Parent-specific manager     |
| Profiles            | All active employees: directory fields             | Self-service fields; CEO all                  | Employment fields: CEO only |
| Tasks               | Assignee; Head by department; global Admin/CEO all | CEO/global Admin globally; Head in department | Assignee accepts/progresses |
| Vendors             | Events employees + committee + CEO                 | Events Head + CEO                             | Events Head + CEO           |
| Files               | All active employees                               | All upload; uploader/CEO manage               | Not applicable              |
| Employment Portal   | CEO only                                           | CEO only                                      | CEO only                    |
| Chat                | Conversation members only                          | Active employees                              | Sender/member rules         |

# 5. Public content, careers, services and submissions

*Approved Requirements Wave 2*

## 5.1 Website content

- CEO and the two global administrators may edit existing public content and create new content items supported by the website.

- They may publish, unpublish, archive and restore content.

- Department Heads cannot change website content.

- Every change is audited and editable records use optimistic concurrency.

- Permanent deletion is unavailable through normal operations.

## 5.2 Career lifecycle

| **Lifecycle:** Draft -\> Published -\> Closed -\> Archived |
|------------------------------------------------------------|

- A Head may create and manage careers only for their department.

- The CEO may create and manage careers for every department.

- The two global administrators cannot create or manage careers.

- Only published careers accepting applications appear publicly.

- Closed careers remain internally visible but reject new applications.

- Archiving a career preserves all existing applications.

## 5.3 Service lifecycle

| **Lifecycle:** Draft -\> Published -\> Archived |
|-------------------------------------------------|

- A Head may create and manage services only for their department.

- The CEO may create and manage services for every department.

- The two global administrators cannot create or manage services.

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

## 6.1 Calendar entry model

The calendar uses one shared foundation with five entry types: DepartmentMeeting, EventDate, Project, ClientMeeting and OnSiteMeeting.

- Required information includes title, description, type, start/end date and time, time-zone identifier, location or online link, applicable department, organizer/creator, timestamps, cancellation/archive information and concurrency token.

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
| Department meeting | Matching Head; CEO         | All active employees       | Creating Head or CEO; Head cannot cross departments |
| Event date         | Events Head; CEO           | All active employees       | Events Head or CEO                                  |
| Project            | Matching Head for own Department scope; active global `Administration` role holders and CEO for either scope | Department: CEO, active global `Administration` role holders and active employees currently in that department; CompanyWide: every active employee | Matching Head for own Department scope; active global `Administration` role holders and CEO for either scope |
| Client meeting     | All committee members; CEO | All committee members; CEO | Meeting creator or CEO                              |
| On-site meeting    | CEO                        | All active employees       | CEO                                                 |

For Project entries, manage means create, edit, reschedule and cancel. Cancellation preserves the entry historically; ordinary hard deletion is unavailable. A Head cannot manage CompanyWide Projects. Employee alone cannot manage Projects. Global administrator authority comes from an active global `Administration` role assignment held by one of the two global administrators, never from Administration Committee membership.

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
| Department meeting | Corresponding Head and CEO         | Anyone allowed to view the meeting        |
| Client meeting     | Meeting creator and CEO            | Anyone allowed to view the client meeting |
| On-site meeting    | CEO                                | All active employees                      |

## 7.3 Information captured

- Meeting-date reference

- Summary and discussion points

- Decisions made

- Action items

- Additional notes

- Recorded-by employee and recorded/updated timestamps

- Concurrency token

Each eligible meeting-type calendar entry has one main Meeting Details record. Discussion points, decisions and action items may become structured child records during database design when that improves querying and task integration.

# 8. Employee Profiles

*Approved Requirements Wave 3*

## 8.1 Directory visibility

All active employees may view the following internal-directory fields for other active employees:

- Display name

- Profile photograph

- Job title

- Department

- Work email

- Work phone

- Professional biography

- Skills

## 8.2 Self-service editing

| **Employee may edit own** | **Employee may not edit**       |
|---------------------------|---------------------------------|
| Profile photograph        | Legal/display name              |
| Work phone                | Work email                      |
| Professional biography    | Department or role              |
| Skills                    | Job title or employment status  |
|                           | Hiring or promotion information |

Authoritative employment fields are controlled through the CEO-only Employment Portal. The CEO may edit any profile under the global authority rule.

## 8.3 Lifecycle

- A profile is created when the CEO adds the employee.

- A profile cannot exist without an employee.

- Deactivating an employee hides the profile from the active directory.

- Historical references remain preserved and profiles are not independently hard-deleted.

# 9. Task Management

*Approved Requirements Wave 4 - corrected visibility rule incorporated*

## 9.1 Creation and assignment

- CEO and the two global administrators may create tasks for any active employee.

- A Head may create tasks only for employees in their department.

- A task must have at least one assigned active employee.

- Tasks record title, description, priority, deadline, creator and assignee.

- Assignment and reassignment are audited.

## 9.2 Workflow

| **Workflow:** Pending Acceptance -\> Accepted -\> In Progress -\> Completed; Pending Acceptance may also become Rejected, and active work may become Cancelled. |
|-----------------------------------------------------------------------------------------------------------------------------------------------------------------|

- Only the assigned employee may accept or reject the assignment.

- Rejection requires a reason and returns the task to its creator for reassignment or cancellation.

- The assignee may move an accepted task to InProgress and Completed.

- The assignee cannot change the deadline or reassign the task.

- The original creator or CEO may cancel the task.

## 9.3 Timeline result

| **Condition**                   | **System-calculated timeline status** |
|---------------------------------|---------------------------------------|
| Incomplete before deadline      | OnTrack                               |
| Incomplete after deadline       | Overdue                               |
| Completed on or before deadline | CompletedOnTime                       |
| Completed after deadline        | CompletedLate                         |

Workflow status and timeline status are separate. Users cannot manually select the timeline result.

## 9.4 Task visibility - authoritative correction

| **Actor**            | **Tasks visible to the actor**                           |
|----------------------|----------------------------------------------------------|
| Active employee      | Only tasks assigned to that employee                     |
| Department Head      | All tasks assigned to employees in the Head's department |
| Global administrator | All company tasks                                        |
| CEO                  | All company tasks                                        |

| **Correction:** The earlier proposal that every employee could view every company task is superseded. Regular employees see only their own assigned tasks. |
|------------------------------------------------------------------------------------------------------------------------------------------------------------|

## 9.5 Task-management authority

Users with task-creation authority may edit or reassign tasks within their permitted scope under the system-wide default rule. Cancellation is narrower: only the original creator or CEO may cancel. Only the assignee may accept, reject or report progress.

# 10. Vendor Directory and Files Repository

*Approved Requirements Wave 4*

## 10.1 Vendor Directory authority

- Events Head and CEO may create, update, archive and restore vendors.

- Events employees, all five Administration Committee members and CEO may view vendors.

- Global administrators and non-Events Heads receive view access through committee membership but cannot modify vendors.

- Other employees cannot view the directory.

- Vendor records are archived rather than permanently deleted.

## 10.2 Vendor information

Vendor records capture vendor name, category, services provided, contact person, phone, email, location/address, website or social links, internal notes, active/inactive status and creation/update attribution.

## 10.3 File Repository access

- Every active employee may upload, view and download repository files.

- Only the uploader and CEO may rename, replace, archive or restore a file.

- Other employees cannot modify or archive another employee's file.

- Archived files are hidden from normal lists.

- Deactivation immediately removes repository access.

## 10.4 File storage and security

- File bytes are stored in Azure Blob Storage; PostgreSQL stores metadata, storage key, uploader and audit history.

- Files remain private and are downloaded through authorized backend operations.

- Uploads enforce file-type and size restrictions and are scanned before availability.

- Replacing a file creates a new version instead of destroying the prior version.

- Upload, download, replacement and archive actions are audited.

# 11. Employment Portal

*Approved Requirements Wave 4*

## 11.1 Authority and lifecycle

- Only the CEO may access and use the Employment Portal.

- The CEO may add, activate, deactivate, promote and transfer employees.

- Removing an employee means deactivation, not deletion.

- The CEO may assign and revoke roles and department memberships.

- Historical employee actions and authored records remain preserved.

- Only one active CEO and normally one active Head per department are allowed.

## 11.2 Onboarding sequence

1.  CEO creates the employee record.

2.  CEO selects the department, job title and initial roles.

3.  The Purelymail work email is recorded.

4.  The authentication owner provisions or connects the external login identity.

5.  The employee becomes active after required identity setup is complete.

6.  All onboarding actions are audited.

The internal backend does not store employee passwords.

## 11.3 Promotions and transfers

- A promotion creates a new employment-history record and preserves the previous title, department and roles.

- Changing a Head ends the previous Head assignment before the new active assignment takes effect.

- A department transfer ends the old membership and creates a new membership.

- Historical tasks and meetings retain their original department context.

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
|                       |           |              |            |
|                       |           |              |            |
