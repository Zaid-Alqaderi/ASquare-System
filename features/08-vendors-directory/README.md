# 08 — Vendors Directory

**Status:** Not started

> Coordination only. This page does not add vendor fields, roles or workflows beyond the normative model.

## Purpose

Coordinate the restricted internal directory of vendors used by Events workflows.

## Included scope

- Vendor identity, category, services, contacts, links, location and internal notes defined by the canonical model.
- Active/inactive/archive lifecycle with retained history and attribution.
- Authorized viewing and Events-scoped management.

## Excluded scope and boundaries

- No normal permanent deletion.
- No general-employee visibility.
- Committee visibility does not grant modification authority.

## Authorization summary

Events employees, active Administration Committee members and CEO may view vendors. Events Head and CEO may create, update, archive and restore. Global administrators and other Heads view through committee membership only and cannot manage vendors on that basis.

## Data and integration boundaries

Vendors owns the vendor root and normalized contacts, service offerings and links. Role assignments, committee memberships and employee identities remain owned by their foundation modules and are consumed through trusted contracts.

## Expected implementation locations

- Vendor production module under `src/Modules/`.
- Authorization, domain and PostgreSQL tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Require active employee, department, role and committee-membership read contracts.
- Ratify the vendor physical model, exact constraints/indexes, sole owners and migration ordering.
- Confirm implementation validation details without expanding the locked field set.

## Required completion evidence

- Events employee, Events Head, other committee member, CEO and unauthorized-employee tests.
- Archive/restore, concurrency, audit and PostgreSQL constraint tests.
- Directory smoke tests and independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Role and committee separation](../../docs/internal-system/decisions/D-002-ROLE-AND-COMMITTEE-SEPARATION.md)
