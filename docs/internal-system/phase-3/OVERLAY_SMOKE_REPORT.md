# Frontend overlay: backup, re-wiring and live smoke test

Branch `integration/internal-system`. Nothing committed or staged.

## 1. Backup (safe, outside the session)
- `frontend-backups/pre-overlay-2026-09-26/frontend/` (274 files, verified identical to the scratchpad copy) and `frontend-backups/pre-overlay-2026-09-26.tar.gz` (419 entries). Not gitignored, **untracked** (on disk in the repo, not in git history). Excludes `node_modules` and `.next`. It contains everything uncommitted from Links 1-3 as of the moment before the overlay.
- Restore a file: copy it from that `frontend/` back into `frontend/`.

## 2. ProfilesPanel wiring
- `/people/employees` rendered the mock `Employees` component (mock `USERS`). `features/people/components/Employees/Employees.tsx` now renders `ProfilesPanel` (Link 1's component, unchanged). The mock `EmployeesSummary/Table/Toolbar` subcomponents were deleted (no other users).
- Confirmed in a real browser (Playwright/Chromium, admin session): live rows from `GET /api/v1/profiles`, edit persisted via PATCH with rowVersion, and a forced stale rowVersion produced the 409 message with the edits kept.
- Bug found and fixed in the shared client: React StrictMode aborts the first request, and `api.client.ts` turned the `AbortError` into "Could not reach the internal API", which painted a false error banner over good data (this affected Profiles, Tasks, Files and Calendar). `AbortError` is now rethrown unchanged.
- Also fixed: the branch's `frontend/public/` assets (logos, videos) had not been copied in the overlay (a logo 404); added without overwriting anything.

## 3. Employment Portal after the overlay
- `features/employment-portal`, `app/employment-portal`, `features/auth` and the whole `shared/lib/api/` directory (including `employment.client.ts` and parsers) were byte-identical to the pre-overlay copy before I touched `api.client.ts`. (`api.client.ts` now differs only by the AbortError fix above.)
- Routes `/employment-portal` and `/employment-portal/[employeeId]` build. `tsc` clean, `next build` OK (19 routes).
- Tests: the frontend has no Employment Portal test file; the only existing frontend test suite (`sessionCheck`) passes. Backend tests were not run.

## 4. Live smoke test (Host + Postgres 17 + ClamAV in Docker, seeded admin, real Chromium against `next dev`)
Setup followed `BACKEND_DEV_SETUP.md`; the session cookie came from the documented backend login chain (worker secrets + TOTP), injected into the browser.

| Area | Result |
|---|---|
| Profiles list + edit | PASS: list, edit persisted, 409 handled |
| Calendar create | PASS for entryType **Project** (Department scope, UI form -> `POST /calendar`, stored as Project, all-day). **Meeting types not tested**: see below |
| Tasks create + accept | PASS: created via UI (High, 1 assignment); accept via UI moved Pending -> Accepted; each assignment call carried a fresh `X-Operation-Id` (second op differed); assignment rowVersion advanced |
| Files upload | PASS: unsupported `.exe` refused client-side with no request; `.txt` uploaded via multipart, ClamAV scan **Clean**, Download enabled only when Clean, downloaded bytes identical |
| Employment Portal create + resend | **NOT RUN**: the portal and resend are CEO-only, and this database has no CEO (the seeded admin only holds Administration, `GET /api/v1/employment/employees` returns 403). The page renders under the new app and shows "Only the CEO can use the Employment Portal." |

### What is blocked and why
- Calendar meeting types (DepartmentMeeting, ClientMeeting, EventDate, OnSiteMeeting) are all 403 for the seeded admin by backend rules (`CalendarAuthorization.CanCreate`: CEO, department head, events head or committee member). So **MeetingDetails (discussion points, decisions, action items) has not run against a live backend**.
- Both gaps need a CEO in the dev database. I tried a temporary dev-DB grant (insert a CEO row for the admin, run, delete it). The environment denied that action as a permission grant, so I did not do it or work around it; the database was verified unchanged afterwards.
- To unblock (your call, local dev DB only): grant CEO to the admin, e.g. `insert into internal.employee_role_assignments (id, employee_id, role_id, started_at, assigned_by_employee_id, reason, created_at) values (gen_random_uuid(), '40000000-0000-0000-0000-0000000000a1', '20000000-0000-0000-0000-000000000004', now(), '40000000-0000-0000-0000-0000000000a1', 'dev smoke', now());` then rerun. Resend activation also needs a real Resend API key (the dev key is a placeholder), so it will report NotSent.

## Left behind
- Test data in the dev DB: 1 calendar Project, 3 smoke tasks (one accepted and started), 1 file, the admin's profile bio/phone edited, plus "Edited via link test" from earlier.
- Docker containers `a_square_internal_dev_postgres` and `asquare-system-clamav-1` are running. The Host and `next dev` were stopped.
- Generated files from `next dev` (`frontend/AGENTS.md`, `CLAUDE.md`) and the `tsconfig.json` rewrite were removed/reverted.
- Playwright and Chromium were installed in the session scratchpad only (not in the repo).

---

# Pass 2: owner-approved CEO grant, previously blocked paths

Temporary grant on the LOCAL dev DB `a_square_internal_dev` only: row `64399dba-62e9-4c45-83b2-004979ac3900` (role CEO, reason `dev smoke`) inserted, used, then **deleted by that id**. Afterwards the admin holds only Administration and `GET /api/v1/employment/employees` is 403 again. No other seeded row was touched. (The two extra `Employee ... ended` rows in `employee_role_assignments` belong to the smoke hires' deactivation.)

## Calendar (real UI form, each verified through the API)
- DepartmentMeeting (Marketing, Online link, one attendee): stored timed/Scheduled; creator auto-Organizer; attendee added. PASS
- ClientMeeting (client name, Physical place, one client-side participant): stored with the external participant. PASS
- EventDate (all-day 2026-10-10..11): stored all-day, no timed fields. PASS
- OnSiteMeeting (Hybrid: place + link): stored. PASS

## MeetingDetails (through the UI, on the DepartmentMeeting)
`GET /details` 404 (none yet) -> discussion point + decision + action item (owner, due date) saved via `POST /details` 201 -> edit via `PATCH` + rowVersion 200 (rowVersion advanced, collections kept) -> concurrent change then save = 409, conflict message shown, latest content reloaded, stale edit not applied. PASS

## Employment Portal (CEO admin, real UI)
- Create: `POST` 201; `X-Correlation-Id` + `X-Operation-Id` sent; response `X-Activation-Email: NotSent` readable cross-origin; UI shows "was not sent" + Resend; stored PendingOnboarding. PASS
- Resend: 409 "An activation email was already sent. Try again in 5 minutes." (the cooldown applies even though the email was NotSent, per the backend). PASS as designed
- Activate on a fresh hire: 422 "Activate requires an active Identity credential." surfaced in the UI; rowVersion + correlation + operation headers sent. PASS (correct precondition)
- Edit: PATCH 200, rowVersion advanced, correlation header only. PASS
- Deactivate with stale rowVersion: 409, employee unchanged, "modified by another request... latest version was reloaded" shown; retry with reloaded version 200 -> Deactivated. PASS
- Not exercised: promote/transfer (only shown for Active employees; the only Active one is the seeded employee with no job/department on record, and seeded data was not altered), reactivate, activate success (needs an identity credential).

## Bugs found and fixed (Link 2 code)
1. MeetingDetails 409 message was wiped by the reload that follows it. Fixed (`load(keepMessage)`).
2. Meeting-details section was offered for EventDate entries, but the backend only allows DepartmentMeeting/ClientMeeting/OnSiteMeeting (others 409 "not eligible"). `hasMeetingDetails` now matches.

## Left behind
Dev DB test data (calendar entries, smoke tasks, a file, two Deactivated smoke hires, edited admin profile). Host, `next dev`, Postgres and ClamAV left running.
