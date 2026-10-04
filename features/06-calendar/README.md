# 06 — Calendar

**Status:** **Implemented** (backend; D-009 **Accepted / owner-ratified**)

> Coordination only. Calendar behavior, RBAC and physical-model decisions remain governed by the normative documents. D-009 remains Accepted / owner-ratified. Calendar backend is implemented under `src/Modules/Calendar` with migration `20260909194410_AddCalendarEntries`. Meeting Details backend is **implemented** under Accepted D-010 (migration `20260910165614_AddMeetingDetails`); recurrence remains deferred.

## Purpose

Coordinate the shared internal calendar and its type-derived authorization without creating a separate project-management feature.

## Included scope

- Five entry types: `DepartmentMeeting`, `EventDate`, `ClientMeeting`, `OnSiteMeeting` and `Project`.
- Internal and optional external participants, authorized filters, cancellation/archive/restore history and optimistic concurrency.
- Department and CompanyWide Project date ranges with inclusive deadlines.
- Exact physical schema, CHECKs, API, audit and validation gates ratified in D-009.

## Excluded scope and boundaries

- No recurring series in version one and no user-selected visibility role.
- Project is a `calendar_entries` type, never a `projects` table or project-management feature; no project status, budgets, members, files, tasks, progress or multiple-department association.
- `EventDate` and `Project` cannot have Meeting Details.
- Meeting Details backend is **implemented** under Accepted D-010 (depends on stable Calendar contracts; migration `20260910165614_AddMeetingDetails`).
- Migration `20260909194410_AddCalendarEntries` is **implemented**.

## Authorization summary

- Department meetings: creating Head (while still Head of that department) or CEO manages; all active employees view.
- Event dates: Events Head or CEO manages; all active employees view.
- Client meetings: active committee members and CEO create/view; manage = CEO or (creator AND active committee). Internal participants do **not** grant visibility.
- On-site meetings: CEO manages; all active employees view.
- Projects: CEO and active global `Administration` role holders manage either scope; a matching Head manages only the Head's Department scope. Department Projects are visible to CEO, global Administration and current active members of that department; CompanyWide Projects are visible to every active employee.

## Data and integration boundaries

Calendar owns `calendar_entries` and its participant tables. Project scope is exactly `Department` with one department or `CompanyWide` with none. Project `start_date` and inclusive `end_date` are date-only and require `end_date >= start_date`. Visibility uses stored scope and active database assignments.

## Implementation locations

- Calendar production module under `src/Modules/Calendar/`.
- Authorization, domain and PostgreSQL tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Shared employment, authorization, Shared Audit and Profiles contracts are implemented.
- D-009 is Accepted / owner-ratified; Calendar backend is **implemented**; Meeting Details backend is **implemented** under Accepted D-010 (migration `20260910165614_AddMeetingDetails`); recurrence remains deferred.
- Preserve the dependency contract required by Meeting Details.

## Required completion evidence

- Positive, negative, cross-department, inactive-user and hidden-client-meeting non-disclosure tests.
- Project scope/date constraints, cancellation history and concurrency tests against PostgreSQL.
- All/Projects filter and direct-ID smoke tests plus independent review approval.
- Migration inventory **4 / 4 / 1 / 1 / 1** without rewriting migrations 1–3.

## Normative references

- [D-009 Calendar physical and behavior (Accepted)](../../docs/internal-system/decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)
- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Physical data model](../../docs/internal-system/PHYSICAL_DATA_MODEL.md)
- [Database constraints and indexes](../../docs/internal-system/DATABASE_CONSTRAINTS_AND_INDEXES.md)
- [Calendar and Meeting visibility decision](../../docs/internal-system/decisions/D-005-CALENDAR-AND-MEETING-VISIBILITY.md)
- [Implementation sequence](../../docs/internal-system/IMPLEMENTATION_SEQUENCE.md)
