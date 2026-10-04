# Phase 3, Step 2 audit: frontend-to-backend gaps

Read-only investigation on `integration/internal-system` at `55476cc`. No code was changed. This file is the only thing written.

**Ground rule applied throughout:** the backend is the source of truth. Every mismatch below is a frontend error. Nothing here proposes changing the backend to fit the frontend, and no fixes are proposed.

**How the backend was read.** Routes, DTO records, parsers and authorization classes were read in C#. The Host's own OpenAPI document (`/openapi/v1.json`, 131 paths, 55 schemas) was dumped through `OpenApiContractTests` (`OPENAPI_OUTPUT_PATH`) to the session scratchpad, not the repo, and used to cross-check route lists.

## 0. Facts that apply to every section

- **Auth.** The browser sends the `identity_access` HttpOnly cookie. Module route groups use `RequireAuthorization(AuthenticatedInternalUser)`. Every minimal-API handler then resolves the caller and returns **403 unless the employee's `EmploymentStatus` is `Active`**. State-changing requests also need `X-Requested-With: fetch` (D-037).
- **JSON.** camelCase. Enums are strings (`OpenApiContractTests` asserts it). Ids are Guid strings. `DateOnly` is `yyyy-MM-dd`. Times are ISO-8601 `DateTimeOffset`.
- **Strict request parsing.** Profiles, Calendar, Tasks, Files, Vendors, Employment and MeetingDetails use hand-written parsers that reject unknown and duplicate properties with `400 { "detail": "..." }`. Minimal-API errors are `{ "detail": string }`. Controller-based modules (Identity, CMS, Submissions, Services, Chat) use `ProblemDetails`.
- **OpenAPI does not describe the minimal-API modules.** The document lists the routes for Profiles, Calendar, MeetingDetails, Tasks, Files, Vendors and Employment, but every one has `requestBody` absent and `200` with no response schema. Of the 55 schemas, none is a Profile, Calendar, Task, File, Vendor or Employment schema. `GET /api/v1/me` also has no response schema (`CurrentEmployeeResponse` is returned untyped).
- **No endpoint returns the caller's roles.** `GET /api/v1/me` returns `{ employeeId: Guid, email, firstName, lastName, status: string }` and nothing else. `ProfileDetailDto` has no roles. `StaffDirectoryUserDto` is `{ employeeId, displayName }`. Role codes appear only in the CEO-only Employment Portal detail (`RoleHistory`).
- **Backend vocabularies the frontend must follow:**
  - Employment status: `PendingOnboarding | Active | Deactivated` (`EmploymentStatus`). `/me` sends `status` as that enum's string.
  - Role codes (`RoleCodes`): `CEO`, `Administration`, `HeadOfDepartment`, `Employee`.
  - Seeded departments: `10000000-…-0001` code `IT_SOLUTIONS` / display "IT Solutions", `…-0002` `MARKETING` / "Marketing", `…-0003` `EVENTS` / "Events".

---

## 1. Profiles

### A. Backend reality
Group `/api/v1/profiles`, `AuthenticatedInternalUser` plus active-employee check.

| Method | Route | Notes |
|---|---|---|
| GET | `/api/v1/profiles` | Query `page` (default 1, ≥1), `pageSize` (default 25, 1–100), `departmentId` (Guid), `search` (≤100 Unicode scalars). Returns `{ page, pageSize, totalCount, items[] }`. |
| GET | `/api/v1/profiles/me` | Returns `ProfileDetailDto`; 404 if none. |
| GET | `/api/v1/profiles/{employeeId:guid}` | Returns `ProfileDetailDto` for an Active target; 404 otherwise. |
| PATCH | `/api/v1/profiles/me` | Self edit. |
| PATCH | `/api/v1/profiles/{employeeId:guid}` | Self if id equals caller; otherwise **CEO only**, else 403 (and a Denied audit row). |

```csharp
ProfileListItemDto(Guid EmployeeId, string DisplayName, string WorkEmail, ProfileDepartmentDto? Department,
                   string? JobTitle, string? ProfessionalBiography, string? WorkPhone)
ProfileDetailDto  (same fields as list item) + Guid RowVersion
ProfileDepartmentDto(Guid Id, string Code, string DisplayName)
```
PATCH body allowlist: `professionalBiography` (string or null), `workPhone` (string or null), `rowVersion` (**required, non-empty UUID string**). At least one editable property is required. Errors: 400 `{detail}`, 403, 404, 409 `{detail:"The profile was modified by another request."}`.

### B. Frontend current state
- Route `app/employees/page.tsx` renders `<Workspace page="employees" />`, which renders `PageFeature` → `EmployeesPage` → `FeaturePage page="employees"`.
- **The page is fully static mock data.** `FeaturePage.tsx:104` has `useState<User[]>(initialUsers)` from `shared/data/mock-data.ts`. Nothing on this page calls an API.
- A typed client exists and is unused by any UI: `shared/lib/api/api.ts` has `api.profiles.{list,me,byId,patchMe,patchById}`. Grep for `api.profiles` outside `shared/lib/api/` returns nothing.
- Types the page actually uses (`shared/types/workspace.types.ts`):
```ts
export type Role = 'ADMIN' | 'MANAGEMENT' | 'DEPARTMENT_MANAGER' | 'EMPLOYEE' | 'FREELANCER';
export type DepartmentId = 'marketing' | 'it' | 'events';
export interface Skill { id: string; skillName: string; displayOrder: number; }
export interface User { id: string; name: string; initials: string; email: string; role: Role; department: DepartmentId;
  title: string; points: number; workNumber: string; bio: string; skills: Skill[]; leave?: string; }
```
```ts
// FeaturePage.tsx
type EmployeeDraft = { name: string; email: string; workNumber: string; title: string; bio: string; };
```
- The typed client's types (`shared/lib/api/types/profiles.types.ts`) match the backend field for field (`ProfileDepartment`, `ProfileListItem`, `ProfileDetail`, `ProfileListResult`, `ProfileListQuery`, `ProfilePatchInput { professionalBiography?, workPhone?, rowVersion: string }`).

### C. The gap
- **Page: zero wiring.** It calls nothing.
- **Mock `User` vs backend profile, all of it frontend-wrong:** `id` vs `employeeId` (Guid); `name` vs `displayName`; `email` vs `workEmail`; `bio` vs `professionalBiography`; `title` vs `jobTitle`; `workNumber` vs `workPhone` (a phone number, not an id); `department: DepartmentId` string key vs `department: { id: Guid, code, displayName }`; `role: Role` has no counterpart (see section 0); `initials`, `points`, `leave` and `skills` do not exist in any backend Profile DTO; there is no `rowVersion`.
- **Typed client:** `parseProfileDetail` (`profiles.parse.ts:89-96`) accepts a numeric `rowVersion` and stringifies it. The backend only ever sends a Guid string and only accepts a Guid string, so this branch is unreachable against the real backend.

### D. What's missing entirely (backend)
- No backend field for `points`, `leave`, `skills` or initials.
- The employee number (`employeeNumber`) exists on the employee but is exposed only by the CEO-only Employment Portal, not by Profiles.
- No endpoint returns roles or permissions for the current user (section 0).

---

## 2. Calendar + Projects

### A. Backend reality
Group `/api/v1/calendar`, `AuthenticatedInternalUser` plus active-employee check. Per-operation rules are in `CalendarAuthorization` (CEO, Administration, Administration committee membership, Head of Department, Events head).

| Method | Route | Notes |
|---|---|---|
| GET | `/api/v1/calendar` | Query `filter` (`All\|DepartmentMeetings\|Events\|Projects\|ClientMeetings\|OnSiteMeetings`), `status` (`Scheduled\|Cancelled\|Archived\|Any`), `timePhase` (`Upcoming\|Past`), `from`/`to` (DateOnly), `departmentId`, `page`, `pageSize`, `search`. Returns `{ items, page, pageSize, totalCount }`. |
| GET | `/api/v1/calendar/{id:guid}` | `CalendarEntryDetailDto`. 404 if not visible. |
| POST | `/api/v1/calendar` | Body is validated **per `entryType`** through an allowlist. |
| PATCH | `/api/v1/calendar/{id}` | Requires `rowVersion`. |
| POST | `…/{id}/cancel`, `/archive`, `/restore` | Lifecycle; take `rowVersion` in the body. |
| PUT | `/api/v1/calendar/{id}/participants` | Body `{ rowVersion, internalParticipants[], externalParticipants[] }`. |
| GET / POST / PATCH | `/api/v1/calendar/{calendarEntryId}/details` | Meeting details (MeetingDetails module). |

