# D-004 — Multiple Independent Task Assignments

- Status: Locked
- Date: 2026-08-31
- Owner: Task Management

## Decision

A task may have multiple assignees. Each assignee receives an independent `task_assignments` lifecycle row rather than sharing one task-level workflow status.

## Consequences

- Only an assignee controls that assignee's acceptance, rejection, start and completion.
- One rejection affects only that assignment and requires authorized resolution.
- The overall task completes only when every active assignment completes and no unresolved rejection remains.
- Timeline results are derived, never manually selected.
- A Head's visibility uses the assignment's stored department snapshot.
- Cross-department visibility does not grant cross-department modification authority.
