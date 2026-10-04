# D-015 — Employment Portal Physical and Behavior

- Status: **Accepted / owner-ratified** (authoritative documentation ready; backend **implemented**; automated validation **complete**; manual acceptance pending)
- Date: 2026-09-21
- Owner: Employment Portal (logical write owner of workforce employment tables); Shared Organization (departments, organizational groups, organizational-group memberships); Authentication integration (`employee_identity_links`); Authorization foundation (`roles`); Profiles (`employee_profiles`); Shared Audit/Integration (`shared_audit_events`)
- Related: [D-001](D-001-JOB-TITLE-SOURCE-OF-TRUTH.md), [D-002](D-002-ROLE-AND-COMMITTEE-SEPARATION.md), [D-003](D-003-DEPARTMENT-MEMBERSHIP-HISTORY.md), [D-006](D-006-CEO-AUTHORITY-AND-PRIVACY.md), [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-008](D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md), [D-011](D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md), [AUTHENTICATION_HANDOFF_CONTRACT.md](../AUTHENTICATION_HANDOFF_CONTRACT.md), [MODULE_OWNERSHIP.md](../MODULE_OWNERSHIP.md), [PHYSICAL_DATA_MODEL.md](../PHYSICAL_DATA_MODEL.md), [DATABASE_CONSTRAINTS_AND_INDEXES.md](../DATABASE_CONSTRAINTS_AND_INDEXES.md)

## Status and authority

This record is **Accepted / owner-ratified** and governs Employment Portal V1 product behavior, authorization/disclosure, audit boundaries, concurrency/idempotency, lifecycle, CEO handover, API principles, ownership boundaries, donor reconciliation, and additive migration **9**. Conflicting older Employment Portal wording in Wave-4 requirements, the logical canonical model, RBAC summaries, donor branch material (`200ad37`), Bootstrap/Portal coordination notes, or EP-0 analysis that contradicts the owner-ratified decisions below is superseded by this record per the documentation authority order.

- Product/feature name: **Employment Portal**
- Module root: `src/Modules/EmploymentPortal` (Api / Application / Domain / Infrastructure)
- Existing Bootstrap/D-011 application-contract area remains: `src/Modules/Employment` (do **not** rename or merge into EmploymentPortal)
- API base: `/api/v1/employment`
- **No frontend** in this integration
- Backend status: **implemented**; automated validation complete; manual acceptance pending
- Migration **9**: `20260921153136_ExpandEmploymentPortalOperations` — additive replacement of `ck_employment_change_sets_operation_type` only
- Inventory after migration 9: **9 / 9 / 1 / 1 / 1**
- Cross-module contracts (exact names):
  - `IEmployeeIdentityLinkQueryService` (Authentication-owned verify-only)
  - `IOrganizationalGroupMembershipCommandService` (Organization-owned committee assign/revoke)
  - `IEmployeeProfileProvisioningService` (Profiles-owned empty profile provision)
- Shared Audit denial: module `EmploymentPortal`, action `EmploymentPortalAccessDenied`, outcome `Denied`; resource type `Employee` (target routes) or `EmploymentPortal` (collection/create/handover) with null resource id for collection denials
- Donor attribution reference (not merged wholesale): commit `200ad37d18a6ea3627914ad1daa55482875ad130`, Omar Abualrub

| **Migration gate:** Migrations **1–8**, their designers, and their migration bodies remain byte-for-byte unchanged. Migration **9** is generated and validates only the named CHECK expansion. |
|---|

### Distinctions this record requires

| Concern | Rule |
|---|---|
| Logical table ownership | Employment Portal is the logical production write owner of the six workforce employment tables listed in EP-1 |
| Physical mapping location | Existing Organization Domain entities + Organization model contributor + central `InternalSystemDbContext` remain authoritative; do not duplicate aggregates or create a second DbContext/schema |
| Cross-module contracts | Identity-link verification (Authentication); empty profile provisioning (Profiles); Administration Committee membership changes (Organization); Shared Audit denial writes (Shared Audit) |
| Bootstrap versus Portal | [D-011](D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md) / `Bootstrap.Cli` remain separate non-HTTP Development/non-production workflows; they are **not** replaced by Employment Portal HTTP |

---

## EP-1 — Ownership and architecture

1. Existing workforce tables remain authoritative and must be reused:
   - `employees`
   - `employee_status_history`
   - `employee_job_assignments`
   - `employee_department_memberships`
   - `employee_role_assignments`
   - `employment_change_sets`
