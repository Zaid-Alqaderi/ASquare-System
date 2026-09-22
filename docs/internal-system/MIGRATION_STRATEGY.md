# Internal Database Migration Strategy

Decision record `decisions/D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md` governs this strategy.

- `InternalSystemDbContext` is the only production EF Core `DbContext` for internal modules.
- `A.Square.InternalSystem.Persistence` is the only migrations assembly and owns the single model snapshot.
- Internal business objects use the `internal` schema; EF history is `internal.__ef_migrations_history`.
- Migrations are generated and conflict-resolved by the designated migration maintainer in one serialized sequence.
- Feature owners supply EF mappings from a configuration-only module project through `IInternalModelConfigurationContributor`. That project may reference only the small `A.Square.InternalSystem.Persistence.Abstractions` EF contract and its owning Domain project; it must not reference the writable central persistence assembly.
- The central persistence assembly explicitly references and registers every approved contributor, applies them in deterministic type-name order, and remains the only context, migrations assembly and model snapshot. Feature modules do not create competing contexts or histories.
- `InitialInternalFoundation` contains only the 11 shared foundation tables and deterministic non-personal reference rows.
- The logical Calendar-owned `Project` date range, its Department/CompanyWide scope and future PostgreSQL `date` fields do not alter `InitialInternalFoundation`; no `projects` table is authorized. The complete Calendar physical model is **Accepted / owner-ratified** in [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md); migration `20260909194410_AddCalendarEntries` is **implemented**.
- Migrations are tested against disposable PostgreSQL containers. This package does not apply them to shared, staging or production databases, and Host startup must never auto-migrate.
- **Development-only exception (Accepted / owner-ratified in [D-011](decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md) decision K):** operators may explicitly apply the central migrations assembly to the dedicated Development database (`a_square_internal_dev` by default) via documented `dotnet ef` and/or `Bootstrap.Cli migrate`. Those commands refuse Production / non-Development. This exception does not authorize Host auto-migrate or any production apply path.
- Repository-local generated EF migration-inspection SQL must be written under `artifacts/migration-scripts/`; operating-system temporary directories may also be used. Temporary output must be removed after inspection when practical. Deliberate SQL source intended for version control must be stored outside the ignored artifacts directory, and arbitrary `*.sql` files are not globally ignored.
- Public website databases, contexts, tables and migrations are never included. Public-facing integrations remain gated by `PUBLIC_SITE_RECONCILIATION.md`.

Before any later internal migration is generated, its physical model, constraints/indexes, sole table owners, ordering and integration contracts must be reviewed. Published migration history must not be rewritten.

## Shared Audit and Profiles V1 sequence (owner-ratified design; implemented)

Documentation packet status: **owner-ratified (design)** and **implemented** (migrations generated and applied in disposable PostgreSQL validation). Physical models in [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and constraints in [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md) remain owner-ratified as design and are now implementation-complete for Shared Audit and Profiles V1. [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) is **Accepted / owner-ratified**.

Exact implemented order:

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify or regenerate)
2. `20260908212048_AddSharedAuditFoundation` — creates `internal.shared_audit_events` and append-only enforcement
3. `20260908212823_AddEmployeeProfiles` — creates `internal.employee_profiles`, named constraints, and **backfills one profile row for every existing employee**

Per D-008, Profiles photograph and skills use **later** additive migrations without rewriting Profiles V1 history. Photograph and skills remain approved deferred future requirements.

Implemented inventory:

| Artifact | Count | Actual |
|---|---|---|
| Migrations | 3 | `20260903050237_InitialInternalFoundation`, `20260908212048_AddSharedAuditFoundation`, `20260908212823_AddEmployeeProfiles` |
| Migration designers | 3 | Matching `.Designer.cs` files |
| Model snapshots | 1 | `InternalSystemDbContextModelSnapshot` |
| Production `DbContext` | 1 | `InternalSystemDbContext` |
| Central migration stream | 1 | `A.Square.InternalSystem.Persistence` |

Cross-module foreign keys from `employee_profiles.employee_id` (and Shared Audit `actor_employee_id` when configured centrally) are applied in the central Persistence assembly after module contributors register entities. Module mapping projects must not reference the writable central persistence assembly or introduce a `Profiles.Persistence` → `Organization.Domain` dependency.

The pending-model check is:

```powershell
dotnet ef migrations has-pending-model-changes --project src/Infrastructure/A.Square.InternalSystem.Persistence/A.Square.InternalSystem.Persistence.csproj --no-build --configuration Release
```

## Calendar sequence (Accepted / owner-ratified; implemented)

Documentation packet status: **Accepted / owner-ratified** via [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md), with matching Accepted sections in [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md). Calendar backend and migration `20260909194410_AddCalendarEntries` are **implemented**.

