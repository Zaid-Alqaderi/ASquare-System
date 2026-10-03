---
title: A Square Internal System RBAC and Resource Authorization Policy
version: 1.4
status: locked
last_updated: 2026-09-20
---

# 1. Purpose

This policy defines the database-backed authorization behavior of the internal ASP.NET Core system. Cloudflare Access and authentication establish a trusted external identity; the backend resolves that identity to a local employee and enforces these business rules.

# 2. Authorization concepts

The system does not use one numeric role hierarchy. Authorization combines:

- Active employee status
- Active security-role assignments
- Active department membership
- Active organizational-group membership
- Stored resource department and creator context
- Explicit participation or assignment
- Feature-specific rules
- CEO business override, except where explicitly excluded

Roles are capability labels. A role alone must not replace resource-level checks.

# 3. Seeded roles

| Stable code | Scope | Meaning |
|---|---|---|
| `Employee` | Company | Active internal user baseline |
| `HeadOfDepartment` | One department | Department-scoped management capability |
| `Administration` | Global | Non-department global administrator; no fixed holder-count limit |
| `CEO` | Global | Highest business authority; one active assignment |

Do not rename a stable code after it has been published without an approved migration and compatibility plan.

# 4. Organizational membership

## 4.1 Department membership

- Each employee has at most one active department membership.
- All previous memberships are retained historically.
- Global administrators may have no active department.
- A Head's role scope must match that employee's active department.

## 4.2 Administration Committee

The Administration Committee is an explicit organizational group. Its membership is managed independently of role assignments and normally includes:

- IT Solutions Head
- Marketing Head
- Events Head
- Designated global administrators

Committee membership is authoritative only through active `organizational_group_memberships` rows. It is not calculated from roles. Temporary vacancies are allowed.

## 4.3 Committee permissions ([D-042](decisions/D-042-COMMITTEE-PERMISSIONS.md))

Any committee (organizational group) may carry permission grants; a member may also hold member-specific grants. An employee's effective permissions are the union of the grants of every active committee they actively belong to plus their active member grants. Permissions are **additive only**: every rule in section 7 reads "existing rule OR the listed permission". The Administration Committee remains a system committee and every rule that names it is unchanged. Only the active CEO manages committees, their permissions and memberships; that authority is not grantable. Chat has no grantable permissions.

# 5. CEO authority

The CEO may perform every business operation unless an explicit policy states otherwise. The override does not bypass:

- Authentication and active-employee checks
- Input validation
- Database constraints
- Optimistic concurrency
- Auditing and attribution
- Private Chat membership

Only one active CEO role assignment is permitted.

# 6. Authorization evaluation order

1. Resolve the authenticated provider subject through an active `employee_identity_links` record.
2. Load the local employee and require `employment_status = Active`.
3. Load active role assignments.
4. Load the active department membership, if any.
5. Load active organizational-group memberships and the resulting effective permissions (D-042).
6. Load the target resource and its stored creator, department, participant, assignee or owner context.
7. Apply the feature-specific rule.
8. Apply the CEO override unless the resource is private Chat content.
9. Record sensitive outcomes in the required audit mechanism.

Client-supplied role, department, committee or ownership claims are never sufficient authorization evidence.

# 7. Feature authorization matrix

