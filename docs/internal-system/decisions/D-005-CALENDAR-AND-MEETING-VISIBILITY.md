# D-005 — Calendar and Meeting Details Visibility

- Status: Locked
- Date: 2026-08-31
- Amended: 2026-09-07
- Owners: Calendar and Meeting Details

## Decision

Calendar visibility is derived from the entry type and trusted resource context. A user does not select an arbitrary visibility role.

`Project` is only a Calendar date-range entry, not a separate project-management feature or table. It has exactly one scope: `Department`, requiring exactly one department, or `CompanyWide`, requiring no department. Multiple departments and a project-to-departments association are prohibited. It records date-only `start_date` and inclusive-deadline `end_date`, requires `end_date >= start_date`, permits equality for a one-day Project, and uses no time-of-day, timestamp or time-zone conversion.

CEO and active global `Administration` role holders may manage either Project scope. A `HeadOfDepartment` may manage only Department Projects matching the Head's current active department and active role scope, and cannot manage CompanyWide Projects. Manage means create, edit, reschedule and cancel; cancellation preserves history and ordinary hard deletion is unavailable. Employee or Administration Committee membership alone grants no management authority.

A Department Project is visible only to CEO, active global `Administration` role holders and active employees currently in its department. Other-department roles, committee membership and historical department membership do not grant visibility. A CompanyWide Project is visible to every active employee; inactive and former employees receive no normal Calendar access.

Meeting Details inherit authorization exclusively from their parent calendar entry. `EventDate` and `Project` are not eligible for Meeting Details.

## Consequences

- `All` means all and only entries visible to the caller.
- `All` and `Projects` include all and only Project entries authorized for the caller.
- Project authorization uses active database assignments and the entry's stored scope and department; caller-supplied scope is never authoritative.
- Client meetings and their details must not leak through IDs, counts, search, participants, exports or related records.
- Eligible details parents are `DepartmentMeeting`, `ClientMeeting` and `OnSiteMeeting`.
- Meeting Details do not store a competing visibility policy.
- Creating a meeting action item does not automatically create a Task.
