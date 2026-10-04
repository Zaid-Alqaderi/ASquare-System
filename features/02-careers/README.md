# 02 — Careers

**Status:** Not started

> **Amended 2026-09-25 (Phase 0):** the public-site reconciliation gate is **closed for persistence source of truth** (D-026, D-027; see D-036). The internal database owns website persistence; statements below that the public migration stream is authoritative are historical. Careers is **read-only at launch** (D-034); the Draft → Published → Closed → Archived management workflow and UI are post-launch.

> Coordination only. Normative requirements and the public reconciliation decision remain authoritative.

## Purpose

Coordinate internal management of public career opportunities without duplicating the existing public Careers model or migration stream.

## Included scope

- Draft, publish, close and archive career opportunities.
- Limit public display and applications to published careers that accept applications.
- Preserve applications when careers close or are archived.

## Excluded scope and boundaries

- No global-administrator career management authority.
- No normal permanent deletion or loss of historical submissions.
- No duplicate career tables, lifecycle values, slugs or public API behavior.

## Authorization summary

CEO may manage careers for every department. A `HeadOfDepartment` may manage careers only for the Head's active scoped department. Published careers are public.

## Data and integration boundaries

The public website migration stream owns existing Careers data. Internal operations must go through the approved reconciled owner and contract; public identifiers may be retained only as approved references.

## Expected implementation locations

- Approved ASP.NET Core adapter/management module under `src/Modules/`.
- Automated tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Inventory the public Careers schema and exact source commit.
- Approve classification, status compatibility, API/application contract, sole owner and migration order.
- Ratify any internal physical additions before migration generation.

## Required completion evidence

- CEO, matching-Head, cross-department and global-administrator denial tests.
- Lifecycle, concurrency, audit and public-visibility integration tests.
- Fresh smoke tests and independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Public-site reconciliation](../../docs/internal-system/PUBLIC_SITE_RECONCILIATION.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
