# 07 — Task Management

**Status:** Physical/behavior packet Accepted (D-013); backend **implemented**; automated validation complete; manual acceptance pending

> Coordination only. The normative task lifecycle, visibility, physical model and ownership rules in [D-013](../../docs/internal-system/decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md) take precedence.

## Purpose

Coordinate task creation, scoped management and independent per-assignee workflows.

## Included scope

- Tasks with one or more active assignees, a shared deadline and audited assignment/reassignment.
- Independent acceptance, rejection, progress, completion, withdrawal or replacement per assignment.
- System-derived assignment and overall timeline outcomes.
- Paginated list filters, UUID concurrency, privacy-safe Shared Audit, and archive/restore of terminal tasks per D-013.

## Excluded scope and boundaries

- No company-wide task visibility for regular employees.
- No assignee authority to change the deadline or reassign the task.
- A Meeting Details action item does not automatically create a Task; any later link is explicit.
- No frontend work in the backend packet.
- No hard-delete endpoint in V1.

## Authorization summary

CEO and global Administration create and manage tasks globally and may assign any active employee (including no-department employees with a null snapshot); a Head creates only for assignees currently in the Head's active scoped department and manages only when every assignment has a non-null snapshot in that scope. Employees see assigned tasks (including historical assignment rows) and control only their own assignment lifecycle. Heads also see personally assigned tasks; null snapshots grant no department-based Head visibility. Only the original creator or CEO cancels a whole task (creator cancel is action-specific). Administration Committee membership alone grants no Task authority.

## Data and integration boundaries

Task Management owns `tasks`, `task_assignments` and `task_assignment_status_history`. Department visibility relies on the stored assignment department snapshot when non-null; null snapshots grant no Head department-based visibility while personal assignment visibility still applies. A task may have multiple assignees, and each lifecycle remains independent and historically attributable. Central Persistence owns DbContext integration and migration `20260920005925_AddTaskManagement`.

## Expected implementation locations

- Production module: `src/Modules/TaskManagement` (Api, Application, Domain, Infrastructure).
- Domain, authorization and PostgreSQL tests under `tests/` with Task Management names (not Feature9).
- Frontend production UI, when implemented, belongs under `frontend/src/features/` (out of scope for D-013 implementation).

## Dependencies and unresolved gates

- Shared workforce, request-identity, Shared Audit and central Persistence contracts are available.
- Physical model, constraints/indexes, sole owners and migration order are ratified by D-013.
- Optional explicit Meeting Details action-item link remains deferred until a later decision.
- Migrations 1–6 must not be modified.

## Required completion evidence

- Multiple-assignee independence, rejection resolution and derived-status tests.
- Own, departmental, global and cross-department authorization/non-disclosure tests (404/403 matrix).
- Concurrency, history, cancellation, archive/restore and PostgreSQL constraint tests plus smoke and independent review evidence.

## Normative references

- [D-013 Task Management physical and behavior](../../docs/internal-system/decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md)
- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Independent task assignments decision](../../docs/internal-system/decisions/D-004-INDEPENDENT-TASK-ASSIGNMENTS.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
- [Migration strategy](../../docs/internal-system/MIGRATION_STRATEGY.md)
