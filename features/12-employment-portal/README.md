# 12 — Employment Portal

**Status:** Not started

> Coordination only. Employment ownership, identity handoff and historical-data rules remain authoritative in the normative documents.

## Purpose

Coordinate CEO-only employee onboarding, activation, deactivation, promotion, transfer and assignment management.

## Included scope

- Employee lifecycle, status history, job assignments, department memberships and role assignments.
- Audited, historically preserved employment change sets.
- Onboarding coordination with the external authentication owner.

## Excluded scope and boundaries

- No employee passwords in the backend and no authentication-provider implementation.
- No hard deletion of employees or employment history.
- No current `job_title` column on `employees`; no inferred committee membership from roles.

## Authorization summary

Only CEO may access or operate the Employment Portal. Authentication, active-employee checks, validation, concurrency, constraints and auditing still apply. The two global administrators may have no active department.

## Data and integration boundaries

Employment Portal owns employee and dated employment-assignment tables. Authentication integration alone writes `employee_identity_links`; Employment may request linking through the approved contract but cannot write the table. Shared Organization owns departments and organizational groups; role and committee assignments remain separate authoritative records.

## Expected implementation locations

- Employment production module under `src/Modules/`.
- Authorization, lifecycle and PostgreSQL tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Use the ratified authentication handoff and foundation ownership contracts.
- Ratify any feature additions to the physical model, exact constraints/indexes and migration ordering before a later migration.
- Preserve the reviewed bootstrap/succession process and one-active-assignment constraints.
- [D-011](../../docs/internal-system/decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md) may introduce Employment-owned **bootstrap Application contracts** and Persistence orchestration for Development/non-production workforce preparation. That work does **not** deliver Employment Portal HTTP/UI and does **not** change this feature status from Not started.

## Required completion evidence

- CEO-only and unauthorized non-disclosure tests.
- Onboarding/link-request, activation/deactivation, promotion, transfer, role and history-preservation tests.
- Job-title, department, CEO/Head uniqueness, audit, concurrency and smoke tests plus independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
- [Job-title decision](../../docs/internal-system/decisions/D-001-JOB-TITLE-SOURCE-OF-TRUTH.md)
- [Role/committee decision](../../docs/internal-system/decisions/D-002-ROLE-AND-COMMITTEE-SEPARATION.md)
- [Department-membership decision](../../docs/internal-system/decisions/D-003-DEPARTMENT-MEMBERSHIP-HISTORY.md)
