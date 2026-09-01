# A.Square Internal System — Employment Portal

## Document status

Approved Requirements Wave 4. This standalone document combines the Employment Portal requirements and logical data model from the approved A.Square internal-system documents.

## 1. Purpose

The Employment Portal is the authoritative CEO-only area for managing employee lifecycle, employment history, department memberships, role assignments, and Administration Committee memberships.

## 2. Authority and lifecycle

1. Only the CEO may access or use the Employment Portal.
2. The CEO may add, activate, deactivate, promote, and transfer employees.
3. Removing an employee means deactivation, not deletion.
4. The CEO may assign and revoke roles and department memberships.
5. Historical employee actions and authored records remain preserved.
6. Only one active CEO and normally one active Head per department are allowed.

## 3. Onboarding

1. The CEO creates the employee record.
2. The CEO selects the department, job title, and initial roles.
3. The employee's Purelymail work email is recorded.
4. The authentication owner provisions or connects the external login identity.
5. The employee becomes active only after the required identity setup is complete.
6. All onboarding actions are audited.

The internal backend does not store employee passwords or create external login credentials.

## 4. Promotions and transfers

1. A promotion creates a new employment-history record and preserves the previous title, department, and roles.
2. Changing a Head ends the previous Head assignment before the new active assignment takes effect.
3. A department transfer ends the old membership and creates a new membership.
4. Historical tasks and meetings retain their original department context.

## 5. Logical data model

### 5.1 `employees`

The shared employee record is the root identity and lifecycle record. It stores the employee number, display name, work email, employment status, hire and activation dates, deactivation date, creator, timestamps, and concurrency token.

### 5.2 `employee_job_assignments`

Historical job assignments store:

| Column | Meaning |
| --- | --- |
| `id`, `employee_id` | Assignment and employee identifiers. |
| `job_title` | Job title for the period. |
| `started_at`, `ended_at` | Employment-period boundaries. |
| `change_reason` | Required reason for the change. |
| `assigned_by_employee_id` | CEO actor responsible for the assignment. |
| `created_at` | UTC creation timestamp. |

Only one active job assignment is allowed per employee. Historical assignments are retained.

### 5.3 `employee_status_history`

Append-only onboarding, activation, deactivation, and reactivation history.

| Column | Meaning and rule |
| --- | --- |
| `id`, `employee_id` | History and target employee identifiers. |
| `previous_status`, `new_status` | Lifecycle transition. |
| `reason` | Required for deactivation. |
| `changed_by_employee_id`, `changed_at` | CEO actor and UTC timestamp. |
| `operation_id` | Idempotency identifier. |

### 5.4 `employee_department_memberships`

Department memberships are historical. The row with no `ended_at` is the employee's current department membership and is used for authorization scope.

| Column | Meaning |
| --- | --- |
| `id`, `employee_id`, `department_id` | Membership, employee, and department identifiers. |
| `started_at`, `ended_at` | Membership period. |
| `assigned_by_employee_id` | CEO actor. |
| `change_reason`, `created_at` | Reason and UTC creation timestamp. |

Only one active department membership is allowed per employee.

### 5.5 `employee_role_assignments`

Role assignments are historical capability records. Head assignments are department-scoped; Administration and CEO assignments are global according to the authorization model.

### 5.6 `organizational_groups` and `organizational_group_memberships`

These tables represent organizational groups separately from security roles. The Administration Committee is an organizational group whose active memberships are used for committee authorization.

Membership records contain the group, employee, start/end dates, assigning CEO, reason, and creation timestamp.

### 5.7 `employment_change_sets`

Atomic audit envelope for related hiring, promotion, transfer, role, and committee changes.

| Column | Meaning and rule |
| --- | --- |
| `id` | Change-set UUID. |
| `target_employee_id` | Employee being changed. |
| `operation_type` | Hire, Activate, Deactivate, Promote, Transfer, AssignRole, RevokeRole, or CommitteeChange. |
| `performed_by_employee_id` | CEO actor. |
| `reason` | Business reason. |
| `before_snapshot`, `after_snapshot` | Relevant structured values; never passwords. |
| `correlation_id`, `performed_at` | Request identifier and UTC timestamp. |

## 6. Locked behavior and invariants

1. A new employee begins as `PendingOnboarding`.
2. A pending employee cannot access the system until identity linking is complete and the CEO activates the record.
3. Promotions, transfers, role changes, and committee changes preserve dated history.
4. Normal profile endpoints do not expose sensitive employment or role history.
5. Role and committee changes remain separate authoritative writes, although the CEO interface may submit them in one transaction.
6. Normal committee composition is three active Heads and two active global administrators; temporary vacancies are permitted.
7. Deactivation ends active roles, department membership, and committee memberships without deleting history.
8. The first CEO is established through a reviewed seed or migration.
9. A later CEO handover atomically ends the outgoing assignment, creates the incoming assignment, and records one employment change set.

## 7. Authorization summary

| Actor | Portal access | Employee lifecycle management |
| --- | --- | --- |
| CEO | Yes | Full authority |
| Global administrator | No | No |
| Department Head | No | No |
| Regular employee | No | No |

Authentication, active-employee checks, validation, optimistic concurrency, and auditing remain mandatory.

