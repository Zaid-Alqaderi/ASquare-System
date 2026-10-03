# D-049 — Participant Visibility, Administration Management, and Project Workflow

- Status: **Accepted / owner-directed implementation**
- Date: 2026-10-03
- Owners: Calendar, Meeting Details, Careers, Website Submissions, Vendor Directory, Projects, Task Management, frontend integration
- Amends: D-009, D-010, D-012, D-036, D-041, D-046, and D-048

## Context

Manual acceptance testing exposed three gaps: internal employees explicitly invited to a client meeting could not see
it; global Administration could not perform the intended Careers, Service Requests, and Vendors operations; and the
schema-backed Projects UI did not expose its existing lifecycle or guide managers through setup.

## Decisions

1. An active internal participant row (`removed_at IS NULL`) grants that active employee view access to its
   `ClientMeeting`. It grants no create or manage authority. Removed participants immediately lose this grant.
   Nonparticipants without another grant remain indistinguishable from missing resources.
2. Meeting Details continues to inherit visibility exclusively from its parent. Therefore an active internal
   participant can read the details of their visible `ClientMeeting`, but cannot create or edit details unless a
   separate parent-derived manage rule grants that authority.
3. Active global `Administration` holders have default full management authority for Careers opportunities, Career
   Applications, Service Requests, and Vendor Directory. Administration Committee authority remains independent.
   Meeting Booking review/status rules are unchanged.
4. Schema-backed Projects expose audited, optimistic-concurrency-protected cancel, archive, and restore operations.
   Cancellation changes project status to `Cancelled`; archive is a reversible soft archive; neither deletes history.
5. Project creation shows responsive phase/progress feedback while the atomic create request is pending, then opens a
   guided setup flow: members first, board tasks and assignment second, then files and calendar dates.
6. The current Docs UI duplicates the Files upload surface without providing a real document editor. It is removed
   from project navigation; the underlying `project_docs` model/API is retained for a future distinct document
   experience. No table or history is dropped.
7. CEO and global Administration task screens expose the already-authorized `departmentId` list filter.
8. Calendar create forms reconcile department choices after effective permissions load and refuse to submit a blank
   department for Department Meetings or department-scoped Calendar Projects.

## Physical and migration impact

- No schema migration is required. Existing active participant rows, project status, `archived_at`, concurrency token,
  and audit infrastructure are reused.
- Existing migrations are unchanged.

## Required verification

- Participant and nonparticipant ClientMeeting list/detail/Meeting Details paths, including removed participants.
- Global Administration positive management paths and committee/plain-employee negative paths.
- Project lifecycle success, denial, stale-version, history preservation, and audit events.
- Calendar department selection after asynchronous permission loading and CEO/Admin task department filtering.
