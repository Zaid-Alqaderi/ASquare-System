# A.Square Internal System — Task Management

## Document status

Approved Requirements Wave 4. This standalone document combines the Task Management requirements and logical data model.

## 1. Purpose

Task Management tracks work assigned to one or more employees. Overall task status is derived from independent assignment lifecycles, while timeline status is calculated from the shared deadline.

## 2. Creation and assignment

1. The CEO and two global administrators may create tasks for any active employee.
2. A Department Head may create tasks only for employees in the Head's department.
3. Every task must have at least one assigned active employee.
4. Tasks record title, description, priority, deadline, creator, and assignees.
5. Assignment and reassignment are audited.

## 3. Workflow

The assignment workflow is:

```text
Pending Acceptance → Accepted → In Progress → Completed
        └──────────────→ Rejected
Active work ───────────→ Cancelled/Withdrawn according to the operation
```

1. Only the assigned employee may accept or reject that assignment.
2. Rejection requires a reason and returns the assignment to its creator for reassignment or cancellation.
3. The assignee may move an accepted assignment to `InProgress` and then `Completed`.
4. The assignee cannot change the deadline or reassign the task.
5. The original creator or CEO may cancel the task.
6. With multiple assignments, a task completes only when every active assignment is completed.

## 4. Timeline status

Workflow status and timeline status are separate. Timeline status is system-calculated and cannot be manually selected.

| Condition | Timeline status |
| --- | --- |
| Incomplete before deadline | `OnTrack` |
| Incomplete after deadline | `Overdue` |
| Completed on or before deadline | `CompletedOnTime` |
| Completed after deadline | `CompletedLate` |

The overall task is `CompletedOnTime` only when all required assignments complete by the shared deadline.

## 5. Visibility and management

| Actor | Visible tasks | Management authority |
| --- | --- | --- |
| Active employee / assignee | Current and historical tasks assigned to that employee; complete assignee list. | Own assignment workflow only. |
| Department Head | Tasks involving an assignment in the Head's stored department context. | Department-only tasks within scope. |
| Global administrator | All company tasks. | Global edit/reassignment; cancellation only when original creator. |
| CEO | All company tasks. | Full authority. |

Regular employees do not receive company-wide task visibility. A Head may view a cross-department task involving the Head's department and its complete assignee list, but cannot modify that cross-department task or its assignments.

Historical employee access remains after withdrawal, replacement, completion, or department transfer.

## 6. Logical data model

### 6.1 `tasks`

Shared task information. Overall workflow and timeline results are system-derived from assignments.

| Column | Meaning and rule |
| --- | --- |
| `id` | Task UUID. |
| `title`, `description` | Required title and normalized description. |
| `priority` | `Low`, `Normal`, `High`, or `Urgent`. |
| `deadline_at`, `time_zone_id` | Shared UTC deadline and original time-zone identifier. |
| `created_by_employee_id` | Authorized creator. |
| `created_at`, `updated_at` | UTC record timestamps. |
| `cancelled_at`, `cancelled_by_employee_id` | Whole-task cancellation attribution. |
| `archived_at` | Optional archive timestamp. |
| `row_version` | Optimistic-concurrency token. |

### 6.2 `task_assignments`

One independent lifecycle row per assignee. A task may have multiple assignments.

| Column | Meaning and rule |
| --- | --- |
| `id` | Assignment UUID. |
| `task_id` | Parent task. |
| `assignee_employee_id` | Assigned employee. |
| `assignee_department_id_snapshot` | Department context when assigned. |
| `status` | `PendingAcceptance`, `Accepted`, `InProgress`, `Completed`, `Rejected`, `Withdrawn`, or `Replaced`. |
| `assigned_by_employee_id`, `assigned_at` | Assignment attribution. |
| `accepted_at`, `started_at`, `completed_at` | Positive workflow timestamps. |
| `rejected_at`, `rejection_reason` | Rejection data; reason required. |
| `withdrawn_at`, `withdrawn_by_employee_id` | Authorized resolution/removal. |
| `replacement_assignment_id` | Optional replacement link. |
| `row_version` | Independent concurrency token. |

A partial unique constraint prevents duplicate unresolved assignments for the same employee and task.

### 6.3 `task_assignment_status_history`

Append-only assignment transition history written in the same transaction as the assignment update.

| Column | Meaning and rule |
| --- | --- |
| `id`, `task_assignment_id` | History UUID and affected assignment. |
| `previous_status`, `new_status` | Transition endpoints. |
| `changed_by_employee_id` | Actor. |
| `reason` | Required for rejection; optional otherwise. |
| `operation_id` | Idempotency identifier. |
| `version_before`, `version_after` | Exactly one concurrency increment. |
| `changed_at` | UTC transition time. |

## 7. Invariants

1. A rejection affects only the rejected assignment and must be resolved by withdrawal or replacement.
2. A task cannot complete while an unresolved rejection remains.
3. Derived timeline results are never written as user-selected status values.
4. Assignment history and audit records are append-only.
5. Database-stored assignee department context is used for Head authorization; client-supplied scope is not trusted.
6. Normal operations archive or cancel records rather than permanently deleting them.

