# 04 — Services

**Status:** Not started

> Coordination only. Public ownership and the normative authorization policy take precedence.

## Purpose

Coordinate internal management of public service offerings through an approved boundary to the existing public Services implementation.

## Included scope

- Draft, publish and archive service offerings.
- Show only published services publicly.
- Preserve service requests when a service is archived.

## Excluded scope and boundaries

- No global-administrator service-management authority.
- No normal permanent deletion.
- No duplicate public services, slugs, lifecycle values, tables or migrations.

## Authorization summary

CEO may manage services for every department. A `HeadOfDepartment` may manage services only for the Head's active scoped department. Published services are public.

## Data and integration boundaries

Existing public Services objects remain owned by the public website migration stream. Internal management uses only the classification and contract approved through reconciliation.

## Expected implementation locations

- Approved ASP.NET Core adapter/management module under `src/Modules/`.
- Automated tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Inventory the public Services schema and exact source commit.
- Approve reconciliation classification, API/application contract, sole owner and migration order.
- Ratify any later internal physical additions.

## Required completion evidence

- CEO, matching-Head, cross-department and global-administrator denial tests.
- Lifecycle, public-visibility, concurrency, audit and contract tests.
- Feature smoke tests and independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Public-site reconciliation](../../docs/internal-system/PUBLIC_SITE_RECONCILIATION.md)
- [Implementation sequence](../../docs/internal-system/IMPLEMENTATION_SEQUENCE.md)
