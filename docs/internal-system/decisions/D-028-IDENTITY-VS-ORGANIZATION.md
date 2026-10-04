# D-028 — Identity vs Organization: Employees, Roles and Authentication

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Repository owner (ratified in Phase 0); implemented by the shared foundation and migration maintainer
- Related: [D-001](D-001-JOB-TITLE-SOURCE-OF-TRUTH.md), [D-002](D-002-ROLE-AND-COMMITTEE-SEPARATION.md), [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-015](D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md), [D-029](D-029-IDENTITY-MODULE-RATIFICATION.md), [D-033](D-033-MIGRATION-HISTORY-REGENERATION.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md), [D-035](D-035-REQUEST-IDENTITY-ADAPTER.md)
- Decision label in the Phase 0 brief: **D1**

## Context

The integration branch contains two models of the same people and the same authority:

- **Organization** (`employees`, `roles`, `employee_role_assignments`, `employee_department_memberships`, `employee_status_history`, `employment_change_sets`, `employee_identity_links`, migration 1) is the ratified employment model (D-001 … D-015).
- **Identity** (`identity_employees`, `identity_roles`, `identity_employee_roles`, `identity_permissions`, `identity_role_permissions`, plus credentials, sessions, MFA, workers and machine clients; migrations 4, 5, 8, 9, 10) is an unratified second employee model with its own status enum (`Pending`, `Active`, `Suspended`, `Locked`, `Disabled`, `Offboarded`), its own role system, its own permission system, a dev-only `/api/v1/employees` API, and a seeder that writes Organization's tables directly.

Consequences observed at `4eeb5e6` (Phase 0 evidence): two employee identifiers, so the JWT `sub` is not `employees.id`; the request-identity path resolves subjects through `employee_identity_links`; the role codes `CEO`, `Administration`, `HeadOfDepartment` and `Employee` are redefined in 7 places (see `phase-0/WRITE_OWNERSHIP_MATRIX.md` §6); Chat authorizes through an Identity permission (`Chat.Use`) rather than employment status; and `AGENTS.md` §6, `AUTHENTICATION_HANDOFF_CONTRACT.md` line 3 and `CANONICAL_DATA_MODEL.md` line 38 still say the backend stores no passwords, which is no longer true.

The public website and the internal app launch on a fixed date under two weeks away, on a production-only deployment with no non-local database migrated. Changes that fix duplicated models must land before the first production migration.

## Decision

| Question | Decision |
|---|---|
| Are human passwords and MFA in scope for the backend? | **Yes.** The design is a multi-stage chain: activation → credentials → MFA → access. The "no passwords" statements in `AGENTS.md` §6, `AUTHENTICATION_HANDOFF_CONTRACT.md` and `CANONICAL_DATA_MODEL.md` are stale and are amended. |
| Who owns employees, roles, departments and role assignments? | **Organization**, and only Organization. |
| What does Identity own? | Credentials, password hashing, sessions and refresh tokens, MFA enrollment, activation and password-reset tokens, workers, machine clients and scopes. Nothing about employment. |
| `identity_employees`, `identity_roles`, `identity_employee_roles`, `identity_permissions`, `identity_role_permissions` | **Dropped before launch.** Identity tables reference `employees.id` with a real foreign key. |
| JWT `sub` | `employees.id`. |
| `employee_identity_links` | Would be dropped before launch because Entra/Azure is removed. **Exception applied:** the Phase 0 write-ownership trace found two consumers other than the Identity bridge (the request-identity resolver `DatabaseCurrentEmployeeContextResolver`, and the EmploymentPortal onboarding gate, see `phase-0/WRITE_OWNERSHIP_MATRIX.md` §5). Per the D1 exception, **the table is kept.** (D-015 had approved consumer 2 as a verify-only use of `IEmployeeIdentityLinkQueryService`; it is still a reader outside the bridge, so the exception applies.) It is dropped later by an ordinary migration once both consumers are re-pointed. |
| Status enums | Employment status stays in Organization: `PendingOnboarding`, `Active`, `Deactivated`. Identity `Pending` → `PendingOnboarding`; `Disabled` and `Offboarded` → `Deactivated`. `Suspended` and `Locked` become **credential-level security state in Identity**, not employee status. |
| Authorization model | Organization role codes (`CEO`, `Administration`, `HeadOfDepartment`, `Employee`) plus Administration Committee membership. Identity's permission system is removed. **Amended by [D-042](D-042-COMMITTEE-PERMISSIONS.md):** Organization-owned committee permissions extend these rules additively. |
| Chat authorization | **Every `Active` employee** may use Chat. Admin actions map to role codes. `ChatUseAuthorization` is rewritten. |
| Role-code strings | One class, `BuildingBlocks …Authorization.RoleCodes`. All 7 copies and the inline literals are replaced. |
| Identity's dev-only `/api/v1/employees` API | Deleted. EmploymentPortal (`/api/v1/employment/employees`) is the only employee-management API. |
| Identity seeder writing Organization tables | Not allowed. It must go through Organization's application services. |
| Audit | Identity writes audit events: sign-in, failed sign-in, lockout, password change, MFA enroll/reset and worker-secret operations all go through `ISharedAuditEventWriter`. |
| TOTP at launch | **Yes.** WebAuthn (device biometrics) is a planned follow-up after launch: **deferred, not rejected.** |
| Worker authentication at launch | The current rotated secrets stay. mTLS is a planned follow-up after launch: **deferred, not rejected.** |
| ArchitectureTests secrets exemption | Narrowed to Identity's credential-hashing namespace only. |

## Consequences

- Schema (must land before the first production migration; see `phase-0/MIGRATION_INVENTORY.md` §6, S1–S4): drop 5 Identity tables; add real FKs from the remaining Identity tables to `employees.id`; move `authentication_version`, `failed_login_count`, `lockout_level`, `lockout_until`, `last_login_at` and `mfa_enabled` into Identity credential-level state.
- Code: delete Identity's `EmployeesController`, `AuthorizationController` role/permission endpoints, `IdentityDevelopmentAdminSeeder`'s Organization writes and Host `DevelopmentSeeding.SeedChatUseAsync`'s Organization and permission writes; add `RoleCodes`; rewrite `ChatUseAuthorization`; wire Identity audit through `ISharedAuditEventWriter`.
- Frontend: the draft-activation screen calls the deleted `/api/v1/employees` and must be re-pointed at `/api/v1/employment/employees`.
- Tests: several tests assert the current two-model shape and will be rewritten deliberately; the ArchitectureTests exemption is narrowed.
- Deferred, recorded so it is not lost: WebAuthn, mTLS for workers.
- **Open item created by the exception:** `employee_identity_links` stays in the schema at launch. Its two consumers are Phase 1 work; until then employees still need a link row to authenticate unless D-035's accessor lands first.

## Implementing phase

**Pre-launch** (must finish before the first production migration is generated).

## Docs amended

- `AGENTS.md` §6 (replaces "no passwords" with this ownership split)
- `docs/internal-system/AUTHENTICATION_HANDOFF_CONTRACT.md`
- `docs/internal-system/CANONICAL_DATA_MODEL.md`
- `docs/internal-system/MODULE_OWNERSHIP.md`
- `docs/internal-system/README.md`
