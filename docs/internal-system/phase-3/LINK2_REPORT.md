# Link 2: Calendar + Tasks + Files on real APIs

Branch: `integration/internal-system` (nothing committed, nothing staged).
Checks run: `tsc --noEmit` clean, `next build` OK (19 routes), `npm test` 7/7. **Not exercised against a running backend** (none was up), so no live request has been made yet.

## Frontend structure change (requested mid-task)
The frontend tree of `origin/fix/frontend-modification` was copied over `frontend/` (files only, no git merge, no branch switch).
- Taken from the branch: everything under `frontend/src` plus `tailwind.config.ts` (route group `app/(workspace)/...`, `features/{work,calendar,files,people,management,departments,services}`, new shared UI kit, `WorkspaceLayout`).
- Kept from this branch (the other branch lacks them): `shared/lib/api/**`, `AuthProvider`/`AppProviders`/`sessionCheck`, `useSignOut`, `auth.config`, `features/{auth,employment-portal,draft-activation}`, `app/employment-portal`, `package.json`, `next.config.mjs`, `tsconfig.json`.
- `app/layout.tsx`: merged, `AppProviders` (auth gate) wraps the branch's `Providers`.
- Deleted (old structure): flat routes `app/{tasks,files,calendar,projects,meetings,employees,vendors,...}`, `features/pages/**`, `features/dashboard/components/{Workspace,FeaturePage,WebsiteManagement}`, `shared/data/mock-data.ts`, `shared/components/Dashboard.tsx`, `features/calendar/components/Dashboard.tsx`, `shared/components/ui/index.tsx`. **`FeaturePage.tsx` is gone.**
- `ContactHero` and `ServiceRequestPage` (unrouted stubs) now render `<Dashboard />` instead of the removed `Workspace`.
- Backup of the pre-overlay `frontend/` (including everyone's uncommitted work): session scratchpad `frontend_backup/`.
- Another agent's `ProfilesPanel.tsx` was moved to `features/people/components/ProfilesPanel/` and is **not wired** (the employees page still shows the branch's mock UI).

## Routes now wired
| Route | Component |
|---|---|
| `/work/tasks` | `features/work/components/Tasks` |
| `/work/projects` | `Calendar` filtered to `Projects` (list view) |
| `/work/meetings` | `Calendar` filtered to `DepartmentMeetings` (list view) |
| `/overview/calendar` | `features/calendar/components/Calendar` (month + list) |
| `/files/repository` | `features/files/components/Repository` |

## Calendar (projects are entryType "Project", no separate resource)
- Client: `shared/lib/api/clients/calendar.client.ts` (+ `parsers/calendar.parse.ts`, `types/calendar.types.ts`), exposed as `api.calendar`: list, byId, create, patch, cancel, archive, restore, putParticipants, and `details.{get,create,patch}` for MeetingDetails.
- Create body is built per entryType from the backend allowlist (`buildCalendarCreateBody`). Beyond the audit: a **Project must send `isAllDay:true` and `locationType:"Unspecified"`**, and a CompanyWide project must omit `departmentId`.
- Forms adapt by type (Project: scope, department, dates; meetings: all-day/timed, location, participants, client name and client-side participants for ClientMeeting).
- Edit sends only changed groups; a changed time shape or location sends the complete group (the backend merges PATCHes onto the stored entry).
- Lifecycle buttons follow the server rules: edit and cancel only when Scheduled, archive from Scheduled or Cancelled, restore only from Archived. Participants: at least one Organizer, none on Projects.
- MeetingDetails: discussion points, decisions, action items as a sub-resource (404 = none yet, then POST, then PATCH with rowVersion, replace semantics per collection).
- Mock deleted: `CalendarEvent` type and the hard-coded events, the mock `Project` page data and the mock meetings page, the old `FeaturePage`/`Workspace` shell.

## Tasks
- Client: `clients/tasks.client.ts` (`api.tasks`): list, byId, create, update, cancel, archive, restore, `assignments.{accept,reject,start,complete,withdraw,replace}`.
- **X-Operation-Id**: `operation-id.ts` generates a fresh UUID v4 per assignment call inside the client (callers cannot omit or reuse it). Task-level routes do not send it.
- Priority is `Low|Normal|High|Urgent`. `workflowStatus`, `timelineStatus` and per-assignment `status` are three separate badges, never merged.
- Two tokens: task routes (update, cancel, archive, restore) send the task's `rowVersion`; assignment routes send that assignment's own `rowVersion`. Every mutation response replaces the local task, so both are refreshed.
- Deviation from the audit: **withdraw takes `rowVersion` only** (no `reason`; the backend's rowVersion-only parser rejects it). Reject requires `reason`.
- Extra status: domain conflicts return 422 with a `detail`, shown as is.
- Mock deleted: the page-level `Task` state, `TaskTable` usage, `TaskDraft`, `CreateTaskModal`, the High/Medium/Low priority, the Added/Viewed/Approved/... status.

## Files
- Client: `clients/files.client.ts` (`api.files`): list, byId, versions, upload, updateMetadata, replace, archive, restore, download.
- Upload and replace use real `FormData` (fields exactly `file`+`displayName`+`description` and `file`+`rowVersion`). The API client already leaves Content-Type unset for FormData so the boundary is added.
- Download goes through the authenticated client (`requestInternalBlob`, added to `api.client.ts`) so the cookie, CSRF header and 401 refresh apply.
- Client-side checks mirror the backend policy: 100 MiB limit, extension allowlist, and `File.type` is re-wrapped to the one content type the backend accepts per extension.
- Statuses: 413 (too large), 503 (scanner or store unavailable), 422 (content rejected or not clean) each get their own message in `describeFileError`.
- Scan status: Pending / Clean / Malicious / Failed shown as badges; Download is disabled unless `Clean`, with the reason in the tooltip, and a Refresh for Pending.
- Mock deleted: `UploadedFile` type, `initialUploadedFiles`, the fake upload and "Download" alert.

## rowVersion / 409 handling (all three)
- Every mutating input type requires `rowVersion`. Stale token gives 409 "...modified by another request".
- `isStaleVersionError` (in `errors/api.status.ts`) recognises it; the UI then shows a message, **re-fetches the resource** so the next attempt carries the new rowVersion, and never silently retries. Other 409s (business rules, e.g. meeting details on a non-Scheduled parent) show the server's `detail`.

## Shared files touched
- `shared/lib/api/api.ts` (3 imports + `calendar/tasks/files`), `api/index.ts` (status-helper exports), `api/errors/index.ts`, `api/types/index.ts`, `api/client/api.client.ts` (+`requestInternalBlob`). Other agents had uncommitted edits in the same files; mine are additive.
- The whole `frontend/src` overlay described above touches many shared files (layout, config, ui kit).

## Not done / for you to decide
- Mock `Task`/`Project`/`Meeting` types and data still exist in the branch's `features/work` (`data/`, `types/`) because the branch's Dashboard and Department pages still consume them. Those pages are still mock.
- Department pickers use the three seeded department ids; people pickers and names come from `GET /api/v1/profiles` (active employees only).
- No endpoint tells the UI the caller's roles, so action buttons are shown by status; a forbidden action returns 403 and the UI says so.
- `next build` rewrites `tsconfig.json` (jsx, include); I reverted it each time.
- Run the app against the backend and click through create, edit, 409 and upload/scan cases before relying on this.