| Feature/resource | View | Create | Update/archive/restore or workflow |
|---|---|---|---|
| Website content | Published content is public | CEO and global administrators | CEO and global administrators |
| Careers | Published careers are public | CEO; matching Head for own department; `Careers.ManageAll` permission holder | Same scope as create |
| Career submissions | CEO and all active Administration Committee members | Public applicant through public API | CEO only changes status, notes or assignment |
| Services | Published services are public | CEO; matching Head for own department | Same scope as create |
| Service requests | CEO and all active Administration Committee members | Public client through public API | CEO only changes status, notes or assignment |
| Department meetings | All active employees | CEO; global administrator; matching Head | CEO; global administrator; creating Head within department scope |
| Event dates | All active employees | CEO; global administrator; Events Head | CEO; global administrator; Events Head |
| Project entries | Department: current department members, active global `Administration` role holders and CEO; CompanyWide: all active employees | CEO and active global `Administration` role holders for either scope; matching Head for own Department scope | Same scope as create; cancel preserves history |
| Client meetings | CEO, global administrators and active Administration Committee members | Same as view | CEO; global administrator; original creator while still an active committee member |
| On-site meetings | All active employees | CEO; global administrator | CEO; global administrator |
| Meeting Details | Whoever can view the parent calendar entry | Parent-specific manager | Parent-specific manager |
| Profiles | Active employee directory | Created with employee onboarding | Employee edits permitted own fields; CEO any profile; employment fields CEO-only |
| Tasks | Assignee own tasks (including historical); Head by non-null assignment department snapshot or personal assignment; global administrator and CEO all tasks | CEO/global administrator globally; Head only when every assignment has a non-null snapshot inside Head scope | Assignee controls own assignment lifecycle; creators manage within scope; cancellation original creator or CEO; archive/restore per [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) |
| Vendors | Events employees, active committee members and CEO | Events Head and CEO | Events Head and CEO |
| Repository files | All active employees (company-wide; no per-file scopes) | All active employees upload | Original uploader and CEO manage logical file; archive inclusion per [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) |
| Reports | Author, assigned current/historical recipients, and CEO; inbox contains only the caller's assignments | All active employees; upward: Employee to Head, Head to Administration + CEO, Administration/committee to CEO; downward: CEO to Administration, then Heads, then Employees | Author edits/attaches only in Draft/Returned; only assigned current recipients approve/return; every current stage recipient must approve before downward advancement |
| Private notes | Owner only, including against CEO and administrators | Every active employee for self | Owner only edit/archive/restore; no hard delete |
| Employment Portal | Active CEO only | Active CEO only | Active CEO only; generic 403 for active non-CEO with one privacy-safe Shared Audit denial and no employment change set ([D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)) |
| API Ecosystem | Active CEO only | Active CEO only | Active CEO only; authority is not grantable ([D-045](decisions/D-045-API-ECOSYSTEM-CEO-ONLY.md)) |
| Chat | Explicit active conversation members | All active employees may create Direct/Group conversations | Membership, sender and owner/administrator rules; no CEO override to content |

**Permission extensions ([D-042](decisions/D-042-COMMITTEE-PERMISSIONS.md), [D-046](decisions/D-046-CAREERS-MANAGEMENT-AND-COMMITTEE-PERMISSION.md)).** In addition to the rules above: Website content edit `Cms.Edit`, publish `Cms.Publish`; Services manage any department `Services.ManageAll`; Careers manage any department `Careers.ManageAll`; Project entries view/create/manage `Calendar.Projects.Manage`; Client meetings view `Calendar.ClientMeetings.View`; Profiles edit any `Profiles.EditAny`; Tasks view all `Tasks.ViewAll`, assign any active employee `Tasks.AssignAny`; Vendors list `Vendors.View`, open detail `Vendors.Open`, create/update/archive `Vendors.Edit`; Repository files manage any `Files.ManageAll`; Projects view all `Projects.ViewAll`, manage all `Projects.ManageAll`; Employment Portal read-only list/detail `Employees.View` (mutations remain CEO-only); credential suspend/restore of non-protected employees `Credentials.Administer`.

# 8. Profiles

All active employees may view these fields for active employees:

- Display name
- Profile photograph
- Current job title
- Department
- Work email
- Work phone
- Professional biography
- Skills

An employee may edit only their own:

- Profile photograph
- Work phone
- Professional biography
- Skills

An employee may not edit their own name, work email, job title, department, roles, employment status, hiring data or promotion history. The CEO may edit any profile and controls authoritative employment changes through the Employment Portal. Employment Portal V1 may correct `displayName` and `workEmail` through a dedicated Portal PATCH (`UpdateEmployee`) under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md); Profiles directory authorization remains separate and unchanged.