Additive order (does not change migrations 1–3):

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify)
2. `20260908212048_AddSharedAuditFoundation` (implemented; do not modify)
3. `20260908212823_AddEmployeeProfiles` (implemented; do not modify)
4. `20260909194410_AddCalendarEntries` (implemented) — `internal.calendar_entries`, `calendar_entry_participants`, `calendar_external_participants`, named constraints/indexes, central cross-module FKs

| Artifact | Count | Actual |
|---|---|---|
| Migrations | 4 | `20260903050237_InitialInternalFoundation`, `20260908212048_AddSharedAuditFoundation`, `20260908212823_AddEmployeeProfiles`, `20260909194410_AddCalendarEntries` |
| Migration designers | 4 | Matching `.Designer.cs` files |
| Model snapshots | 1 | `InternalSystemDbContextModelSnapshot` |
| Production `DbContext` | 1 | `InternalSystemDbContext` |
| Central migration stream | 1 | `A.Square.InternalSystem.Persistence` |

## Meeting Details sequence (Accepted / owner-ratified; implemented)

Documentation packet status: **Accepted / owner-ratified** via [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md), with matching Accepted sections in [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md). Meeting Details backend and migration `20260910165614_AddMeetingDetails` are **implemented**.

Additive order (does not change migrations 1–4):

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify)
2. `20260908212048_AddSharedAuditFoundation` (implemented; do not modify)
3. `20260908212823_AddEmployeeProfiles` (implemented; do not modify)
4. `20260909194410_AddCalendarEntries` (implemented; do not modify)
5. `20260910165614_AddMeetingDetails` (implemented) — `internal.meeting_details`, `meeting_discussion_points`, `meeting_decisions`, `meeting_action_items`, named constraints/indexes, central cross-module FKs

| Artifact | Count | Actual |
|---|---|---|
| Migrations | 5 | `20260903050237_InitialInternalFoundation`, `20260908212048_AddSharedAuditFoundation`, `20260908212823_AddEmployeeProfiles`, `20260909194410_AddCalendarEntries`, `20260910165614_AddMeetingDetails` |
| Migration designers | 5 | Matching `.Designer.cs` files |
| Model snapshots | 1 | `InternalSystemDbContextModelSnapshot` |
| Production `DbContext` | 1 | `InternalSystemDbContext` |
| Central migration stream | 1 | `A.Square.InternalSystem.Persistence` |

Meeting Details backend is **implemented**. [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified**. Migration `20260910165614_AddMeetingDetails` is validated; migrations 1–4 remain unchanged. Inventory: **5 / 5 / 1 / 1 / 1**. Recurrence remains deferred. **Revision-history limitation (MD-16):** updating summary/notes overwrites live values; Shared Audit does not store raw text; V1 cannot reconstruct earlier summary/note versions.

## Vendor Directory sequence (Accepted / owner-ratified; backend implemented)

Documentation packet status: **Accepted / owner-ratified** via [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md), with matching Accepted sections in [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md). Vendor Directory backend and migration `20260918202831_AddVendorDirectory` are **implemented**.

Additive order (does not change migrations 1–5):

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify)
2. `20260908212048_AddSharedAuditFoundation` (implemented; do not modify)
3. `20260908212823_AddEmployeeProfiles` (implemented; do not modify)
4. `20260909194410_AddCalendarEntries` (implemented; do not modify)
5. `20260910165614_AddMeetingDetails` (implemented; do not modify)
6. `20260918202831_AddVendorDirectory` (implemented) — `internal.vendors`, `vendor_contacts`, `vendor_service_offerings`, and `vendor_links`

| Artifact | Count | Actual |
|---|---|---|
| Migrations | 6 | `20260903050237_InitialInternalFoundation`, `20260908212048_AddSharedAuditFoundation`, `20260908212823_AddEmployeeProfiles`, `20260909194410_AddCalendarEntries`, `20260910165614_AddMeetingDetails`, `20260918202831_AddVendorDirectory` |
| Migration designers | 6 | Matching `.Designer.cs` files |
| Model snapshots | 1 | `InternalSystemDbContextModelSnapshot` |
| Production `DbContext` | 1 | `InternalSystemDbContext` |
| Central migration stream | 1 | `A.Square.InternalSystem.Persistence` |

Vendor Directory backend is **implemented**. [D-012](decisions/D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified**. Migration `20260918202831_AddVendorDirectory` is validated; migrations 1–5 remain unchanged. Inventory: **6 / 6 / 1 / 1 / 1**.

## Task Management sequence (Accepted / owner-ratified; backend implemented)

Documentation packet status: **Accepted / owner-ratified** via [D-013](decisions/D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md), with matching Accepted sections in [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md). Task Management backend is **implemented** (migration `20260920005925_AddTaskManagement`).

Additive order (does not change migrations 1–6):

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify)
2. `20260908212048_AddSharedAuditFoundation` (implemented; do not modify)
3. `20260908212823_AddEmployeeProfiles` (implemented; do not modify)
4. `20260909194410_AddCalendarEntries` (implemented; do not modify)
5. `20260910165614_AddMeetingDetails` (implemented; do not modify)
6. `20260918202831_AddVendorDirectory` (implemented; do not modify)
7. `20260920005925_AddTaskManagement` — `internal.tasks`, `task_assignments`, and `task_assignment_status_history`

