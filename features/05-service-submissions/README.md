# 05 — Service Submissions

**Status:** Not started

> **Amended 2026-09-25 (Phase 0):** the public-site reconciliation gate is **closed for persistence source of truth** (D-026, D-027; see D-036). The internal database owns website persistence; statements below that the public migration stream is authoritative are historical. The **internal submissions review screen is a pre-launch item** (D-036): committee members list/view, only the CEO transitions, each transition needs a note.

> Coordination only. This page does not define a new submission model, status set or public API.

## Purpose

Coordinate internal viewing and CEO-only processing of service requests created by public clients.

## Included scope

- Public submission to a published service with duplicate-retry protection.
- Historical preservation, CEO processing notes and mandatory status history.
- Optional reviewer assignment and explicitly requested notification through an outbox.

## Excluded scope and boundaries

- Public clients cannot list other submissions or normally edit a successful request.
- Committee members cannot change status, notes or assignment.
- No duplicate public submission, attachment or notification-outbox storage.

## Authorization summary

CEO and all active Administration Committee members may view service submissions across departments. Only CEO may approve, reject, progress, assign or otherwise modify them. Committee membership remains separate from the `Administration` role.

## Data and integration boundaries

The public migration stream remains authoritative for existing service requests, attachments, statuses and outbox behavior. Internal processing must use an approved reconciled contract.

## Expected implementation locations

- Approved ASP.NET Core integration/processing module under `src/Modules/`.
- Authorization, idempotency and integration tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Complete reconciliation for public submissions, attachments and notification outbox.
- Record the public snapshot commit; ratify ownership, statuses, contract and migration/deployment order.
- Decide whether optional reviewer assignment ships in version one.

## Required completion evidence

- Committee read-only, CEO workflow and unauthorized non-disclosure tests.
- Idempotency, audit, history and notification tests.
- Processing smoke tests and independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Public-site reconciliation](../../docs/internal-system/PUBLIC_SITE_RECONCILIATION.md)
- [Role and committee separation](../../docs/internal-system/decisions/D-002-ROLE-AND-COMMITTEE-SEPARATION.md)