Shapes:
```csharp
CalendarEntryListItemDto(Guid Id, string EntryType, string Title, string? ProjectScope, CalendarDepartmentRefDto? Department,
  string? ClientNameSnapshot, bool IsAllDay, DateOnly? StartDate, DateOnly? EndDate, DateTimeOffset? StartsAt, DateTimeOffset? EndsAt,
  string? TimeZoneId, string LocationType, string Status)
CalendarEntryDetailDto(… + string? Description, string? LocationText, string? OnlineMeetingUrl, Guid RowVersion, DateTimeOffset CreatedAt,
  DateTimeOffset UpdatedAt, CalendarEmployeeRefDto CreatedBy, CancelledBy?, CancelledAt?, ArchivedBy?, ArchivedAt?,
  IReadOnlyList<CalendarInternalParticipantDto> InternalParticipants, IReadOnlyList<CalendarExternalParticipantDto> ExternalParticipants)
CalendarInternalParticipantDto(Guid ParticipantId, Guid EmployeeId, string DisplayName, string ParticipantRole)
CalendarExternalParticipantDto(Guid ExternalParticipantId, string DisplayName, string? OrganizationName, string? Email)
```
String vocabularies: `EntryType` = `DepartmentMeeting | EventDate | Project | ClientMeeting | OnSiteMeeting`; `Status` = `Scheduled | Cancelled | Archived`; `LocationType` = `Physical | Online | Hybrid | Unspecified`; `ParticipantRole` = `Organizer | Attendee`; `ProjectScope` = `Department | CompanyWide`.

Create allowlist by type (all types: `entryType, title, description, isAllDay, locationType`): `DepartmentMeeting` adds `departmentId, internalParticipants` + time/location; `EventDate` adds `internalParticipants` + time/location; `Project` adds `projectScope, departmentId, startDate, endDate`; `ClientMeeting` adds `clientNameSnapshot, internalParticipants, externalParticipants` + time/location.

MeetingDetails:
```csharp
MeetingDetailsResponseDto(Guid CalendarEntryId, Guid Id, string? Summary, string? AdditionalNotes,
  IReadOnlyList<MeetingDiscussionPointDto(Guid Id, string Content, int DisplayOrder)> DiscussionPoints,
  IReadOnlyList<MeetingDecisionDto(Guid Id, string Content, int DisplayOrder)> Decisions,
  IReadOnlyList<MeetingActionItemDto(Guid Id, string Description, Guid? OwnerEmployeeId, DateOnly? DueDate, int DisplayOrder)> ActionItems,
  Guid RecordedByEmployeeId, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, Guid RowVersion, MeetingDetailsParentHttpDto Parent)
```
PATCH uses `rowVersion` (Guid) and per-collection replace semantics.

**Projects.** There is no Projects module, entity, table or route. A "project" exists only as a calendar entry with `entryType: "Project"` (fields above: title, projectScope, departmentId, startDate, endDate, description).

### B. Frontend current state
- `app/calendar/page.tsx` and `app/projects/page.tsx` render the mock workspace. **Both pages are static.**
- Calendar: `features/dashboard/components/CalendarPage/CalendarPage.tsx` holds its own hard-coded events:
```ts
type CalendarEvent = { id: string; day: number; title: string; time: string; type: string;
  department: DepartmentId; attendees: string; location: string; color: string; };
```
  with `useState<CalendarEvent[]>(initialEvents)`.
- Projects: `FeaturePage.tsx:95` `useState<Project[]>(projects)`; drafts `type ProjectDraft = { name; department; manager; deadline; team: number }`.
```ts
export type ProjectStatus = 'Planning' | 'Active' | 'On Hold' | 'Completed' | 'Delayed';
export type MeetingStatus = 'Upcoming' | 'Completed' | 'Cancelled';
export interface Project { id; name; department: DepartmentId; manager: string; deadline: string; progress: number; status: ProjectStatus; team: number; }
export interface Meeting { id; title; department: DepartmentId; date: string; time: string; type: string; attendees: number; status: MeetingStatus;
  project?: string; calendarEntryId: string; additionalInfo: string; content: string; displayOrder: number; description: string;
  ownerEmployeeId: string; dueAt: string; linkedTaskId: string; }
```
- `API_PATHS.calendar.*` (list, create, byId, cancel, archive, restore, participants, details) is declared in `api.config.ts` and **used by nothing**. There is no typed client for calendar.

### C. The gap
- **Calls nothing.** Routes in `API_PATHS.calendar` all exist on the backend and are correct; they are unreferenced.
- **Frontend types are wrong against the backend:**
  - `CalendarEvent.day: number` and `Meeting.date/time: string` ("Today", "10:30 AM – 11:15 AM"): the backend has `startDate/endDate` (DateOnly) or `startsAt/endsAt` (`DateTimeOffset`) plus `timeZoneId`.
  - `CalendarEvent.type: string` is free text; the backend's `entryType` is the five-value string set above.
  - `Meeting.status: 'Upcoming'|'Completed'|'Cancelled'`: the backend `Status` is `Scheduled|Cancelled|Archived`; "Upcoming/Past" is the separate `timePhase` query.
  - `attendees: number/string` vs backend participant lists (`internalParticipants`, `externalParticipants`).
  - `Meeting.dueAt: string` vs backend `dueDate: DateOnly` on action items; `Meeting.linkedTaskId` has no backend counterpart; `Meeting.content/additionalInfo/description` do not map to `summary/additionalNotes/discussionPoints`.
  - `DepartmentId` keys `marketing|it|events` vs department Guids.
  - No `rowVersion` on any mock type.
- `Project`: `progress`, `manager`, `team`, and the `Planning/Active/On Hold/Completed/Delayed` statuses **do not exist anywhere in the backend**.

### D. What's missing entirely (backend)
- A Projects resource: no entity, no list/create/update, no progress, manager, team-size or status.
- A `Project` calendar entry carries only title/description/scope/department/date range.

---

## 3. Tasks

### A. Backend reality
Group `/api/v1/tasks`, `AuthenticatedInternalUser` plus active-employee check. Visibility and management rules live in `TaskManagementAuthorization` (CEO, global Administration, Administration committee, Head of Department, assignee).

| Method | Route |
|---|---|
| GET | `/api/v1/tasks` — query `page, pageSize, includeArchived, priority, timelineStatus, assignmentStatus, assigneeEmployeeId, departmentId, deadlineFrom, deadlineTo` |
| GET | `/api/v1/tasks/{taskId:guid}` |
| POST | `/api/v1/tasks` — body `{ title, description?, priority, deadlineAt, timeZoneId, assigneeEmployeeIds[] }`; create authority is checked **before** the body is parsed |
| PATCH | `/api/v1/tasks/{taskId}` — body `{ rowVersion, title, description?, priority, deadlineAt, timeZoneId }` |
| POST | `…/{taskId}/cancel`, `/archive`, `/restore` — body `{ rowVersion }` |
| POST | `…/{taskId}/assignments/{assignmentId}/accept`, `/reject`, `/start`, `/complete`, `/withdraw`, `/replace` — body `{ rowVersion }` (+ `reason` for reject/withdraw, `newAssigneeEmployeeId` for replace) |

