# Shared Foundation Physical Data Model

This model implements the locked logical foundation in the dedicated internal PostgreSQL database established by D-007. All tables use the `internal` schema, UUID primary keys, lowercase `snake_case`, `timestamptz` instants and restrictive historical foreign keys.

The logical `Project` calendar-entry type is outside this 11-table shared physical foundation. It is a Calendar-owned date range with exclusive Department or CompanyWide scope, not a separate `projects` table or project-management feature. It does not change `InitialInternalFoundation` and cannot be migrated until the complete Calendar physical model, PostgreSQL `date` mapping, constraints, indexes, ownership and migration ordering are ratified.

```mermaid
erDiagram
    departments {
        uuid id PK
        varchar code
        varchar normalized_code UK
        varchar display_name
        boolean is_active
        timestamptz created_at
        timestamptz updated_at
        uuid row_version
    }
    employees {
        uuid id PK
        varchar employee_number UK
        varchar display_name
        varchar work_email
        varchar normalized_work_email UK
        varchar employment_status
        timestamptz hired_at
        timestamptz activated_at
        timestamptz deactivated_at
        uuid created_by_employee_id FK
        timestamptz created_at
        timestamptz updated_at
        uuid row_version
    }
    employee_identity_links {
        uuid id PK
        uuid employee_id FK
        varchar identity_provider
        varchar tenant_id
        varchar subject_id
        timestamptz linked_at
        timestamptz unlinked_at
        uuid linked_by_employee_id FK
    }
    employee_job_assignments {
        uuid id PK
        uuid employee_id FK
        varchar job_title
        timestamptz started_at
        timestamptz ended_at
        varchar change_reason
        uuid assigned_by_employee_id FK
        timestamptz created_at
    }
    employee_department_memberships {
        uuid id PK
        uuid employee_id FK
        uuid department_id FK
        timestamptz started_at
        timestamptz ended_at
        uuid assigned_by_employee_id FK
        varchar change_reason
        timestamptz created_at
    }
    roles {
        uuid id PK
        varchar code
        varchar normalized_code UK
        varchar display_name
    }
    employee_role_assignments {
        uuid id PK
        uuid employee_id FK
        uuid role_id FK
        uuid scope_department_id FK
        timestamptz started_at
        timestamptz ended_at
        uuid assigned_by_employee_id FK
        varchar reason
        timestamptz created_at
    }
    organizational_groups {
        uuid id PK
        varchar code
        varchar normalized_code UK
        varchar display_name
        boolean is_active
        timestamptz created_at
        timestamptz updated_at
        uuid row_version
    }
    organizational_group_memberships {
        uuid id PK
        uuid organizational_group_id FK
        uuid employee_id FK
        timestamptz started_at
        timestamptz ended_at
        uuid assigned_by_employee_id FK
        varchar reason
        timestamptz created_at
    }
    employee_status_history {
        uuid id PK
        uuid employee_id FK
        varchar previous_status
        varchar new_status
        varchar reason
        uuid changed_by_employee_id FK
        timestamptz changed_at
        uuid operation_id UK
    }
    employment_change_sets {
        uuid id PK
        uuid target_employee_id FK
        varchar operation_type
        uuid performed_by_employee_id FK
        varchar reason
        jsonb before_snapshot
        jsonb after_snapshot
        uuid correlation_id UK
        timestamptz performed_at
    }

    employees ||--o{ employees : created_by
    employees ||--o{ employee_identity_links : identity
    employees ||--o{ employee_job_assignments : title_history
    employees ||--o{ employee_department_memberships : department_history
    departments ||--o{ employee_department_memberships : memberships
    employees ||--o{ employee_role_assignments : role_history
    roles ||--o{ employee_role_assignments : grants
    departments ||--o{ employee_role_assignments : head_scope
    organizational_groups ||--o{ organizational_group_memberships : memberships
    employees ||--o{ organizational_group_memberships : group_history
    employees ||--o{ employee_status_history : status_history
    employees ||--o{ employment_change_sets : target
```

`employees` deliberately has no `job_title`; the only current title is the row in `employee_job_assignments` whose `ended_at` is null. An employee may have no active department only where policy permits, including global administrators, and the partial unique membership index permits at most one active department while retaining history. Two PostgreSQL statement-level triggers acquire one shared transaction advisory lock before role or membership rows are locked; a separate row-level trigger pair then enforces that every active Head scope matches and retains the employee's active department membership. RBAC role assignments and Administration Committee group memberships are separate tables and lifecycles.

Work-email and reference-code normalization is physical, not caller convention. The context derives `normalized_work_email` and every `normalized_code` as `upper(btrim(source_value))`; database checks reject direct writes that allow either value to drift. Uniqueness indexes use the normalized columns.

`employee_status_history.changed_by_employee_id` and `employment_change_sets.performed_by_employee_id` are required. Both audit tables are append-only in ordinary EF operations and through database triggers that reject direct `UPDATE` and `DELETE`. Employment snapshots are serialized server-side from the typed allowlist (`employee_number`, `display_name`, `work_email`, `employment_status`, lifecycle dates, `job_title`, `department_id`, `role_codes`, and `organizational_group_ids`); arbitrary caller JSON is not an application contract.

## Stable reference identifiers

| Kind | Code | UUID |
|---|---|---|
| Department | `IT_SOLUTIONS` | `10000000-0000-0000-0000-000000000001` |
| Department | `MARKETING` | `10000000-0000-0000-0000-000000000002` |
| Department | `EVENTS` | `10000000-0000-0000-0000-000000000003` |
| Role | `Employee` | `20000000-0000-0000-0000-000000000001` |
| Role | `HeadOfDepartment` | `20000000-0000-0000-0000-000000000002` |
| Role | `Administration` | `20000000-0000-0000-0000-000000000003` |
| Role | `CEO` | `20000000-0000-0000-0000-000000000004` |
| Organizational group | `ADMINISTRATION_COMMITTEE` | `30000000-0000-0000-0000-000000000001` |

These published identifiers are compatibility contracts. Later migrations may add or retire reference rows but must never change or reuse an existing UUID. A code rename requires an explicit migration and compatibility adapter or alias where consumers still use the earlier code.

## Sole write owners

| Tables | Sole write owner |
|---|---|
| `departments`, `organizational_groups`, `organizational_group_memberships` | Shared Organization |
| `employees`, `employee_status_history`, `employee_job_assignments`, `employee_department_memberships`, `employee_role_assignments`, `employment_change_sets` | Employment Portal |
| `employee_identity_links` | Authentication integration |
| `roles` | Authorization foundation |
