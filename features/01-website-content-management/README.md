# 01 — Website Content Management

**Status:** Not started

> **Amended 2026-09-25 (Phase 0):** the public-site reconciliation gate is **closed for persistence source of truth** (D-026, D-027; see D-036). The internal database owns website persistence; statements below that the public migration stream is authoritative are historical. Public content is edited at launch in the **public site's CMS inspector** through `/api/v1/cms/*` (D-031, D-036); an internal Cms UI is post-launch.

> Coordination only. This page cannot change the normative requirements, RBAC policy, public ownership or migration boundary.

## Purpose

Coordinate the authenticated internal management experience for public website content while preserving the existing public website as the authoritative implementation boundary.

## Included scope

- Create content items supported by the public website and edit existing content.
- Publish, unpublish, archive and restore content.
- Audit changes and enforce optimistic concurrency.

## Excluded scope and boundaries

- No normal permanent deletion.
- No authority for Department Heads.
- No duplicate public content tables, statuses, identifiers, migrations or publication model.

## Authorization summary

CEO and active global `Administration` role holders may manage website content. Published content remains publicly visible. Authentication, validation, concurrency and auditing remain mandatory.

## Data and integration boundaries

The public website migration stream remains authoritative. Internal management must use a reconciled reuse, extension, reference or adapter contract. No internal migration may overlap public content tables before reconciliation approval.

## Expected implementation locations

- ASP.NET Core adapter or management module under `src/Modules/` after ownership is ratified.
- Automated tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Complete the public table/migration inventory and record the exact public snapshot branch and commit.
- Approve the reconciliation classification, internal contract, sole write owner and migration/deployment order.
- Ratify any internal physical model before generating a later migration.

## Required completion evidence

- Positive and negative authorization tests, concurrency and audit tests.
- Contract/integration tests proving public ownership is preserved.
- Publish/unpublish/archive/restore smoke tests and independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Public-site reconciliation](../../docs/internal-system/PUBLIC_SITE_RECONCILIATION.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
- [Implementation sequence](../../docs/internal-system/IMPLEMENTATION_SEQUENCE.md)
