# 12 — Employment Portal

**Status:** Backend implemented (D-015 Accepted / owner-ratified); automated validation complete; manual acceptance pending

> Coordination only. Normative gates are owned by `docs/internal-system/` and [D-015](../../docs/internal-system/decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md).

## Purpose

Coordinate CEO-only employee onboarding, activation, deactivation, reactivation, promotion, transfer, role/department/committee assignment management, authoritative name/email correction, and atomic CEO handover under `/api/v1/employment`.

## Included scope

- Employee lifecycle, status history, job assignments, department memberships and role assignments.
- Audited, historically preserved employment change sets (twelve-value `operation_type` catalog under D-015; migration slot 9 planned).
- Onboarding coordination with Authentication (verify-only active identity-link checks in Portal V1; no Portal identity-link mutation endpoints).
- Administration Committee membership changes only through an Organization-owned application contract.
- Same-transaction Profiles empty-row provisioning on hire.

## Excluded scope and boundaries

- No employee passwords in the backend and no authentication-provider implementation.
- No hard deletion of employees or employment history.
- No current `job_title` column on `employees`; no inferred committee membership from roles.
- No frontend in this integration.
- No identity-link create/update/delete/handoff-request HTTP endpoints in Portal V1.
- Do not rename or merge Bootstrap/D-011 `src/Modules/Employment` into EmploymentPortal.

## Authorization summary

Only an active CEO may access or operate the Employment Portal. Active non-CEO callers receive a generic 403 (no CEO-authority hint) with exactly one privacy-safe Shared Audit denial and no employment change set, authorized before target lookup or body parsing. Anonymous/unresolved/inactive callers receive 401. Authentication, active-employee checks, validation, concurrency, constraints and auditing still apply. Administration, Head, Employee role, and Administration Committee membership grant no Portal authority. The two global administrators may have no active department.

## Data and integration boundaries

Employment Portal is the logical production write owner of employee and dated employment-assignment tables; physical entities remain in Organization Domain and the central `InternalSystemDbContext`. Authentication integration alone writes `employee_identity_links`. Shared Organization owns departments, organizational groups, and organizational-group memberships. Shared Audit owns `shared_audit_events`. Profiles owns `employee_profiles`. Bootstrap.Cli / D-011 remain separate non-HTTP workflows.

## Expected implementation locations

- Employment Portal production module under `src/Modules/EmploymentPortal/` (Api/Application/Domain/Infrastructure).
- Bootstrap/D-011 contracts remain under `src/Modules/Employment/`.
- Authorization, lifecycle and PostgreSQL tests under `tests/`.
- Frontend production UI, when separately approved later, belongs under `frontend/src/features/` (out of scope for this integration).

## Dependencies and unresolved gates

- Use the ratified authentication handoff and foundation ownership contracts as clarified by D-015.
- Generate additive migration 9 only in a later implementation phase; migrations 1–8 remain byte-identical.
- Preserve the reviewed bootstrap/succession process and one-active-assignment constraints.
- [D-011](../../docs/internal-system/decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md) Bootstrap workflows do **not** deliver Employment Portal HTTP and are not replaced by Portal.

## Required completion evidence

- CEO-only and unauthorized non-disclosure tests (generic 403 + Shared Audit denial; no change set).
- Onboarding, activation/deactivation/reactivation, promote/transfer/revoke-department, role, committee-via-Organization-contract, UpdateEmployee, CEO handover, history-preservation, UUID concurrency, and correlation/operation idempotency tests.
- Job-title, department, CEO/Head uniqueness, typed employment snapshots, and smoke tests plus independent review approval.

## Normative references

- [D-015 Employment Portal physical and behavior](../../docs/internal-system/decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md)
- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
- [Authentication handoff contract](../../docs/internal-system/AUTHENTICATION_HANDOFF_CONTRACT.md)
- [Job-title decision](../../docs/internal-system/decisions/D-001-JOB-TITLE-SOURCE-OF-TRUTH.md)
- [Role/committee decision](../../docs/internal-system/decisions/D-002-ROLE-AND-COMMITTEE-SEPARATION.md)
- [Department-membership decision](../../docs/internal-system/decisions/D-003-DEPARTMENT-MEMBERSHIP-HISTORY.md)
- [Company bootstrap decision](../../docs/internal-system/decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md)
