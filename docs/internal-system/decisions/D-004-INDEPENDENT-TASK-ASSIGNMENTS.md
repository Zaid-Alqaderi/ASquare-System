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

| **Physical/behavior supersession:** Exact physical schema, UUID concurrency tokens (including history `version_before` / `version_after`), Head personal-assignment visibility OR, archive/restore rules, list contract, and Shared Audit privacy are governed by later Accepted [D-013](D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md). Where this record conflicts with D-013, **D-013 wins**. |
|---|