2. Employment Portal is their **logical production write owner**.
3. Do **not** create duplicate employee/workforce aggregates, tables, schemas, or DbContexts.
4. Reuse existing `Organization.Domain` workforce entities and the central `InternalSystemDbContext`.
5. Authentication remains the sole write owner of `employee_identity_links`.
6. Shared Organization remains the sole write owner of `departments`, `organizational_groups`, and `organizational_group_memberships`.
7. Employment Portal may change Administration Committee membership **only** through an Organization-owned application contract. It must not directly map or own organizational-group entities.
8. Authorization foundation remains owner of the `roles` catalog.
9. Profiles remains owner of `employee_profiles`. Employee creation must invoke the existing Profiles provisioning contract in the **same transaction**; Employment Portal must not write profile rows directly.
10. `Bootstrap.Cli` and D-011 remain separate non-HTTP bootstrap workflows. Bootstrap is not replaced by Employment Portal.

Implemented module layout:

1. `A.Square.InternalSystem.EmploymentPortal.Api`
2. `A.Square.InternalSystem.EmploymentPortal.Application`
3. `A.Square.InternalSystem.EmploymentPortal.Domain` (commands/policies/value objects only; no duplicate employee table aggregate)
4. `A.Square.InternalSystem.EmploymentPortal.Infrastructure` (DI/composition only; **no** reference to writable central Persistence)

Central Persistence owns future Employment Portal command/query implementations, employment snapshot validation reuse, Shared Audit denial writes for Portal denials, and composition of Organization/Profiles/Authentication contracts. No fifth Employment Portal Persistence project.

Namespaces use `A.Square.InternalSystem.EmploymentPortal...` and do not contain `.Modules.`.

---

## EP-2 — Authorization and disclosure

1. Every Employment Portal route requires a resolved **active** employee caller.
2. Anonymous, unresolved, or inactive callers receive **401**.
3. Only an **active CEO** may access Employment Portal list, detail, history, or mutation routes.
4. An authenticated active **non-CEO** receives a **generic 403**:
   - Do **not** reveal that CEO authority is required.
   - Perform this authorization **before** target lookup, concurrency/header validation, or request-body parsing.
   - Record exactly one privacy-safe Shared Audit denial.
   - Do **not** create an employment change set for a denied request.
5. For an authorized CEO:
   - Existing employee → normal result
   - Missing employee → **404**
   - Stale UUID `rowVersion` → **409**
   - Invalid lifecycle/domain state → **422**
   - Invalid JSON/property/header/value → **400**
6. Administration, Head, Employee role, and Administration Committee membership grant **no** Employment Portal authority.
7. Profiles directory authorization remains unchanged and separate.

### Authorization / disclosure matrix

| Operation | Active CEO | Active non-CEO | Anonymous / unresolved / inactive |
|---|---|---|---|
| List / get / history | Allow (404 only when CEO targets missing employee) | Generic **403** + one Shared Audit denial; no change set | **401** |
| Create / PATCH corrections / activate / deactivate / reactivate / promote / transfer / revoke department / assign|revoke role / committee assign|revoke via Organization contract / CEO handover | Allow under domain rules | Generic **403** + one Shared Audit denial; no change set | **401** |
| Identity-link mutation endpoints | **Not offered in V1** | **Not offered** | **Not offered** |

---

## EP-3 — Audit boundaries

1. Successful Employment Portal mutations write:
   - exactly one append-only `employment_change_sets` row;
   - a status-history row when employee status changes;
   - **no** duplicate successful Shared Audit event.
2. Denied non-CEO Portal attempts write:
   - one privacy-safe Shared Audit denial;
   - **no** employment change set;
   - **no** status-history row.
3. Read successes do **not** create employment change sets.
4. Shared Audit denial snapshots must **exclude**: employee number, display name, work email, job title, reason, department name, role names/codes, committee/group names, identity-link identifiers or provider data.
5. Employment snapshots remain typed, snake_case, schema-versioned, and validated by `internal.is_valid_employment_snapshot(jsonb)` / the existing allowlist.
6. Mutation reasons may be stored only where already permitted by the Employment audit/history model; never place raw reasons in Shared Audit denial snapshots.

---

## EP-4 — Concurrency and idempotency

