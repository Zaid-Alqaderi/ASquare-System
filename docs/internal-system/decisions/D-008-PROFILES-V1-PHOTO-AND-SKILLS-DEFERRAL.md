# D-008 — Profiles V1 Photograph and Skills Deferral

- Status: Accepted / owner-ratified
- Date: 2026-09-08
- Owners: Profiles; File-storage foundation (photograph restoration)

## Decision

This record is **Accepted / owner-ratified** and governs Profiles V1 delivery scope relative to [`REQUIREMENTS_BASELINE.md`](../REQUIREMENTS_BASELINE.md), [`RBAC_POLICY.md`](../RBAC_POLICY.md), and related Locked documents. Photograph and normalized skills remain **approved product requirements** deferred from Profiles V1 (not cancelled).

Profiles **V1** stores and exposes only:

- Optional professional biography (`professional_biography`)
- Optional work phone (`work_phone`)

**Profile photograph** and **normalized skills** remain **approved future requirements**. Their delivery is **deferred, not cancelled**.

This decision **narrows V1 delivery scope only**. It does **not** change:

- Active-directory visibility rules for fields that ship in V1
- Self-service editing of Profiles-owned fields
- CEO authority to edit Profiles-owned fields on any active employee
- Employment Portal ownership of name, email, title, department, roles, and status

## Original requirements retained for future delivery

| Source | Retained requirement |
|---|---|
| [`REQUIREMENTS_BASELINE.md`](../REQUIREMENTS_BASELINE.md) §8.1–8.2 | Directory and self-service include profile photograph and skills |
| [`CANONICAL_DATA_MODEL.md`](../CANONICAL_DATA_MODEL.md) §5.1 | Logical `profile_photo_file_object_id` on `employee_profiles` |
| [`CANONICAL_DATA_MODEL.md`](../CANONICAL_DATA_MODEL.md) §5.2 | Logical `employee_profile_skills` |
| [`MODULE_OWNERSHIP.md`](../MODULE_OWNERSHIP.md) | Profiles owns `employee_profiles` and `employee_profile_skills`; photograph relationship depends on File-storage |

## Deferral reasons

1. **Photograph** depends on the ratified private File-storage foundation (`stored_file_objects`) and a clean private blob relationship. That foundation is not part of the Profiles V1 increment.
2. **Skills** require a separate physical ratification of `employee_profile_skills` (normalized rows, uniqueness, ordering, APIs). Including them would expand the Profiles V1 migration beyond the bio/phone increment.
3. Narrowing V1 removes the File-storage prerequisite from the Profiles V1 migration sequence while preserving the approved product requirements for a later increment.

## Future restoration point

Restore photograph and skills only through **later migrations** after:

1. File-storage foundation physical model and migration exist (for photograph).
2. A later Profiles physical increment adds:
   - Nullable `profile_photo_file_object_id` (or equivalent ratified column) with restrictive FK to clean private `stored_file_objects`
   - `employee_profile_skills` table with named constraints/indexes
   - Directory/API surface and tests for photo and skills
3. Published Profiles V1 migration history is **not rewritten**. Additive migrations only.

## Consequences

- Profiles V1 physical table `employee_profiles` must not include a photograph column or skills child table.
- [`IMPLEMENTATION_SEQUENCE.md`](../IMPLEMENTATION_SEQUENCE.md) Checkpoint 4 and [`features/10-profiles/README.md`](../../../features/10-profiles/README.md) describe V1 as bio/phone only and cite this decision.
- Baseline §8 continues to list photograph and skills as approved product requirements; V1 delivery follows this decision until restoration.
- Agents must not implement photograph or skills in the present Profiles V1 work.
- Shared Audit foundation and Profiles V1 (biography and work phone) are **implemented** on the current feature branch and pending commit/review integration. Generated migrations:
  - `20260908212048_AddSharedAuditFoundation`
  - `20260908212823_AddEmployeeProfiles`
- Photograph and normalized skills remain deferred future requirements (not cancelled).
- No Calendar or Meeting Details implementation is included in this increment.