Required and optional headers: **`X-Operation-Id` (single non-empty UUID) is required on every assignment lifecycle route**; `X-Correlation-Id` is optional (generated if absent).
```csharp
TaskDetailDto(Guid Id, string Title, string? Description, string Priority, DateTimeOffset DeadlineAt, string TimeZoneId,
  Guid CreatedByEmployeeId, DateTimeOffset CreatedAt, UpdatedAt, CancelledAt?, CancelledByEmployeeId?, ArchivedAt?, ArchivedByEmployeeId?,
  Guid RowVersion, string WorkflowStatus, string TimelineStatus, IReadOnlyList<TaskAssignmentDetailDto> Assignments)
TaskAssignmentDetailDto(Guid Id, Guid AssigneeEmployeeId, Guid? AssigneeDepartmentIdSnapshot, Guid AssignedByEmployeeId, string Status,
  AssignedAt, AcceptedAt?, StartedAt?, CompletedAt?, RejectedAt?, string? RejectionReason, WithdrawnAt?, Guid? WithdrawnByEmployeeId,
  Guid? ReplacementAssignmentId, Guid RowVersion, string TimelineStatus)
```
Vocabularies: `Priority` = `Low | Normal | High | Urgent`; `WorkflowStatus` = `PendingAcceptance | Accepted | InProgress | Completed | Rejected | Cancelled`; assignment `Status` = `PendingAcceptance | Accepted | InProgress | Completed | Rejected | Withdrawn | Replaced`; `TimelineStatus` = `OnTrack | Overdue | CompletedOnTime | CompletedLate`. There are **two concurrency tokens per task**: the task's `RowVersion` and each assignment's own `RowVersion`.

### B. Frontend current state
- `app/tasks/page.tsx` → mock workspace. **Static.** `FeaturePage.tsx:86` `useState<Task[]>(tasks)` from `shared/data/mock-data.ts` (a second copy sits in `features/dashboard/data/workspace.data.ts` behind `workspaceService.getTasks`, which just returns the array).
```ts
export type TaskStatus = 'Added' | 'Viewed' | 'Approved' | 'In Progress' | 'Done' | 'Delayed';
export interface Task { id: string; title: string; department: DepartmentId; assignee: string; project: string;
  priority: 'High' | 'Medium' | 'Low'; deadline: string; status: TaskStatus; viewed: boolean; }
type TaskDraft = { title: string; department: Task["department"]; assignee: string; project: string; deadline: string; };
```
- `API_PATHS.tasks.*` (all 13 routes) is declared and **used by nothing**; no typed client.

### C. The gap
- **Calls nothing.** The declared paths all exist and are correct; unreferenced.
- **Frontend types wrong:** `id: string` like `TSK-1082` vs Guid; `priority` `High|Medium|Low` vs `Low|Normal|High|Urgent` (`Medium` does not exist); `status` (`Added|Viewed|Approved|In Progress|Done|Delayed`) vs the backend's separate `workflowStatus`/`timelineStatus`/per-assignment `status` sets; `viewed` has no backend field; `assignee: string` (a name) and `project: string` vs `assigneeEmployeeIds` (Guids, one task → many assignments) and no project link; `deadline: string` ("Today, 4:00 PM") vs `deadlineAt` `DateTimeOffset` + required `timeZoneId`; `department` key vs assignment `assigneeDepartmentIdSnapshot` Guid; no `rowVersion`; no `X-Operation-Id` anywhere.
- `TaskDraft` has no `priority`, `description` or `timeZoneId`, all of which the backend requires or accepts on create.

### D. What's missing entirely (backend)
- No task–project link (there is no Projects resource, section 2), no "viewed" tracking, no approve step.

---

## 4. Files

### A. Backend reality
Group `/api/v1/files`, `AuthenticatedInternalUser` plus active-employee check.

| Method | Route | Notes |
|---|---|---|
| GET | `/api/v1/files` | Query `page`, `pageSize`, `includeArchived`. Returns `{ items, page, pageSize, totalCount }`. |
| GET | `/api/v1/files/{repositoryFileId:guid}` | |
| GET | `…/versions` | |
| POST | `/api/v1/files` | **multipart/form-data**; allowed fields exactly `file`, `displayName`, `description`. |
| PATCH | `…/{id}` | JSON `{ rowVersion, displayName?, description? }`. |
| POST | `…/{id}/replace` | multipart: fields exactly `file`, `rowVersion` (non-empty Guid). |
| POST | `…/archive`, `/restore` | JSON `{ rowVersion }`. |
| GET | `…/{id}/download` | Optional `versionId`; `Cache-Control: no-store`. |

Statuses the API can return that a client must handle: 400, 403, 404, 409, **413** (too large), **503** (scanner unavailable), 500. `X-Correlation-Id` is optional.
```csharp
RepositoryFileDetailDto(Guid Id, string DisplayName, string? Description, Guid OwnerEmployeeId, Guid CurrentVersionId, DateTimeOffset CreatedAt,
  DateTimeOffset UpdatedAt, DateTimeOffset? ArchivedAt, Guid? ArchivedByEmployeeId, bool IsArchived, Guid RowVersion, RepositoryFileVersionDto CurrentVersion)
RepositoryFileVersionDto(Guid Id, int VersionNumber, string OriginalFileName, DateTimeOffset UploadedAt, Guid UploadedByEmployeeId,
  string ContentType, long SizeBytes, string ScanStatus)   // ScanStatus: Pending | Clean | Malicious | Failed
```
A file that is not `Clean` cannot be downloaded (`NotClean`).

### B. Frontend current state
- `app/files/page.tsx` → mock workspace. **Static.** `FeaturePage.tsx:49` `useState<UploadedFile[]>(initialUploadedFiles)`; the selected `File` is only held in state.
```ts
export interface UploadedFile { id: string; title: string; fileName: string; fileSize: string; uploadedAt: string; fileType: string; }
```
- `API_PATHS.files.*` (list, upload, byId, versions, replace, archive, restore, download) is declared and **used by nothing**.

### C. The gap
- **Calls nothing.** Paths correct, unreferenced.
- **Type mismatches:** `title` vs `displayName`; `fileSize: string` vs `sizeBytes: number` (a `long`); `fileType: string` vs `contentType` (MIME); `id` vs Guid; no `rowVersion`, `currentVersionId`, `ownerEmployeeId`, `isArchived`, or `scanStatus`. The frontend has no concept of versions, archive/restore, or a scan state that blocks download.
- The upload UI would need to send `multipart/form-data` with only `file`/`displayName`/`description`; `RequestOptions.body` in `shared/lib/api/types/request.types.ts` allows `BodyInit`, but the JSON helpers set JSON semantics and there is no multipart client.

### D. What's missing entirely (backend)
Nothing found for the basic repository feature. There is no folder/category concept and no per-file sharing or ACL beyond owner and role checks.

---

## 5. Employment Portal (including the draft-activation screen)

### A. Backend reality
Group `/api/v1/employment`. Every handler requires an **Active CEO with global scope** (`EmploymentPortalAuthorization.IsActiveCeo`), else 403 (and an access-denied audit row).

| Method | Route | Body / notes |
|---|---|---|
| GET | `/employees` | Query `page, pageSize, status, departmentId, roleCode, search`. |
| GET | `/employees/{employeeId:guid}` | Full detail incl. histories. |
| POST | `/employees` | Body below. Headers **`X-Correlation-Id` and `X-Operation-Id` both required**. 201 + `Location`. |
| PATCH | `/employees/{employeeId}` | `EmploymentPortalPatchDocument`. |
| POST | `…/activate`, `/deactivate` | `{ rowVersion, reason }`; correlation and operation headers required. |
| POST | `…/reactivate` | `{ rowVersion, jobTitle, departmentId?, roleAssignments[], reason }`; both headers. |
| POST | `…/promote` | `{ rowVersion, jobTitle, reason }`. |
| POST | `…/transfer` | `{ rowVersion, departmentId, reason }`. |
| POST | `…/department/revoke`, `…/roles/{roleCode}/revoke`, `…/committee-memberships/{membershipId}/revoke` | `{ rowVersion, reason }`. |
| POST | `…/roles`, `…/committee-memberships` | assign role / committee. |
| POST | `/ceo/handover` | CEO handover. |

