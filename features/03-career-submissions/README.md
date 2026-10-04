# 03 — Career Submissions

**Status:** Not started

> **Amended 2026-09-25 (Phase 0):** the public-site reconciliation gate is **closed for persistence source of truth** (D-026, D-027; see D-036). The internal database owns website persistence; statements below that the public migration stream is authoritative are historical. The **internal submissions review screen is a pre-launch item** (D-036): committee members list/view, only the CEO transitions, each transition needs a note.

> Coordination only. This page summarizes locked behavior and cannot authorize public-schema or workflow changes.

## Purpose

Coordinate secure internal viewing and CEO-only processing of career applications submitted through the public website.

## Included scope

- Public submission to a published career accepting applications.
- Idempotent submission behavior and retained historical applications.
- Internal visibility, CEO status processing, notes, status history and explicitly requested notifications through an outbox.

## Excluded scope and boundaries

- Public applicants cannot list other submissions or normally edit a successful submission.
- Committee members may view but cannot change status or processing notes.
- Reviewer assignment is optional for version one; no duplicate public submission, attachment or outbox roots.

## Authorization summary

CEO and active Administration Committee members may view all career submissions. Only CEO may approve, reject, progress, assign or otherwise modify them. Committee membership does not confer the global `Administration` role.

## Data and integration boundaries

Public submission data, attachments and existing status definitions remain in the public migration stream until reconciliation selects an approved contract. Internal code must not directly recreate or write those tables.

## Expected implementation locations

- Approved ASP.NET Core integration/processing module under `src/Modules/`.
- Authorization, idempotency and integration tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Reconcile public submissions, attachments, status history and notification outbox.
- Record the exact public source commit and approve sole ownership, contract and migration/deployment order.
- Decide whether optional reviewer assignment ships in the first release.

## Required completion evidence

- Committee read-only, CEO workflow and unauthorized non-disclosure tests.
- Idempotency, audit, history and outbox integration tests.
- Submission-processing smoke tests and independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Public-site reconciliation](../../docs/internal-system/PUBLIC_SITE_RECONCILIATION.md)
- [Role and committee separation](../../docs/internal-system/decisions/D-002-ROLE-AND-COMMITTEE-SEPARATION.md)
