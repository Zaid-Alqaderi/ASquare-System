# 07 — Task Management

**Status:** Not started

> Coordination only. The normative task lifecycle, visibility correction and ownership rules take precedence.

## Purpose

Coordinate task creation, scoped management and independent per-assignee workflows.

## Included scope

- Tasks with one or more active assignees, a shared deadline and audited assignment/reassignment.
- Independent acceptance, rejection, progress, completion, withdrawal or replacement per assignment.
- System-derived assignment and overall timeline outcomes.

## Excluded scope and boundaries

- No company-wide task visibility for regular employees.
- No assignee authority to change the deadline or reassign the task.
- A Meeting Details action item does not automatically create a Task; any later link is explicit.

## Authorization summary

CEO and global administrators create and manage tasks globally; a Head creates/manages only within the Head's department. Employees see assigned tasks and control only their own assignment lifecycle. Heads see tasks involving their department but cannot modify a cross-department task solely because one assignee is in that department. Only the original creator or CEO cancels a whole task.

## Data and integration boundaries

Tasks owns `tasks`, `task_assignments` and assignment status history. Department visibility relies on the stored assignment department snapshot. A task may have multiple assignees, and each lifecycle remains independent and historically attributable.

## Expected implementation locations

- Task production module under `src/Modules/`.
- Domain, authorization and PostgreSQL tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Require merged employee, active-department and authorization contracts.
- Ratify the physical model, constraints/indexes, sole owners and migration order.
- Define the optional explicit Meeting Details action-item link contract before implementing that integration.

## Required completion evidence

- Multiple-assignee independence, rejection resolution and derived-status tests.
- Own, departmental, global and cross-department authorization/non-disclosure tests.
- Concurrency, history, cancellation and PostgreSQL constraint tests plus smoke and independent review evidence.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Independent task assignments decision](../../docs/internal-system/decisions/D-004-INDEPENDENT-TASK-ASSIGNMENTS.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