`X-Correlation-Id` is required on every mutation; `X-Operation-Id` on create, activate, deactivate, reactivate. Errors: 400, 403, 404, 409 `{detail}`, 422 `{detail}`.
```csharp
EmploymentPortalCreateDocument(string EmployeeNumber, string DisplayName, string WorkEmail, DateTimeOffset HiredAt, string JobTitle,
  Guid? DepartmentId, IReadOnlyList<EmploymentPortalRoleAssignmentInput(string RoleCode, Guid? ScopeDepartmentId)> InitialRoleAssignments, string Reason)
EmploymentPortalListItem(Guid Id, string EmployeeNumber, string DisplayName, string WorkEmail, string EmploymentStatus, string? CurrentJobTitle,
  Guid? CurrentDepartmentId, string? CurrentDepartmentCode, IReadOnlyList<string> ActiveRoleCodes, Guid RowVersion)
EmploymentPortalDetail(Guid Id, EmployeeNumber, DisplayName, WorkEmail, string EmploymentStatus, DateTimeOffset HiredAt, ActivatedAt?, DeactivatedAt?,
  CreatedByEmployeeId?, CreatedAt, UpdatedAt, Guid RowVersion, bool HasActiveIdentityCredential, CurrentJob?, CurrentDepartment?, JobHistory[],
  DepartmentHistory[], RoleHistory[], CommitteeHistory[], StatusHistory[], ChangeSets[])
```
**Activation (Identity):** `POST /api/v1/activation/{employeeId:guid}` is `[AllowAnonymous]` **and `[DevelopmentOnly]`**; `DevelopmentOnlyAttribute` returns **404 whenever the environment is not Development**. It only works for an employee whose status is `PendingOnboarding`, refuses a second send within 5 minutes (`IdentityDurations.ActivationResend`), and its handler result is `CreateActivationResult(Guid ActivationId)`. The only code that references `ICreateActivation` is this controller. The completion side (`internal-api/v1/activation/validate|complete`) is worker-authenticated and not browser-callable.

### B. Frontend current state
- **Draft-activation screen** (`features/draft-activation/DraftEmployeesPage.tsx`, 340 lines). It is exported from `features/draft-activation/index.ts` but **no route or component in `app/` or `features/` renders it**. It is real API code, not mock. It calls:
  - `api.employees.list()` → `GET /api/v1/employees`
  - `api.employees.create({ firstName, lastName, email, departmentId })` → `POST /api/v1/employees`
  - `api.activation.send(employee.employeeId)` → `POST /api/v1/activation/{employeeId}`
```ts
export type EmployeeStatus = "Pending" | "Active" | "Suspended" | "Locked" | "Disabled" | "Offboarded";
export interface EmployeeDirectoryItem { employeeId: string; email: string; firstName: string; lastName: string;
  status: EmployeeStatus; departmentId: string | null; lastActivationSentAt: string | null; }
export interface CreateEmployeeInput { email: string; firstName: string; lastName: string; departmentId: string | null; }
export interface UpdateEmployeeInput { firstName; lastName; departmentId: string | null; email }
```
- `KNOWN_DEPARTMENTS` in `features/draft-activation/departments.ts` hard-codes the three department Guids with `key`/`label`. `validation.ts` hard-codes `WORK_EMAIL = /^[^\s@]+@a-square\.org$/i` and first/last-name rules. `ACTIVATION_RESEND_MS = 5 * 60 * 1000` in `api.config.ts`.
- **Employment Portal itself has no page.** `API_PATHS.employment.*` (13 routes) is declared and used by nothing. The `employees` route renders the static mock (section 1).
- `API_PATHS.employees.*` and `API_PATHS.authorization.*` are declared too.