| **Profiles V1 delivery scope ([D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md), Accepted / owner-ratified):** Photograph and skills remain approved product rules above, **deferred** from Profiles V1 by D-008 (not cancelled). V1 self-service and CEO editing of Profiles-owned fields apply only to professional biography and work phone (**implemented**). This does not change the general CEO authority rule. Later photograph/skills delivery requires additive migrations and the relevant dependencies (including File-storage for photographs). Do **not** implement photograph or skills in Profiles V1. Shared Audit and Profiles physical documentation is **owner-ratified (design)** and **implemented** for V1 bio/phone. |
|---|

# 9. Calendar

## 9.1 DepartmentMeeting

- `department_id` is required.
- A Head may create only for the Head's scoped active department.
- The creating Head may modify/archive within that department.
- CEO may manage any department meeting.
- All active employees may view it.

## 9.2 EventDate

- The Events department context is required.
- Events Head, active global Administration and CEO may create or manage.
- All active employees may view.

## 9.3 ClientMeeting

- Active Administration Committee members, active global Administration and CEO may create and view.
- Active internal participants may view the specific ClientMeeting while their participant row remains active; this does not grant manage authority (D-049).
- Active global Administration, the CEO, or the original creator while still an active committee member may modify/archive.
- Unauthorized employees must not discover the meeting through direct lookup, search, counts, filters, participants, exports or Meeting Details.

| **Clarification ([D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md), amended by [D-048](decisions/D-048-MANUAL-ACCEPTANCE-AUTHORITY-AND-WORKFLOW.md) and [D-049](decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md)):** ClientMeeting manage is `CEO OR active global Administration OR (original creator AND active Administration Committee membership)`. Active internal participant rows add read visibility only. |
|---|

## 9.4 OnSiteMeeting

- Active global Administration and CEO create or manage.
- All active employees may view.

## 9.5 Project

- Project is only a Calendar date-range entry owned by Calendar. It does not authorize a `projects` table or project status, budgets, members, files, tasks, progress tracking or other project-management behavior.
- `project_scope` is exactly `Department` or `CompanyWide`. Department scope requires exactly one stored `department_id`; CompanyWide requires it to be null. Multiple departments and a project-to-departments association are prohibited.
- Manage means create, edit, reschedule and cancel. Cancellation preserves history; ordinary hard deletion is unavailable.
- CEO and active holders of the global `Administration` role may manage either scope, including Department Projects for any department.
- A `HeadOfDepartment` may manage only a Department Project whose stored `department_id` matches both the Head's active department and active department-scoped role. A Head cannot manage a CompanyWide Project.
- Employee alone cannot manage Projects. Administration Committee membership alone grants no authority, and global Administration authority is never inferred from committee membership.
- A Department Project is visible to CEO, active global `Administration` role holders and active employees whose current active department equals the stored `department_id`. This includes that department's active Head.
- Employees and Heads from other departments cannot view a Department Project merely because of Employee, Head or committee status. Historical department membership grants no current visibility.
- A CompanyWide Project is visible to every active employee, including CEO, global administrators, Heads and Employees. Inactive and former employees receive no normal Calendar access.
- Authorization uses stored scope and department plus active database assignments; caller-supplied scope, department or role claims are never trusted.
- Project dates contain no time-of-day: `start_date` is the first day and `end_date` is the inclusive deadline, with `end_date >= start_date`. Equality represents one day; no timestamp or time-zone conversion applies.

## 9.6 Filters

The `All` filter means every entry visible to the caller after authorization, including authorized Project entries. A type-specific `Projects` filter returns all and only authorized Project entries. Filtering must never run before the security predicate in a way that leaks hidden rows.

# 10. Meeting Details

Visibility is inherited exclusively from the parent calendar entry.

| Parent type | Manage details | View details |
|---|---|---|
| `DepartmentMeeting` | Corresponding authorized Head, active global Administration, and CEO | Anyone allowed to view parent |
| `ClientMeeting` | Active global Administration; CEO; or parent creator while still an active Administration Committee member | Anyone allowed to view parent, including active internal participants |
| `OnSiteMeeting` | Active global Administration and CEO | Anyone allowed to view parent |
| `EventDate` | Ineligible | Ineligible |
| `Project` | Ineligible | Ineligible |

