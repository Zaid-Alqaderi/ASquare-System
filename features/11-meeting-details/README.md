# 11 — Meeting Details

**Status:** Not started

> Coordination only. Parent eligibility and inherited visibility are locked by the normative Calendar policy.

## Purpose

Coordinate structured notes, decisions and action items for eligible calendar meetings without creating a competing visibility policy.

## Included scope

- At most one main details record for a `DepartmentMeeting`, `ClientMeeting` or `OnSiteMeeting`.
- Summary, additional notes, ordered discussion points, decisions and action items.
- Optional explicit link from an action item to a later authorized Task.

## Excluded scope and boundaries

- `EventDate` and `Project` are ineligible.
- Meeting Details cannot store independent visibility or expose a hidden parent through IDs, counts, search or related records.
- Creating an action item does not automatically create a Task.

## Authorization summary

Visibility inherits exclusively from the parent. Corresponding Head and CEO manage Department Meeting details; parent creator and CEO manage Client Meeting details; CEO manages On-Site Meeting details.

## Data and integration boundaries

Meeting Details owns its details, discussion, decision and action-item tables. Calendar owns and authorizes the parent. Tasks owns any explicitly created linked task, accessed through an approved contract.

## Expected implementation locations

- Meeting Details production module under `src/Modules/`.
- Parent-authorization, non-disclosure and PostgreSQL tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Start only after Calendar contracts are merged.
- Ratify the physical model, one-to-one eligibility enforcement, constraints/indexes, sole owners and migration order.
- Approve the optional action-item-to-Task contract before implementing that link.

## Required completion evidence

- Eligible/ineligible-parent and one-main-record constraint tests.
- Parent-derived authorization and hidden-client-meeting non-disclosure tests.
- Concurrency, action-item link and feature smoke tests plus independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Calendar and Meeting visibility decision](../../docs/internal-system/decisions/D-005-CALENDAR-AND-MEETING-VISIBILITY.md)
- [Implementation sequence](../../docs/internal-system/IMPLEMENTATION_SEQUENCE.md)