### C. The gap
- **Routes that no longer exist** (confirmed absent from the Host's route table and OpenAPI): `GET /api/v1/employees`, `POST /api/v1/employees`, `PUT /api/v1/employees/{id}`, `POST /api/v1/employees/{id}/suspend|reactivate|offboard`, and all of `/api/v1/authorization/employees/{id}/roles|permissions`. Also `GET /api/internal/v1/departments` (the backend has only `/api/internal/v1/departments/{id}/services`, `/service-catalog…` and `/services/{id}…`) and `/api/v1/content`.
- **Real equivalents:** list → `GET /api/v1/employment/employees` (CEO only); create → `POST /api/v1/employment/employees` (a different body: `employeeNumber`, `displayName`, `workEmail`, `hiredAt`, `jobTitle`, `initialRoleAssignments`, `reason`, plus two required headers); suspend/offboard → `deactivate`; reactivate → `reactivate` (needs `jobTitle`, `roleAssignments`, `reason`); role assign/revoke → `…/roles`, `…/roles/{roleCode}/revoke`. For **"send activation e-mail" there is no production route** (see D).
- **`EmployeeStatus` is wrong.** Backend: `PendingOnboarding | Active | Deactivated`. `parseEmployeeStatus` throws `"Employee status was not recognized."` for `PendingOnboarding` and `Deactivated`, and its numeric fallback table (`STATUS_BY_NUMBER`) also has the wrong order and members. This parser is used by `GET /api/v1/me` (`parseCurrentEmployee`). `AuthGate` (`shared/providers/AuthProvider.tsx`) wraps `api.session.me()` in a bare `catch` that runs `window.location.replace(HUMAN_IDENTITY_LOGIN_URL)`, so a `/me` response with status `PendingOnboarding` or `Deactivated` throws in the parser and sends the user to the login page.
- **Name model is wrong:** the backend stores one `displayName`; `firstName`/`lastName` are only a derived split in `/me` (`GetCurrentEmployeeHandler`). Create takes `displayName`, not first/last.
- **Missing required create fields** in the frontend form: `employeeNumber`, `hiredAt`, `jobTitle`, `reason`; the two headers are never sent.
- **Department labels differ:** frontend "IT" / "Event Planning" vs backend display names "IT Solutions" / "Events". Ids match the backend seed.
- `lastActivationSentAt` has no backend field on any employee DTO. The 5-minute resend rule exists server-side, so the client-side timer only duplicates it.
- `EmployeeDirectoryItem.departmentId` (one Guid) vs `currentDepartmentId` plus `activeRoleCodes`.

### D. What's missing entirely (backend)
- **No production endpoint creates an activation or sends the activation e-mail.** The one route that does (`POST /api/v1/activation/{id}`) is Development-only and anonymous. Nothing in Employment Portal calls into `ICreateActivation` (the only referrers are the Development controller, its handler and DI registration). Employment `activate` is an employment-lifecycle transition (its DTO carries `ActivatedAt` and `HasActiveIdentityCredential`), not the e-mail step.
- No endpoint lists or reads a departments list for Organization (roles/departments picker data). The Employment DTOs return `currentDepartmentId`/`code` only.
- Production worker rows and their bootstrap were also flagged missing earlier (F11 in `AUTH_ECOSYSTEM_MAP.md`); that is separate from this page.

---

## 6. Submissions review screen

### A. Backend reality
Everything under `Website/Submissions` is **public and write-only**, plus one public settings read:

| Method | Route | Auth |
|---|---|---|
| POST | `/api/v1/career-opportunities/{slug}/applications` | `[AllowAnonymous]`; `Idempotency-Key` (Guid) and `X-ASQ-Turnstile-Token` headers; multipart CV. |
| POST | `/api/v1/service-requests` | `[AllowAnonymous]`; same two headers; attachments. |
| POST | `/api/v1/meeting-bookings` | `[AllowAnonymous]`; `Idempotency-Key`; `AcceptMeetingBookingRequest`. |
| GET | `/api/v1/submission-settings` | `[AllowAnonymous]`. |
| GET | `/api/v1/career-opportunities`, `/{slug}` | `[AllowAnonymous]` (public listing of opportunities, not applications). |

The application layer contains only `Accept*` handlers, `GetSubmissionSettings`, and the service-catalog management. **There is no list, get, search, status-change, assign, note, attachment-download or CV-download route, handler or query for career applications, service requests or meeting bookings.**

What does exist in the domain (data only):
- `CareerApplication`: `Id, ReferenceCode, IdempotencyKey, RequestFingerprint, OpportunityId, ApplicantName, Email, Phone?, CoverNote?, SecurityStatus, BusinessStatus?, long WorkflowVersion, PrivacyConsentAt, PrivacyPolicyVersion, CreatedAt`; `CvFile`; `CareerApplicationStatusHistory`.
- `ServiceRequest` (+ attachments, status history) with `long WorkflowVersion`; `MeetingBooking` (+ status history).
- Status vocabularies: career `Submitted|UnderReview|Shortlisted|Accepted|Rejected`; service request `Submitted|Assigned|InReview|NeedsInformation|Accepted|Rejected|Closed`; meeting booking `Submitted|Confirmed|Rescheduled|Cancelled|Completed`; security `PendingScan|Clean|SecurityRejected|ScanFailed`.
- The only writers of `BusinessStatus` are the initial set to `Submitted` (in the accept handlers and after a clean attachment scan) and `null` while scanning/rejected. **Nothing moves a submission to any later status.**
- `WorkflowVersion` is a **`long`**, not a Guid.

### B. Frontend current state
- **Does not exist.** No submissions route, page, component, type or API path. The sidebar (`Workspace.tsx:17-24`) has `careers`, `services`, `vendors`, `content`, `website-management`; `careers`/`services`/`content` render one placeholder panel (`FeaturePage.tsx:1068-1090`: "Manage Workspace Content … This module is active and connected to the A Square core system."). That sentence is false: nothing is connected.

### C. The gap
Nothing on the frontend to compare against.

### D. What's missing entirely
- **Backend (blocks Step 2 for this screen):** any read or review API for the three submission types; any status-transition API; any authorization rule for who may review; any way to fetch a CV or attachment for a reviewer; a browser-visible concurrency token (the internal `WorkflowVersion` is `long` and is not exposed).
- **Frontend:** the screen, types, route and nav entry, and a client.

---

## 7. Public-site CMS editing (launch-day requirement)

### A. Backend reality
Four controllers, all `[Authorize]` + `CmsContentAuthorizationFilter`: **only the CEO or a global Administration role may call them** (403 `ProblemDetails`, `title` = `Forbidden`, "Website content editing requires CEO or global Administration."; 401 if unauthenticated).

| Method | Route |
|---|---|
| GET | `/api/v1/cms/home/draft`, `/company/draft`, `/contact/draft`, `/departments/{publicRouteKey}/draft`, `/contact/channels/{channelId}/draft` (creates the draft if none exists) |
| PATCH | `/api/v1/cms/home`, `/home/blocks/{blockKind}`, `/company`, `/company/values/{valueId}`, `/contact/sections/{sectionKind}`, `/contact/channels/{channelId}`, `/departments/{publicRouteKey}`, `/departments/{publicRouteKey}/features/{featureId}` |
| POST | `/api/v1/cms/{home\|company\|contact}/publish`, `/departments/{publicRouteKey}/publish`, `/contact/channels/{channelId}/publish` |

Requests (`CmsFieldUpdateRequest` / `CmsPublishRequest`):
```json
{ "field": "string", "value": "string|null", "draftRevisionId": "uuid", "expectedRowVersion": "uuid" }
{ "draftRevisionId": "uuid", "expectedRowVersion": "uuid" }
```
One field is updated per PATCH. Field names accepted by the store (case-insensitive): `badge, bookingDescription, bookingTitle, ctaLabel, definition, description, heroBody, heroHeadline, label, leadershipParagraph, listingBody, listingTitle, name, shortDescription, story, subtitle, summary, tagline, title, url, value, vision`. Block and section PATCHes send `value ?? ""`.

Draft responses (each carries `RootId`, `DraftRevisionId`, `RowVersion`, all Guids): `CmsHomeDraftDto(HeroHeadline?, HeroBody?, Blocks[CmsHomeBlockDraftDto(Id, BlockKind, Title, Description, DisplayOrder)])`; `CmsCompanyDraftDto(Name, Tagline, Definition, Story, Vision?, Values[(Id, Title, Description, DisplayOrder)])`; `CmsContactDraftDto(Sections[(Id, SectionKind, Badge, Title, Subtitle, CtaLabel?, BookingTitle?, BookingDescription?, DisplayOrder)])`; `CmsContactChannelDraftDto(ChannelType, Label, Value, Url?, CanonicalChannelKey?, DisplayOrder)`; `CmsDepartmentDraftDto(PublicRouteKey, Name, Summary, Description, Tagline, ShortDescription?, ListingTitle?, ListingBody?, LeadershipParagraph?, Features[(Id, Title, Description?, DisplayOrder)])`.

Error mapping (`CmsActionResults`): 401, 403, 404, 409 (with `extensions.conflict = { rootId, draftRevisionId, rowVersion }`), 422 validation, 400 otherwise. Concurrency is **two Guids on every write**: `draftRevisionId` and `expectedRowVersion`. Public reads are `GET /api/v1/home|site|contact|departments[/{slug}]|legal-documents/{kind}` (anonymous).

### B. Frontend current state
- `content` page: the placeholder panel described in section 6 (no editing UI, no API).
- `website-management` page: `WebsiteManagement.tsx` renders a hard-coded array:
```ts
const sites = [ { name: "Main Website", domain: "asquare.co", status: "Live", modules: ["Homepage","Services","Careers","Contact"] },
                { name: "Client Portal", domain: "portal.asquare.co", status: "In development", modules: [...] } ];
```
  Its own subtitle says "Backend connections can be added later." It has no relationship to the CMS routes.
- `API_PATHS.cms.*` (home, company, contact, department, channels, publish, drafts) is declared in `api.config.ts` and **used by nothing**. `API_PATHS.content.management = "/api/v1/content"` also does not exist on the backend.

### C. The gap
- **Calls nothing.** The declared `cms` paths match backend routes; they are unreferenced. No editing UI, no draft/version types, no publish flow, no handling of the two-Guid concurrency or the 409 conflict body.
- Nav/role gating is wrong for this feature: the backend allows only CEO or global Administration; the frontend's `Role` set (`ADMIN | MANAGEMENT | …`) cannot express it, and the client cannot learn the caller's role (section 0).

### D. What's missing entirely (backend)
- **No CMS list endpoint for contact channels.** Draft/patch/publish need a `channelId`, but the CMS draft for contact returns sections only, and the public `SiteContactChannelDto` starts at `ChannelType` and carries no id. Nothing found returns channel ids.
- No CMS endpoint lists department route keys; the public `GET /api/v1/departments` is the only listing found.
- No endpoint returns the caller's role, so the UI cannot decide whether to show the editor.
- No add/remove/reorder for blocks, values, features, channels or sections; only field edits on existing items.

---

## 8. Cross-cutting: row-version / concurrency

### A. Backend reality
- **Every concurrency token the backend sends or accepts from a browser is a Guid string**, never a number: `RowVersion` on 12 domain entities (`public Guid RowVersion`), surfaced in the DTOs above.
- **The request field name is not uniform.** Body `rowVersion` (Profiles, Tasks incl. per-assignment, Calendar, MeetingDetails, Files metadata/lifecycle, Vendors, Employment); multipart field `rowVersion` (Files replace); `expectedRowVersion` **plus** `draftRevisionId` (CMS); `expectedVersion` (Services catalog/service commands, e.g. `SaveServiceCatalogDraftCommand(Guid ExpectedVersion, …)`); query `expectedVersion` (Chat message delete, `uuid`). No `If-Match`/ETag anywhere.
- Parsers reject a non-string, non-UUID, or empty-Guid `rowVersion` with 400 (`"rowVersion must be a UUID string."` / `"…nonempty UUID."`). A stale token returns **409**.
- The only `long` version fields are internal and never returned to browsers: `WorkflowVersion` (career applications, service requests), `AuthenticationVersion`/`BoundAuthenticationVersion` (Identity). `SchemaVersion` (`int`) exists on content/service revisions and is not a concurrency token.

### B/C. Where the frontend breaks (confirmed by grep for `rowVersion|expectedVersion|If-Match|etag` across `frontend/src`)
- The frontend does **not** send numeric row versions anywhere: there is no code path that sends any version except the unused `ProfilePatchInput.rowVersion: string`. The reported numeric behaviour is only this leftover in the parser: `profiles.parse.ts:89-96` accepts a `number` and calls `String(...)` (and does not use `requireGuid` for it, unlike `employeeId`).
- **No mock/UI type carries a version at all** (`User`, `Task`, `Project`, `Meeting`, `Vendor`, `UploadedFile`, `AdminAccount`, `CalendarEvent`), so once these pages are wired, every mutation would go out without the required token and fail with 400 `"rowVersion is required."`.
- No client helper exists for the different field names above (CMS `expectedRowVersion` + `draftRevisionId`; Services `expectedVersion`; Chat query `expectedVersion`; Files multipart `rowVersion`), and no code handles 409 (there is no conflict handling or refetch path in `api.client.ts`, which handles only 401).
- `Meeting.displayOrder`, `Vendor`, etc. are not version fields; nothing else numeric stands in for a version.

### D. Missing
- Nothing missing on the backend for concurrency itself; the field-name differences are the backend's real contract.

---

## 9. Cross-cutting: "already authenticated" redirect (F8)

### A. Backend reality
The Human Identity worker (not the .NET Host) produces the URL:
- `GET /api/auth/session` (`session.controller.ts`): if `hasValidIdentityAccess(cookie)` it responds `{ result: "AUTHENTICATED", continueUrl: getMfaChallengeUrl() }`.
- `POST /api/auth/login` (`login.controller.ts`): the same check first, then `{ result: "ALREADY_AUTHENTICATED", continueUrl: getMfaChallengeUrl() }`.
- `getMfaChallengeUrl()` (`worker/src/infrastructure/config/env.ts`) returns `${MFA_FRONTEND_ORIGIN or http://localhost:3001}/challenge`.

So for a user who **already holds a valid `identity_access` session**, the worker's `continueUrl` is the MFA challenge page (`:3001/challenge`), not the app. The app's origin is defined elsewhere: MFA frontend `MAIN_FRONTEND_URL` (`NEXT_PUBLIC_MAIN_FRONTEND_URL`, default `http://localhost:3002`), Host `Identity__InternalFrontendOrigin` (`http://localhost:3002`), MFA worker `MAIN_FRONTEND_URL`. **The Human Identity worker has no setting for the app's URL.** Verified live: the round-trip script printed `AUTHENTICATED continueUrl=http://localhost:3001/challenge` and `ALREADY_AUTHENTICATED continueUrl=http://localhost:3001/challenge` for a fully signed-in cookie.
- `worker/tests/integration/http/session.spec.ts` asserts `MFA_CHALLENGE_URL = 'http://localhost:3001/challenge'` as the expected `continueUrl`, so the test encodes this behaviour.

### B. Frontend current state
Human Identity frontend `features/auth/hooks/useLogin.tsx`: on mount it calls `readAuthSession()`; if `result === "AUTHENTICATED"` it does `window.location.assign(session.continueUrl)` (line 44). On submit, `ALREADY_AUTHENTICATED` does `window.location.assign(response.continueUrl)` (line 73). Types: `continueUrl: string` in `login.types.ts:13` and `session.types.ts:3`. The frontend trusts the value it is given.

### C. The gap
- A signed-in user who opens `:3000/login` is sent to `:3001/challenge`. That page is the MFA code entry; it is driven by an `mfa_pending` cookie that a fully signed-in user does not have. The user therefore never reaches the app from that redirect.
- The frontend is doing what the API tells it; the wrong destination is produced by the worker's `getMfaChallengeUrl()` for a case that is not an MFA challenge. (The earlier Phase 3 fix changed which variable builds this URL, from `MFA_WORKER_ORIGIN` to `MFA_FRONTEND_ORIGIN`, but not the fact that the destination is `/challenge`.)

### D. Missing
- The Human Identity worker has no configuration for the main app origin, so it currently has nothing to return for the signed-in case.

---

## Appendix: adjacent screens found while auditing

- **Vendors.** Backend `/api/v1/vendors` (GET list, GET id, POST, `PUT /{id}` full update, `POST …/archive|restore`), `VendorDetailDto(Id, DisplayName, Category, Description?, Address?, InternalNotes?, Status, IsArchived, CreatedByEmployeeId, CreatedAt, UpdatedAt, ArchivedAt?, ArchivedByEmployeeId?, Guid RowVersion, Contacts[], ServiceOfferings[], Links[])`; `Status` = `Active | Inactive`. Frontend `Vendor { id; name; category; description; notes; status: 'Active'|'Inactive'; contact?; phone?; location? }` is static mock (`FeaturePage.tsx:72`); `API_PATHS.vendors.*` unused. Mismatches: `name` vs `displayName`, `notes` vs `internalNotes`, `location` vs `address`, single `contact`/`phone` vs `contacts[]` with `phoneNumber`.
- **Services (internal catalog).** Backend `Organization/DepartmentServicesController` under `/api/internal/v1/departments/…` (drafts, publish, archive, restore, unpublish) with `expectedVersion` Guids. Frontend `services` is the placeholder panel; `departments.internal = "/api/internal/v1/departments"` has no matching backend route.
- **Chat.** Backend `/api/internal/v1/chat/*` (18 routes, typed in OpenAPI incl. `ChatConversationType`/`ChatMembershipRole` string enums). Frontend chat is `initialChatMessages` mock in `Workspace.tsx`; `API_PATHS.chat.*` unused. `ChatMessage { sender: string; text; attachedFile?; timestamp: string }` shares nothing with `ChatMessageDto`.
- **Staff directory.** `GET /api/internal/v1/staff` returns `{ items[{employeeId, displayName}], page, pageSize, totalCount, totalPages }`; unused.
- **Careers (internal).** No internal careers-management route exists; only the public listing and apply routes (section 6).
- **Admin accounts.** `AdminAccount { id; email; status: 'pending'|'verified'; createdAt }` mock; no matching backend concept. Backend credential administration is `POST /api/v1/credentials/{employeeId}/suspend|restore`, `POST /api/v1/mfa/{employeeId}/disable|recovery-codes`, `POST /api/v1/passwords/{employeeId}/change`, `POST /api/v1/sessions/employees/{employeeId}/revoke-all`, none of which the frontend references.
- **Current user in the workspace is mock.** `Workspace.tsx:68` `useState<User>(users[0])` ("Salsaabiel Derbas", role `ADMIN`); the real `AuthGate` calls `api.session.me()`, and the only consumer of that result is `Topbar/AccountMenu` (`useCurrentEmployee`); the workspace pages do not read it.
- **Topbar search / dashboard** use `shared/data/mock-data.ts` and `features/dashboard/data/workspace.data.ts` (a second, divergent copy of the same mock arrays).

---

## Generated OpenAPI / TypeScript types

- **The pipeline exists but nothing consumes it.** `frontend/package.json` has `"api:types": "openapi-typescript ../.openapi/openapi.json -o src/shared/lib/api/types/generated/schema.ts"`. `.openapi/` and `frontend/src/shared/lib/api/types/generated/` are both **gitignored and absent** in this checkout. `openapi-typescript` is listed in `devDependencies` (`^7.13.0`) but is **not installed** in `frontend/node_modules`. No file in `frontend/src` imports anything from `generated`.
- **Generated types would cover little.** The document has 55 schemas: Chat (`Chat*`), Services (`InternalService*`, `*ServiceCommand`), Staff (`StaffDirectory*`), CMS (`CmsFieldUpdateRequest`, `CmsPublishRequest`), Identity request bodies (`EstablishBrowserSessionRequest`, `RefreshSessionRequest`, MFA/password/activation requests), `AcceptMeetingBookingRequest`, `ProblemDetails`. There are **no schemas** for Profiles, Calendar, MeetingDetails, Tasks, Files, Vendors, Employment, or `/me` (section 0), so those can only be typed from the C# records quoted in this file.

### Hand-written types that duplicate or conflict with the backend
Every one of these is hand-written and is either wrong or a copy of something the backend defines:

| File | What it hard-codes | Backend truth |
|---|---|---|
| `shared/lib/api/types/employees.types.ts` | `EmployeeStatus` = `Pending|Active|Suspended|Locked|Disabled|Offboarded`; `EmployeeDirectoryItem`, `CreateEmployeeInput`, `UpdateEmployeeInput` | `EmploymentStatus` = `PendingOnboarding|Active|Deactivated`; no such DTOs (routes deleted) |
| `shared/lib/api/parsers/employees.parse.ts` | `STATUS_BY_NUMBER` and `parseEmployeeStatus` | same as above; also used by `/me` |
| `shared/lib/api/types/session.types.ts`, `parsers/session.parse.ts` | `CurrentEmployee` (`employeeId: string`) | `CurrentEmployeeResponse(Guid EmployeeId, Email, FirstName, LastName, Status)`; matches except Guid check and status set |
| `shared/lib/api/types/profiles.types.ts`, `parsers/profiles.parse.ts` | Profile types | match the backend; numeric `rowVersion` tolerated |
| `shared/types/workspace.types.ts` | `Role`, `DepartmentId`, `TaskStatus`, `ProjectStatus`, `MeetingStatus`, `Department`, `Skill`, `User`, `Task` (`priority: 'High'|'Medium'|'Low'`), `Project`, `Meeting`, `Vendor`, `UploadedFile`, `AdminAccount`, `ChatMessage` | see sections 1–5 and appendix; none match |
| `shared/config/roles.config.ts` and `shared/config/workspace.config.ts` | `roleLabel` for `ADMIN|MANAGEMENT|DEPARTMENT_MANAGER|EMPLOYEE|FREELANCER` (duplicated in two files) | `CEO|Administration|HeadOfDepartment|Employee` |
| `shared/config/departments.config.ts` and `shared/config/workspace.config.ts` | `departments` (`marketing|it|events`, names, colors) (duplicated) | Guid ids; display names "IT Solutions", "Marketing", "Events" |
| `features/draft-activation/departments.ts` | `KNOWN_DEPARTMENTS` (correct Guids, wrong keys/labels) | `WellKnownDepartmentIds`; seeded rows |
| `features/draft-activation/validation.ts` | `@a-square.org` regex, name rules, first/last split | backend stores `displayName`; no first/last |
| `shared/lib/api/api.config.ts` | `ACTIVATION_RESEND_MS = 5 * 60 * 1000`; `API_PATHS` (see below) | `IdentityDurations.ActivationResend` = 5 min |
| `features/dashboard/components/CalendarPage/CalendarPage.tsx` | `CalendarEvent`, `departmentNames`, hard-coded events | `CalendarEntry*Dto` |
| `features/dashboard/components/FeaturePage/FeaturePage.tsx` | `TaskDraft`, `ProjectDraft`, `EmployeeDraft` | see sections 1–3 |
| `shared/data/mock-data.ts`, `features/dashboard/data/workspace.data.ts` | two divergent copies of the mock users/tasks/projects/meetings/vendors | none |
| `shared/types/topbar.types.ts` | `SearchKind = "Task"|"Project"|"Employee"|"Meeting"|"Vendor"` | no search endpoint exists |

`API_PATHS` entries that point at **routes the backend does not have:** `employees.*` (all 6), `authorization.*` (all 3), `departments.internal` (root), `content.management`. `API_PATHS` entries that match real routes but are used by nothing: everything except `session.*`, `employees.*` (the deleted ones), `activation.send` and `profiles.*`.

The Human Identity and MFA frontends carry their own hand-written types for worker responses (e.g. `login.types.ts` with `result: "MFA_REQUIRED"`, `continueUrl`); those mirror the workers' contracts, not the Host's, and were not audited field-by-field here.

---

## Summary of scoping

**Zero wiring (calls nothing, static or placeholder):** Profiles page, Calendar, Projects, Tasks, Files, Meetings/MeetingDetails, Vendors, Careers, Services, Content (CMS), Website management, Admin accounts, Chat, Employment Portal (no page), Submissions review (no page).

**Partial or broken wiring:**
- Draft-activation screen: real API code, **unrouted**, three calls: two to deleted routes and one to a Development-only route.
- `AuthGate` → `GET /api/v1/me`: works for an `Active` employee (verified in a real browser); `parseEmployeeStatus` throws for `PendingOnboarding`/`Deactivated`, and `AuthGate` turns any `me()` failure into a redirect to login.
- Session establish, refresh and logout (`api.client.ts`): work (verified earlier).
- Typed Profiles client: correct but has no UI.

**Backend gaps that block Step 2 regardless of frontend work:**
1. No endpoint returns the caller's role/permissions (needed for nav and CMS/Employment gating).
2. No Projects resource (progress, manager, team, status).
3. No Submissions list/read/review/transition API (and no CV/attachment retrieval for reviewers).
4. No production route to create an activation / send the activation e-mail (only the Development-only anonymous route).
5. No CMS-side way to discover contact-channel ids (and no department-key listing beyond the public one).
6. Profile fields the mock UI shows (`points`, `leave`, `skills`) exist nowhere in the backend.
7. OpenAPI carries no schemas for Profiles, Calendar, Tasks, Files, Vendors, Employment or `/me`, so generated types cannot cover them.


---

# POST-PARALLEL VERIFICATION: Tasks A (Submissions review), B (Activation email), C (CMS contact channels)

Branch `integration/internal-system`. Verification only. Nothing was committed.

## VERDICT: GO for starting frontend linking

Reasoning: no collision, the clean build is green, and all 13 test projects pass together. The three gaps this was meant to close are closed and exercised by tests. Two items need a decision or a small fix, listed at the end. Neither blocks starting the Submissions or CMS frontend work. The first one blocks only the "activation email was not sent" warning in the hire UI.

## 1. Shared-file overlap: PASS (only Task A touched the three files)

`git diff` of the three Persistence files shows exactly Task A's change and nothing from B or C:

| File | Diff |
|---|---|
| `SharedAuditEventWriter.cs` | +1 `using ...Submissions.Domain`, +1 `else if (ModuleCode == SubmissionsAuditCodes.ModuleCode)` branch calling `SharedAuditSubmissionsSnapshotValidator` |
| `InternalPersistenceExtensions.cs` | +1 `using ...Submissions.Application.Ports`, +1 `AddScoped<ISubmissionAuditWriter, DatabaseSubmissionAuditWriter>()` |
| `A.Square.InternalSystem.Persistence.csproj` | +1 `ProjectReference` to `Submissions.Application` |

- **Correction to Task A's report:** it listed the `SharedAuditEventWriter.cs` change as "one else-if branch"; the diff also has one `using` line. Trivial, nothing hidden.
- **Task B** touched only EmploymentPortal files and the test factory. **Task C** touched only `Website/Cms` files.
- **Result:** no collision, no lost edit.

## 2. Cross-check of every changed file: PASS with pre-existing oddities

Attribution below is inferred from module folders, because I do not have B's and C's own file lists.

**Task A (Submissions review)**
- Modified: 2 Submissions files (`Submissions.Api.csproj`, `WebsiteSubmissionsInfrastructureExtensions.cs`) and 3 Persistence files.
- Added: 9 files under `Website/Submissions`, 2 under Persistence, and the test `SubmissionReviewApiTests.cs`.

**Task B (Activation email)**
- Modified: `EmploymentPortalModuleExtensions.cs`, `EmploymentPortal.Infrastructure.csproj`, `EmploymentPortalInfrastructureExtensions.cs`, `EmploymentPortalApiTests.cs`, `InternalSystemWebApplicationFactory.cs`.
- Added: `EmploymentPortalActivationDispatcher.cs`, `IdentityActivationDispatcher.cs`.

**Task C (CMS contact channels)**
- Modified: `CmsContactController.cs`, `ContactCommands.cs`, `CmsDraftDtos.cs`, `IWebsiteCmsStore.cs`, `WebsiteCmsStore.cs`, `WebsiteCmsInfrastructureExtensions.cs`.
- Added: `CmsContactChannelsApiTests.cs`.

**Overlaps:** none. No file is claimed by two tasks.

**Over-reported:** none. Every claimed file has a real diff.

**Changes none of the three tasks own:**
- `docs/.../TASK4_REPORT.md` shows ` M`. This was already modified in the session-start git status, so it predates A/B/C. The diff is damaged: it deletes a line and cuts a sentence mid-word ("...with the"). Looks accidental. **Do not commit it as is.**
- `src/backend.txt` is deleted (` D`), also in the session-start status.
- `CLAUDE.md` and `STEP2_AUDIT.md` are untracked, also in the session-start status. Now that this section is appended, `STEP2_AUDIT.md` is also a modified file.
- `src/Modules/Website/Submissions/submissions.txt` (an untracked tree listing) was present earlier in this session and is **now gone**. Nothing from A/B/C would delete it, and I did not touch it. It is scratch, so low impact, but it is unexplained.

## 3. Clean full solution build: PASS

- `dotnet clean` then `dotnet build A.Square.InternalSystem.slnx` finished with **0 errors and 0 warnings**. No warnings at all, so nothing is new.
- The "61 pre-existing import-ordering warnings" from Phase 2 do not appear in this build.
- **The first attempt failed** with about 67 transient `CS0006` / `MSB3030` "file not found" errors. The cause was a race with the Cursor IDE language servers (Roslyn LS and DotRush), which were running against the same tree while `clean` ran. After `dotnet build-server shutdown` and a fresh clean, the build passed. The source does not cause it, but expect it again if the IDE analyzers run during a clean build.

## 4. Full test suite, each project run directly with `dotnet test tests/<Project>`: PASS (13 of 13)

| Project | Total | Passed | Failed | Skipped |
|---|---|---|---|---|
| ArchitectureTests | 26 | 26 | 0 | 0 |
| Bootstrap.Cli.UnitTests | 21 | 21 | 0 | 0 |
| Calendar.UnitTests | 108 | 108 | 0 | 0 |
| Employment.UnitTests | 3 | 3 | 0 | 0 |
| EmploymentPortal.UnitTests | 37 | 37 | 0 | 0 |
| FileStorageTests | 10 | 10 | 0 | 0 |
| FilesRepository.UnitTests | 37 | 37 | 0 | 0 |
| FunctionalTests | 401 | 400 | 0 | 1 |
| MeetingDetails.UnitTests | 27 | 27 | 0 | 0 |
| PostgreSqlIntegrationTests | 314 | 313 | 0 | 1 |
| Profiles.UnitTests | 42 | 42 | 0 | 0 |
| TaskManagement.UnitTests | 21 | 21 | 0 | 0 |
| VendorDirectory.UnitTests | 100 | 100 | 0 | 0 |

The two skips are the real-ClamAV tests, which need a live clamd: `FilesRepositoryApiTests.Production_host_uploads_and_rejects_eicar_through_a_real_clamd` and `ClamAvScannerTests.Real_clamd_accepts_clean_content_and_rejects_the_eicar_test_file`. Neither relates to A/B/C.

**ArchitectureTests:**
- The rule that only `Persistence` and `Organization.Infrastructure` may reference `ISharedAuditEventWriter` passes with the rule file unmodified.
- Task A's `ISubmissionAuditWriter` port lives in `Submissions.Application`, and its implementation `DatabaseSubmissionAuditWriter` lives in central Persistence, the same pattern as `IIdentityAuditWriter`.
- `Submissions.Infrastructure` does not reference the shared writer, so the rule was not weakened.

**FunctionalTests, together in one host run:** `SubmissionReviewApiTests` 19 of 19, `CmsContactChannelsApiTests` 3 of 3, `EmploymentPortalApiTests` 21 of 21 (includes B's 3 new tests).

**PostgreSqlIntegrationTests:** 313 passed, 1 skipped (ClamAV).

## 5. Route and endpoint collision check: PASS

| Task | New route | Auth |
|---|---|---|
| A | `GET /api/v1/submissions/{career-applications\|service-requests\|meeting-bookings}` (list) | authenticated active employee |
| A | `GET .../{id:guid}` (get, with status history) | same |
| A | `POST .../{id:guid}/status` | same |
| A | `GET /api/v1/submissions/career-applications/{id}/cv` | same |
| A | `GET /api/v1/submissions/service-requests/{id}/attachments/{attachmentId}` | same |
| B | `POST /api/v1/employment/employees/{employeeId:guid}/activation` (resend) | CEO only |
| C | `GET /api/v1/cms/contact/channels` | CEO or global Administration, via the CMS filter |

- **A vs existing routes:** the existing public routes `POST /api/v1/meeting-bookings` and `POST /api/v1/service-requests` use a different prefix (`/submissions/`), so nothing is shadowed.
- **B vs existing routes:** it sits beside `/activate` (a different literal). The Development-only `POST /api/v1/activation/{employeeId}` is a different path.
- **C vs existing routes:** `GET channels` (literal) versus `GET channels/{channelId:guid}/draft` and the PATCH and publish routes under `channels/{channelId:guid}`, which are different shapes and verbs.
- **A/B/C among themselves:** they share no prefix or route template.
- **Anonymous surface:** unchanged. `EndpointAuthorizationArchitectureTests` (approved anonymous list) passes, and every new endpoint carries explicit authorization.

## 6. Shared test infrastructure: PASS

- `InternalSystemWebApplicationFactory.cs` was modified only by Task B. The diff has three parts: `using A.Square.InternalSystem.Email`, a public `Emails` property, and a `RecordingEmailSender` registered through `RemoveAll<IEmailSender>()` plus a singleton.
- Neither A nor C touched it. Task A's tests add no factory members and reuse `WithVerifiedIdentity`.
- Because it replaces `IEmailSender` for every derived host, it is a global change. The full run of 401 FunctionalTests, including all unrelated suites (Identity, MFA, Calendar, Files, Chat, CORS, OpenAPI, endpoint-authorization), passes, so no behavior change in other tests.

## 7. Leftover or incomplete work: PASS

- I searched all 31 changed or new `.cs` and `.csproj` files for `TODO`, `FIXME`, `HACK`, `Console.Write`, `Debugger` and commented-out code. There are no hits, apart from `"HACK-1"` in `EmploymentPortalApiTests.cs`, which is pre-existing test data (an employee-number payload), not a marker.
- No partially-resolved build-fix residue was found. Untracked files are exactly the intended source files plus `CLAUDE.md` and `STEP2_AUDIT.md`.
- Task A's tests write to a temporary storage folder and delete it in `finally`.
- The only stray is the deleted `submissions.txt` (section 2).

## 8. The specific gaps: CLOSED (proved by tests in this combined tree)

**Activation email (B):**
- `POST /api/v1/employment/employees` returns `X-Activation-Email: Sent` and sends exactly one email to the new employee.
- A replay of the same request sends no second email and carries no header.
- If the provider fails, the hire still succeeds, the header is `NotSent`, and the resend route later delivers exactly one email.
- The resend route is CEO-only, and only for a pending employee.
- The tests use a recording `IEmailSender`, not real Resend, so live delivery through Resend is not exercised here.

**Submissions (A):**
- List filters by status and date range and paginates.
- Get returns full history.
- A status change writes the history row, the business status, the `workflowVersion` bump and a Shared Audit event in one transaction. A stale version or an unchanged status returns 409.
- Downloads stream the CV or attachment from the shared object store.
- Anything not scanned clean returns 404 from list, get, status change and download.
- Meeting bookings have list, get and status change (no attachment).

**CMS contact channels (C):**
- `GET /api/v1/cms/contact/channels` returns real channel ids with `rowVersion`, `isPublished` and `hasActiveDraft`.
- The test drives the existing draft, PATCH and publish routes using an id taken from that list, and confirms unpublished draft edits do not leak into the list's published content.
- It requires authentication.

## Items to fix or decide (none block starting frontend work)

1. **CORS does not expose `X-Activation-Email` (backend, small).** `InternalCorsPolicyProvider` sets `WithOrigins`, `WithMethods`, `AllowAnyHeader` and `AllowCredentials`, with no `WithExposedHeaders`. The frontend runs cross-origin (`:3002` to `:8080`, and `next.config.mjs` has no rewrites), so browser code cannot read that header. Add `WithExposedHeaders("X-Activation-Email", "X-Correlation-Id")` to the CORS policy before building the "email not sent, resend" UI. The header itself is proven server-side in tests.
2. **`docs/.../TASK4_REPORT.md` diff is damaged (pre-existing).** Restore it from `HEAD` or fix it by hand before any commit. Do not commit the current diff.
3. **`src/backend.txt` deletion and the vanished `submissions.txt` are unexplained.** Confirm the `backend.txt` deletion is intended before committing. `submissions.txt` was scratch.
4. **Task A's audit design.** Status changes write audit through `ISubmissionAuditWriter` in Persistence, the same pattern as Identity. That needed three small edits in shared Persistence files (section 1). They are reconciled here and safe to commit together with Task A.
5. **Suggested commit grouping, not done:** commit A, B and C separately by explicit file lists (from section 2). Leave out `TASK4_REPORT.md`, `backend.txt`, `CLAUDE.md` and this `STEP2_AUDIT.md` addition unless you want them included.
