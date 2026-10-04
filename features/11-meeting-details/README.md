# 11 — Meeting Details

**Status:** **Implemented** (backend; D-010 **Accepted / owner-ratified**)

> Coordination only. Normative eligibility and inherited visibility remain Locked. Physical model and V1 behavior are governed by [D-010](../../docs/internal-system/decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) as **Accepted / owner-ratified**. Backend is **implemented** under `src/Modules/MeetingDetails` with migration `20260910165614_AddMeetingDetails`. Inventory: **5 / 5 / 1 / 1 / 1**.

## Purpose

Coordinate structured notes, decisions and action items for eligible calendar meetings without creating a competing visibility policy.

## Included scope (V1 under Accepted D-010)

- At most one main details record for a `DepartmentMeeting`, `ClientMeeting` or `OnSiteMeeting`.
- Summary, additional notes, ordered discussion points, decisions and action items with soft-removal history.
- Nested API under `/api/v1/calendar/{calendarEntryId}/details`.
- Minimized Shared Audit with exact outcomes (`MeetingDetailsCreated`/`MeetingDetailsUpdated` → `Succeeded`; `MeetingDetailsManageDenied` → `Denied`); mandatory composed Calendar HTTP `parent` object in responses (no department/creator fields).

## Excluded scope and boundaries

- `EventDate` (product label **Event**) and `Project` are ineligible.
- Meeting Details cannot store independent visibility or expose a hidden parent through IDs, counts, search or related records.
- Creating an action item does not automatically create a Task; V1 has no `linked_task_id`.
- No independent list/search/delete/child/attendance/attachment/Task endpoints.
- **Revision-history limitation (Accepted D-010 MD-16):** updating summary/notes overwrites live values; Shared Audit does not store raw text; V1 cannot reconstruct earlier summary/note versions. Soft-removed children retain historical text in-table but are excluded from V1 responses.

## Authorization summary

Visibility inherits exclusively from the parent.

| **Accepted D-010:** DepartmentMeeting details manage = CEO or any current active Head of the parent department (creator irrelevant). ClientMeeting **view** = CEO or active Administration Committee only per D-005 / Calendar visibility matrix (participants grant no view). ClientMeeting **manage** = CEO or creator-while-active-committee per D-009 decision A. OnSiteMeeting manage = CEO only. |
|---|

Older coordination wording that said “Corresponding Head” or “parent creator and CEO” without the committee qualifier is superseded by Accepted D-010.

## Data and integration boundaries

Meeting Details owns its details, discussion, decision and action-item tables. Calendar owns and authorizes the parent. Calendar.Application owns `ICalendarMeetingDetailsParentAccess`; central Persistence implements it. Cross-module FKs are configured centrally. Task Management owns any future formal Task; V1 Meeting Details does not ship a Task FK.

## Implementation locations

- Meeting Details production module under `src/Modules/MeetingDetails/`.
- Parent-authorization, non-disclosure and PostgreSQL tests under `tests/` (including MD-20 visibility-qualified lock SQL and nested child allowlists).
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Calendar backend is **implemented**.
- Meeting Details backend is **implemented** under Accepted [D-010](../../docs/internal-system/decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) (migration `20260910165614_AddMeetingDetails`; inventory **5 / 5 / 1 / 1 / 1**). Do not modify migrations 1–4.
- Optional action-item-to-Task contract remains deferred after Tasks exists.

## Required completion evidence

- Eligible/ineligible-parent, one-main-record, soft-removal, and non-empty aggregate tests.
- Visibility-qualified locking through MD-20 and hidden-client-meeting non-disclosure tests.
- One-save soft-replacement against partial unique indexes; audit rollback.
- Concurrency (`rowVersion` syntax vs stale), owner UUID syntax + active-at-write, `dueDate`, minimized audit with exact `outcome` values, and feature smoke tests plus independent review approval.

## Normative references

- [D-010 Meeting Details physical and behavior (Accepted)](../../docs/internal-system/decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md)
- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Calendar and Meeting visibility decision](../../docs/internal-system/decisions/D-005-CALENDAR-AND-MEETING-VISIBILITY.md)
- [D-009 Calendar physical and behavior](../../docs/internal-system/decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)
- [Implementation sequence](../../docs/internal-system/IMPLEMENTATION_SEQUENCE.md)