1. UUID `employees.row_version` remains the concurrency token. Donor `long` / integer row versions are **rejected**.
2. Every mutation requires a current row version (except create, which establishes the initial token).
3. Every mutation requires a UUID `X-Correlation-Id`, stored as the unique `employment_change_sets.correlation_id`.
4. Replaying the same correlation ID for the **same normalized command** must be idempotent and must not create duplicate history/change-set rows.
5. Reusing a correlation ID for a different employee, operation, actor, or normalized payload returns **409**.
6. Status-changing mutations additionally require UUID `X-Operation-Id`, stored in `employee_status_history.operation_id`.
7. Replaying the same operation ID for the same status transition is an idempotent success/no-op.
8. Reusing an operation ID for a conflicting employee or transition returns **409**.
9. Authorization occurs **before** requiring/parsing either ID header.
10. Idempotent retries must not rotate the employee row version or timestamps and must not duplicate audit/history.

---

## EP-5 — Employee creation / onboarding

1. Create produces `PendingOnboarding`.
2. Required create data: immutable employee number; display name; work email; hired-at instant; initial job title; initial role assignments; department where required by role; reason.
3. Normalize and validate employee number, display name, work email, job title, role codes, and reason using current repository conventions.
4. Work email normalization and uniqueness remain authoritative (`normalized_work_email`).
5. Employee number is **immutable** after creation.
6. Current job title exists only through an active `employee_job_assignments` row (D-001).
7. Department rules:
   - Employee and Head require an active department.
   - Head scope must equal the active department.
   - Administration and CEO must not have an active department.
   - Existing uniqueness/cap constraints remain authoritative.
8. Hire creates the initial status-history record as `PendingOnboarding → PendingOnboarding` because the physical schema forbids null `previous_status`.
9. Hire writes one `Hire` change set and provisions the empty Profiles row in the same transaction.
10. Creating an employee does **not** create or modify an identity link.

---

## EP-6 — Identity-link boundary

1. Employment Portal exposes **no** identity-link create, update, delete, or handoff-request endpoint in V1.
2. Authentication owns all identity-link mutations.
3. Employment Portal may only use an approved Authentication application contract to **verify** that an active identity link exists.
4. Activation and reactivation require an active identity link.
5. Deactivation does not delete or rewrite the identity link. Active-employee resolution continues to fail closed because the employee is deactivated.

---

## EP-7 — Authoritative field corrections

1. V1 includes a strict PATCH for `displayName` and `workEmail` only.
2. PATCH requires `rowVersion`, reason, and correlation ID.
3. Employee number is permanently immutable after hire.
4. PATCH cannot alter status, job, department, roles, committee membership, or identity links.
5. Successful correction uses operation type `UpdateEmployee`.

---

## EP-8 — Lifecycle

Authoritative statuses: `PendingOnboarding`, `Active`, `Deactivated`.
**No** `Suspended` or `Terminated` status exists in V1.

Allowed transitions:

| From | To | Operation |
|---|---|---|
| (create) | PendingOnboarding | Hire |
| PendingOnboarding | Active | Activate |
| PendingOnboarding | Deactivated | Deactivate |
| Active | Deactivated | Deactivate |
| Deactivated | Active | Reactivate |

### Deactivation

1. Ends all active job assignments, department memberships, role assignments, and Administration Committee memberships (committee ends **through the Organization contract**).
2. Preserves all historical rows.
3. Does not hard-delete the employee, profile, identity link, history, or change sets.
4. Cannot deactivate the active CEO; CEO handover must occur first.
5. Uses operation type `Deactivate`.

### Reactivation

1. Requires an active Authentication-owned identity link.
2. Must receive fresh, explicit: job title; department according to role rules; non-conflicting role assignments; reason.
3. Creates **new** job, department, and role history rows.
4. Never reopens or silently restores ended rows.
5. Does **not** automatically restore prior committee membership.
6. Committee membership may be assigned separately after reactivation through the Organization-owned contract.
7. Uses operation type `Reactivate`.

---

## EP-9 — Employment operations (V1)

Included:

- List employees
- Get employee employment aggregate/history
- Create/onboard
- Correct display name / work email (`UpdateEmployee`)
- Activate / Deactivate / Reactivate
- Promote / change job title
- Transfer / change department
- Revoke department
- Assign role / Revoke role
- Assign / revoke Administration Committee membership through Organization contract
- Atomic CEO handover

All mutations require a bounded nonempty reason. Historical rows are never updated to manufacture a different past state; current rows are ended and new rows are appended where applicable.

---

## EP-10 — CEO handover

CEO handover is included in V1 and must be **one atomic transaction**.

