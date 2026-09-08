# D-003 — Active Department and Membership History

- Status: Locked
- Date: 2026-08-31
- Owner: Employment Portal

## Decision

An employee has at most one active `employee_department_memberships` row, while all prior memberships are retained. Global administrators may have no active department.

## Consequences

- Transfers end the previous membership and create a new row.
- Department authorization uses the active membership plus stored resource scope.
- Historical tasks and meetings preserve their original department context.
- A Head's role scope must match the Head's active department.
- Deactivation ends active membership without deleting history.
