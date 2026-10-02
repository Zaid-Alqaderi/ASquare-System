# D-042 — Committee Permissions

- Status: **Accepted / owner-ratified** (owner instruction to implement, 2026-09-29)
- Date: 2026-09-29
- Owner: Organization (sole write owner of every table below); Employment Portal owns the CEO management surface
- Amends: [D-028](D-028-IDENTITY-VS-ORGANIZATION.md) ("Authorization model" row), [D-002](D-002-ROLE-AND-COMMITTEE-SEPARATION.md)
- Related: [D-006](D-006-CEO-AUTHORITY-AND-PRIVACY.md), [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-015](D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md)

## Context

D-028 removed Identity's permission system and fixed authorization as "Organization role codes plus Administration
Committee membership". The owner now requires committees that carry a set of permissions, extend them to their
members, and allow per-member extra permissions, all managed from the Employment Portal.

## Decision

1. **Committees are `organizational_groups`.** Any number of committees may exist. The seeded
   `ADMINISTRATION_COMMITTEE` becomes a *system* committee (`is_system = true`): it cannot be renamed or deactivated,
   and every existing rule that checks its group code (D-002, D-005, D-009, D-010, D-012) is unchanged.
2. **Permissions are additive only.** Effective authority for any check is
   `existing role/committee rule OR caller holds permission P`. Permissions never remove or reduce access, and there
   is no deny.
3. **Effective permissions** for an employee = union of
   - active permission grants of every *active* committee in which the employee has an *active* membership, and
   - active member-specific grants on those active memberships.
   Ending a membership or deactivating a committee removes its contribution immediately; rows are kept as history.
4. **Permission catalog is code-owned.** `BuildingBlocks …Authorization.PermissionCodes` is the single source of the
   catalog; the `permissions` table is seeded from it with `HasData`, so foreign keys reject unknown codes.
5. **Identity still has no permission system.** Permissions are Organization data resolved into
   `CurrentEmployeeAuthorizationContext.Permissions` by the request-identity resolver (D-035). The JWT carries none.

## Guardrails

- Only the active CEO may create, edit, deactivate or reactivate committees, change committee permissions, add or
  remove members, or change member permissions. This authority is **not** a grantable permission.
- Employment Portal mutations stay CEO-only. `Employees.View` grants read-only employee list/detail, committee list/detail and permission-catalog access.
- Chat has no grantable permissions; the CEO and permission holders gain no access to private Chat content (D-006).
- `Credentials.Administer` never allows suspending CEO or `Administration` holders; `ProtectedRoleCodes` is unchanged.
- `Vendors.View` returns list summaries only (no contacts, address, notes, offerings or links); detail needs
  `Vendors.Open` (or `Vendors.Edit`). The Vendors page reads `GET /api/v1/vendors/capabilities` (D-012) because baseline
  vendor access (Events membership, Events Head, Administration Committee) is not visible in `/me/permissions`.
- `Calendar.ClientMeetings.View` and `Calendar.Projects.Manage` are enforced both in `CalendarAuthorization` and in
  the `CalendarVisibility.WhereVisibleTo` query, so hidden entries cannot leak through lists, counts or searches.
- Deferred, not in the catalog: `WebsiteSettings.Manage` and `Submissions.Manage`. Both surfaces currently allow any
  active employee, so an additive permission would grant nothing; tightening them is a separate decision.

## Permission catalog (V1)

| Code | Module | Grants (in addition to the existing rule) |
|---|---|---|
| `Cms.Edit` | Website CMS | Read and edit draft CMS content |
| `Cms.Publish` | Website CMS | Read CMS drafts and publish them |
| `Vendors.View` | Vendor Directory | List vendors |
| `Vendors.Open` | Vendor Directory | List vendors and open vendor detail |
| `Vendors.Edit` | Vendor Directory | View, open, create, update and archive vendors |
| `Employees.View` | Employment Portal | Read-only employee list and detail |
| `Calendar.ClientMeetings.View` | Calendar | View client meetings (and their meeting details) |
| `Calendar.Projects.Manage` | Calendar | View, create and manage `Project` entries of either scope |
| `Tasks.ViewAll` | Task Management | View every task |
| `Tasks.AssignAny` | Task Management | Assign any active employee |
| `Projects.ViewAll` | Projects | View every project |
| `Projects.ManageAll` | Projects | View and manage every project |
| `Files.ManageAll` | Files Repository | Manage (and see archived) files of any owner |
| `Services.ManageAll` | Organization services | Manage the service catalog of any department |
| `Careers.ManageAll` | Careers | Create and manage career opportunities for any department |
| `Profiles.EditAny` | Profiles | Edit any employee's permitted profile fields |
| `Credentials.Administer` | Identity | Suspend/restore credentials of non-protected employees |