| **Accepted D-010 as amended by D-048 and D-049:** active global Administration shares Calendar-derived Meeting Details view/manage authority with the CEO. Active internal ClientMeeting participants inherit view only; action-item ownership grants no visibility. Hidden/nonexistent parents return identical empty 404. Visible `EventDate`/`Project` → 409. |
|---|

# 11. Vendor Directory

[D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** and the backend is implemented.

- Every caller must be active.
- View: CEO; current active Events department member; active `ADMINISTRATION_COMMITTEE` organizational-group member; or active Events-scoped `HeadOfDepartment`.
- Manage: CEO or active Events-scoped `HeadOfDepartment`; Events membership is not additionally required.
- Committee authority is derived only from active organizational-group membership and never from the `Administration` role.
- List denial is 403. Per-ID access without view is an indistinguishable 404 with no denial audit. A visible unauthorized mutation is 403 with a denial audit.

# 12. Files Repository

[D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (backend **implemented**; automated validation complete; manual acceptance pending).

- Every caller must be an authenticated, linked, **active** employee.
- V1 is company-wide: every active employee may upload, list, view metadata, view version history, and download clean non-archived files. There are **no** per-file visibility scopes and no client-selected visibility.
- Manage (rename/metadata, replace, archive, restore) is limited to the original uploader or CEO. Global Administration, Administration Committee membership, Head of Department, and department membership grant no additional manage authority.
- Default lists exclude archived files. With `includeArchived=true`, CEO may include every archived file; an ordinary active employee may include only archived files they originally uploaded. Direct archived metadata/versions/download access is limited to original uploader or CEO.
- Missing file and hidden archived file return indistinguishable **404** with no manage-denial audit. A visible active file mutated by a non-owner/non-CEO returns **403** plus one privacy-safe `FileManageDenied` Shared Audit event.
- Exact physical model, storage ownership, allow-list, scanning, concurrency, and audit rules are governed by D-014.

# 13. Tasks

- One task may have multiple independent assignment rows.
- A regular employee sees tasks to which that employee is currently or historically assigned, including the complete assignee list for those visible tasks.
- A Head sees tasks containing an assignment whose **non-null** stored department snapshot matches the Head's **active** Head scope, **or** tasks personally assigned to the Head (including historical assignments). A null snapshot grants no department-based Head visibility.
- A Head may not modify a cross-department task merely because one assignee belongs to the Head's department; manage requires every assignment snapshot to be **non-null** and inside the Head's active scope. Any null snapshot blocks Head manage (CEO/global Administration may still manage).
- Global administrators and CEO see all company tasks and may assign any active employee, including employees with no active department. Administration Committee membership alone grants no Task authority.
- Only an assignee accepts, rejects, starts or completes that assignee's assignment.
- Only the original creator or CEO cancels the whole task. Creator cancel authority is action-specific even when ordinary list/GET visibility would hide the task.
- Per-ID access without visibility or action-specific cancel authority is an indistinguishable **404** with no denial audit. A visible unauthorized mutation is **403** plus a privacy-safe denial audit.
- Exact physical model, list filters, archive/restore, concurrency, and Shared Audit rules are governed by [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) (**Accepted / owner-ratified** design).

# 14. Private Chat exception

The CEO does not automatically receive access to employee private conversations, attachments, identifiers, searches or unread counts. Explicit active membership is required. System security metadata may be retained without exposing message content.

# 14. Testing requirements

Every authorization implementation must include:

- Positive and negative tests for each actor class
- Cross-department denial tests
- Inactive-employee denial tests
- Direct-ID lookup denial tests
- List, search, count and export non-disclosure tests
- CEO override tests and private-Chat exception tests where applicable
- Historical membership/role behavior tests
- Database-derived scope tests that reject forged client scope