1. Caller must be the current active CEO.
2. Incoming CEO must: be an existing active employee; have an active Authentication-owned identity link; have a current row version; have no active department membership; have no active Head scope; satisfy all CEO uniqueness constraints.
3. The outgoing CEO remains `Active`.
4. The handover request must explicitly provide the outgoing CEO’s valid post-handover: job title; department ID when required; non-CEO role assignments; reason; current outgoing and incoming row versions.
5. Outgoing post-handover roles must not contain CEO.
6. Employee or Head requires a department; Administration forbids a department; Head scope must match the department.
7. Committee membership is not inferred or automatically granted by role changes.
8. The transaction must: end the outgoing CEO role; assign the incoming CEO role; end/replace the outgoing CEO’s current job/department/role facets as required; create the outgoing CEO’s explicit new current facets; maintain exactly one active CEO at commit; write one `CeoHandover` employment change set; rotate both employee row versions; create no transient externally visible zero-CEO or two-CEO state.
9. Any failure rolls back the entire handover.
10. Replaying the same correlation ID with the identical handover is an idempotent no-op; conflicting reuse returns **409**.

---

## EP-11 — Roles, departments, and committee invariants

Preserve all existing database invariants, including:

- at most one active department membership per employee;
- at most one active job assignment per employee;
- one active Head per department;
- Head scope equals active department;
- exactly one active CEO after any CEO handover;
- no fixed limit on active global Administration role holders (D-048 supersedes the former two-holder cap);
- Administration and CEO have no active department;
- organizational committee membership is explicit and never inferred from roles;
- history is retained;
- workforce foreign keys remain `RESTRICT` / `NO ACTION`;
- no employee hard-delete endpoint.

Do not silently weaken existing triggers or indexes.

---

## EP-12 — Physical model and migration 9

1. Migrations **1–8** must remain byte-identical.
2. Employment Portal must reuse the current tables. Do not recreate them.
3. Migration **9** is additive and limited to replacing the existing check constraint `ck_employment_change_sets_operation_type` so it permits exactly the twelve values in the catalog below.
4. Use the existing actual constraint name `ck_employment_change_sets_operation_type` discovered from `InitialInternalFoundation` / the model snapshot; do not invent a parallel CHECK.
5. Recommended migration name suffix: `ExpandEmploymentPortalOperations` (implemented as `20260921153136_ExpandEmploymentPortalOperations`).
6. Do not add new tables, duplicate columns, alternate concurrency fields, or donor audit tables.
7. Migration **9** is generated and applied only in disposable validation environments; migrations 1–8 remain byte-identical.

### Exact twelve-value `operation_type` catalog

1. `Hire`
2. `Activate`
3. `Deactivate`
4. `Reactivate`
5. `Promote`
6. `Transfer`
7. `RevokeDepartment`
8. `AssignRole`
9. `RevokeRole`
10. `CommitteeChange`
11. `UpdateEmployee`
12. `CeoHandover`

---

## EP-13 — API and response principles

V1 route family: `/api/v1/employment`

Conventions:

- camelCase JSON
- strict property allowlists; duplicate/unknown property rejection
- authorization before body parsing
- paginated list envelope; bounded `page` / `pageSize`; deterministic ordering; normalized filters
- **201** create; **200** successful mutations and idempotent retries
- **400** malformed/invalid request syntax
- **401** missing/unresolved/inactive caller
- **403** active non-CEO (generic)
- **404** authorized CEO requesting a missing employee
- **409** stale concurrency or conflicting ID reuse
- **422** invalid lifecycle/domain transitions

### Proposed V1 route inventory