| Artifact | Count | Actual |
|---|---|---|
| Migrations | 7 | Existing six plus `20260920005925_AddTaskManagement` |
| Migration designers | 7 | Matching `.Designer.cs` files |
| Model snapshots | 1 | `InternalSystemDbContextModelSnapshot` |
| Production `DbContext` | 1 | `InternalSystemDbContext` |
| Central migration stream | 1 | `A.Square.InternalSystem.Persistence` |

Inventory: **7 / 7 / 1 / 1 / 1**. Migrations 1–6 and their designers remain byte-for-byte unchanged. No Meeting Details `linked_task_id` is included.

## Files Repository sequence (Accepted / owner-ratified; backend implemented)

Documentation packet status: **Accepted / owner-ratified** via [D-014](decisions/D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md), with matching Accepted sections in [`PHYSICAL_DATA_MODEL.md`](PHYSICAL_DATA_MODEL.md) and [`DATABASE_CONSTRAINTS_AND_INDEXES.md`](DATABASE_CONSTRAINTS_AND_INDEXES.md). Files Repository / File Storage backend is **implemented** (migration `20260920151313_AddFilesRepository`). Automated validation complete. Manual acceptance pending.

Additive order (does not change migrations 1–7):

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify)
2. `20260908212048_AddSharedAuditFoundation` (implemented; do not modify)
3. `20260908212823_AddEmployeeProfiles` (implemented; do not modify)
4. `20260909194410_AddCalendarEntries` (implemented; do not modify)
5. `20260910165614_AddMeetingDetails` (implemented; do not modify)
6. `20260918202831_AddVendorDirectory` (implemented; do not modify)
7. `20260920005925_AddTaskManagement` (implemented; do not modify)
8. `20260920151313_AddFilesRepository` — `internal.stored_file_objects`, `repository_files`, `repository_file_versions`, and `repository_file_access_audit_events`

| Artifact | Count | Actual |
|---|---|---|
| Migrations | 8 | Existing seven plus `20260920151313_AddFilesRepository` |
| Migration designers | 8 | Matching `.Designer.cs` files |
| Model snapshots | 1 | `InternalSystemDbContextModelSnapshot` |
| Production `DbContext` | 1 | `InternalSystemDbContext` |
| Central migration stream | 1 | `A.Square.InternalSystem.Persistence` |

Inventory: **8 / 8 / 1 / 1 / 1**. Migrations 1–7 and their designers remain byte-for-byte unchanged.

## Employment Portal V1 — migration 9 (implemented)

Documentation packet status: **Accepted / owner-ratified** via [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md). Employment Portal backend is **implemented**. Migration **9** is generated.

Additive order after Files Repository (does not change migrations 1–8):

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify)
2. `20260908212048_AddSharedAuditFoundation` (implemented; do not modify)
3. `20260908212823_AddEmployeeProfiles` (implemented; do not modify)
4. `20260909194410_AddCalendarEntries` (implemented; do not modify)
5. `20260910165614_AddMeetingDetails` (implemented; do not modify)
6. `20260918202831_AddVendorDirectory` (implemented; do not modify)
7. `20260920005925_AddTaskManagement` (implemented; do not modify)
8. `20260920151313_AddFilesRepository` (implemented; do not modify)
9. `20260921153136_ExpandEmploymentPortalOperations` — replace only named CHECK `ck_employment_change_sets_operation_type` so it permits exactly: Hire, Activate, Deactivate, Reactivate, Promote, Transfer, RevokeDepartment, AssignRole, RevokeRole, CommitteeChange, UpdateEmployee, CeoHandover

| Artifact | Count | Actual |
|---|---|---|
| Migrations | 9 | Existing eight plus `20260921153136_ExpandEmploymentPortalOperations` |
| Migration designers | 9 | Matching `.Designer.cs` files |
| Model snapshots | 1 | `InternalSystemDbContextModelSnapshot` |
| Production `DbContext` | 1 | `InternalSystemDbContext` |
| Central migration stream | 1 | `A.Square.InternalSystem.Persistence` |

Inventory: **9 / 9 / 1 / 1 / 1**. Migrations 1–8 and their designers remain byte-for-byte unchanged.

| **Employment Portal migration gate:** Migrations 1–8 remain byte-identical. Migration 9 must not recreate workforce tables, add donor audit tables, or introduce alternate concurrency fields. |
|---|
