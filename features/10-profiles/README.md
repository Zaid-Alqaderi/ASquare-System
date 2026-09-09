# 10 — Profiles

**Status:** Not started

> Coordination only. Employment source-of-truth and self-service boundaries are normative and cannot be changed here.

## Purpose

Coordinate the active-employee directory and narrowly scoped self-service profile editing.

## Included scope

- Active directory display of approved profile and authoritative employment fields.
- Self-service profile photograph, work phone, professional biography and normalized skills.
- CEO editing authority and profile lifecycle tied to the employee record.

## Excluded scope and boundaries

- Employees cannot self-edit name, work email, job title, department, roles, status, hiring or promotion data.
- Profiles never owns or duplicates authoritative employment fields.
- A profile cannot exist without an employee and is not independently hard-deleted.

## Authorization summary

All active employees may view the active directory. An employee edits only the permitted fields on that employee's own profile. CEO may edit any profile; authoritative employment changes still occur through the CEO-only Employment Portal.

## Data and integration boundaries

Profiles owns `employee_profiles` and normalized skills. Current job title comes exclusively from the one active `employee_job_assignments` row; department, status, name, email and roles remain with their authoritative owners. Profile photographs use the File-storage foundation contract.

## Expected implementation locations

- Profiles production module under `src/Modules/`.
- Authorization, projection and PostgreSQL tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Require merged employee, job-assignment, department, role and authorization read contracts.
- Require the file-object contract if profile photographs ship in the first increment.
- Ratify the Profiles physical model, exact constraints/indexes, sole owners and migration ordering.

## Required completion evidence

- Active-directory, own-field allowlist, other-user denial and CEO override tests.
- Job-title source-of-truth, inactive-profile hiding, concurrency and database tests.
- Profile smoke tests and independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Job-title source-of-truth decision](../../docs/internal-system/decisions/D-001-JOB-TITLE-SOURCE-OF-TRUTH.md)
- [Department-membership decision](../../docs/internal-system/decisions/D-003-DEPARTMENT-MEMBERSHIP-HISTORY.md)
