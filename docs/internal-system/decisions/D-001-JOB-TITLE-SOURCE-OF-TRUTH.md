# D-001 — Job Title Source of Truth

- Status: Locked
- Date: 2026-08-31
- Owners: Employment Portal and Profiles consumers

## Decision

`employees` does not contain a current `job_title` column. The current job title is derived exclusively from the one active `employee_job_assignments` row for which `ended_at IS NULL`.

## Consequences

- Promotions end the previous assignment and create a new assignment.
- A partial unique index must enforce at most one active job assignment per employee.
- Profiles and directory queries join the active assignment.
- DTOs must not expose two independently writable title values.
- Historical titles remain queryable without overwriting the past.

## Rejected alternative

Keeping both `employees.job_title` and job-assignment history as authoritative would permit divergence and ambiguous conflict resolution.