## Physical model (`internal` schema, owner: Organization)

```mermaid
erDiagram
    organizational_groups ||--o{ organizational_group_permission_grants : grants
    organizational_groups ||--o{ organizational_group_memberships : members
    organizational_group_memberships ||--o{ organizational_group_membership_permission_grants : overrides
    permissions ||--o{ organizational_group_permission_grants : code
    permissions ||--o{ organizational_group_membership_permission_grants : code
    employees ||--o{ organizational_group_memberships : employee
```

### `organizational_groups` (altered)

| Column | Type | Notes |
|---|---|---|
| `description` | `varchar(2000)` null | New |
| `is_system` | `boolean` not null default `false` | New; `true` for `ADMINISTRATION_COMMITTEE` |

### `permissions` (new, seeded reference data)

| Column | Type | Notes |
|---|---|---|
| `code` | `varchar(100)` | `pk_permissions` |
| `module` | `varchar(64)` not null | |
| `display_name` | `varchar(200)` not null | |
| `description` | `varchar(1000)` not null | |

### `organizational_group_permission_grants` (new)

| Column | Type | Notes |
|---|---|---|
| `id` | `uuid` | `pk_organizational_group_permission_grants` |
| `organizational_group_id` | `uuid` not null | `fk_organizational_group_permission_grants_group` → `organizational_groups`, RESTRICT |
| `permission_code` | `varchar(100)` not null | `fk_organizational_group_permission_grants_permission` → `permissions`, RESTRICT |
| `granted_at` | `timestamptz` not null | |
| `granted_by_employee_id` | `uuid` not null | `fk_…_granted_by_employee` → `employees`, RESTRICT |
| `revoked_at` | `timestamptz` null | |
| `revoked_by_employee_id` | `uuid` null | `fk_…_revoked_by_employee` → `employees`, RESTRICT |

- `ux_organizational_group_permission_grants_active` unique (`organizational_group_id`, `permission_code`) where `revoked_at IS NULL`.
- `ck_organizational_group_permission_grants_revocation`: `revoked_at IS NULL AND revoked_by_employee_id IS NULL` or both set with `revoked_at >= granted_at`.

### `organizational_group_membership_permission_grants` (new)

Same shape as above with `organizational_group_membership_id` (→ `organizational_group_memberships`, RESTRICT)
instead of `organizational_group_id`; constraint and index names use the
`organizational_group_membership_permission_grants` prefix.

### Migration

One migration, `AddCommitteePermissions`, ordered after `AddWebsiteBookingHorizon`. It alters no published migration
and does not touch public-owned tables. The employment snapshot allowlist is unchanged.

## Concurrency, audit and API

- The committee `row_version` guards committee info, committee permission and member permission changes.
- Member add/remove reuse the Organization membership contract and still write one `CommitteeChange`
  `employment_change_sets` row for the employee (D-015 EP-3).
- Committee create/update/deactivate/reactivate and permission changes write Shared Audit events
  (module `Organization`, resource `OrganizationalGroup`) with before/after snapshots of the committee's permission
  codes and, for member changes, the membership id and its codes.
- Routes (all under `/api/v1/employment`, CEO-only unless noted; `X-Correlation-Id` required on mutations):
  `GET /permissions`, `GET /committees`, `GET /committees/{id}` (CEO or `Employees.View`), `POST /committees`,
  `PATCH /committees/{id}`, `POST /committees/{id}/deactivate`, `POST /committees/{id}/reactivate`,
  `PUT /committees/{id}/permissions`, `POST /committees/{id}/members`,
  `POST /committees/{id}/members/{membershipId}/revoke`, `PUT /committees/{id}/members/{membershipId}/permissions`.
- `GET /api/v1/organization/me/permissions` returns the caller's effective codes (any active employee).