| Method | Path | Purpose | Notes |
|---|---|---|---|
| GET | `/api/v1/employment/employees` | List employees | Paginated; CEO only |
| GET | `/api/v1/employment/employees/{employeeId}` | Get employment aggregate/history | CEO only; 404 if missing |
| POST | `/api/v1/employment/employees` | Create/onboard | `Hire`; 201; no identity link |
| PATCH | `/api/v1/employment/employees/{employeeId}` | Correct `displayName` / `workEmail` | `UpdateEmployee`; allowlisted fields only |
| POST | `/api/v1/employment/employees/{employeeId}/activate` | Activate | Requires active identity link; `X-Operation-Id` |
| POST | `/api/v1/employment/employees/{employeeId}/deactivate` | Deactivate | Ends active facets; cannot deactivate active CEO |
| POST | `/api/v1/employment/employees/{employeeId}/reactivate` | Reactivate | Fresh job/dept/roles; identity link required |
| POST | `/api/v1/employment/employees/{employeeId}/promote` | Promote / change job title | Ends prior active job; appends new |
| POST | `/api/v1/employment/employees/{employeeId}/transfer` | Transfer / change department | Ends prior active membership; appends new |
| POST | `/api/v1/employment/employees/{employeeId}/department/revoke` | Revoke department | `RevokeDepartment` |
| POST | `/api/v1/employment/employees/{employeeId}/roles` | Assign role | `AssignRole` |
| POST | `/api/v1/employment/employees/{employeeId}/roles/{roleCode}/revoke` | Revoke role | `RevokeRole`; CEO role only via handover |
| POST | `/api/v1/employment/employees/{employeeId}/committee-memberships` | Assign committee membership (any active committee per D-042) | Via Organization contract; `CommitteeChange` |
| POST | `/api/v1/employment/employees/{employeeId}/committee-memberships/{membershipId}/revoke` | Revoke committee membership | Via Organization contract; `CommitteeChange` (route key is the membership id, matching the implementation) |
| POST | `/api/v1/employment/ceo/handover` | Atomic CEO handover | `CeoHandover`; dual row versions |

Committee management routes (`/permissions`, `/committees…`) are defined by [D-042](D-042-COMMITTEE-PERMISSIONS.md).
`Employees.View` permission holders may use the list and detail GET routes read-only; every mutation remains CEO-only.

Headers: `X-Correlation-Id` (all mutations); `X-Operation-Id` (status-changing mutations).
Do **not** expose identity-link mutation routes.

### Representative request fields (documentation contract)

| Operation | Required fields (conceptual) |
|---|---|
| Create | `employeeNumber`, `displayName`, `workEmail`, `hiredAt`, `jobTitle`, `initialRoleCodes`, `departmentId` when required, `reason` |
| PATCH | `rowVersion`, `reason`, allowlisted `displayName` and/or `workEmail` |
| Activate / Deactivate | `rowVersion`, `reason` |
| Reactivate | `rowVersion`, `reason`, fresh `jobTitle`, role plan, `departmentId` when required |
| Promote | `rowVersion`, `jobTitle`, `reason` |
| Transfer | `rowVersion`, `departmentId`, `reason` |
| Revoke department | `rowVersion`, `reason` |
| Assign role | `rowVersion`, `roleCode`, `reason` |
| Revoke role | `rowVersion`, `reason` |
| Committee assign | `rowVersion`, `organizationalGroupId`, `reason` |
| Committee revoke | `rowVersion`, `reason` |
| CEO handover | `incomingEmployeeId`, `outgoingExpectedRowVersion`, `incomingExpectedRowVersion`, outgoing post-handover `jobTitle`, `departmentId` when required, non-CEO `roleCodes`, `reason` |

Exact JSON property names and envelope shapes are ratified here at the documentation level; implementation must follow current Host/minimal-API strict-parser conventions used by Profiles/Vendor/Task/Files modules.

---

## Donor reconciliation

### Superseded (do not bring forward)

- Duplicate Employment/Foundation employee entities
- Donor EF contributor for workforce tables
- Direct Infrastructure → Persistence dependency
- Donor `long` row version
- Separate donor `AuditEvent` writes
- Direct identity-link table access
- Employment ownership of organizational-group entities
- Nullable initial `previous_status`
- Donor constraint names and migration history
- Wholesale donor route/controller architecture

### Preserved conceptually

- CEO-only authority
- `PendingOnboarding` / `Active` / `Deactivated` lifecycle
- No hard delete
- Historical job/department/role/status records
- Activation identity-link prerequisite
- Explicit committee membership
- Atomic CEO handover
- Donor Feature11 behavioral test intent (CEO gate, identity activation prerequisite, no hard delete, validator hygiene)

---

## Implementation status

Backend **implemented** under this record:

1. Module projects under `src/Modules/EmploymentPortal` without touching migrations 1–8 bodies.
2. Additive migration 9 `20260921153136_ExpandEmploymentPortalOperations` replacing only `ck_employment_change_sets_operation_type`.
3. Authorization, concurrency, idempotency, lifecycle, handover, Organization-contract committee, Profiles provisioning, and automated tests.
4. Architecture tests for EmploymentPortal naming, identity-link query consumers, and Persistence fan-out rules.

Automated validation complete. Manual acceptance pending. This record alone does not authorize Host Design-package changes beyond what implementation already required.
