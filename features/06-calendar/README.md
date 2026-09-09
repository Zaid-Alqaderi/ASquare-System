# 06 — Calendar

**Status:** Not started

> Coordination only. Calendar behavior, RBAC and physical-model decisions remain governed by the normative documents.

## Purpose

Coordinate the shared internal calendar and its type-derived authorization without creating a separate project-management feature.

## Included scope

- Five entry types: `DepartmentMeeting`, `EventDate`, `ClientMeeting`, `OnSiteMeeting` and `Project`.
- Internal and optional external participants, authorized filters, cancellation/archive history and optimistic concurrency.
- Department and CompanyWide Project date ranges with inclusive deadlines.

## Excluded scope and boundaries

- No recurring series in version one and no user-selected visibility role.
- Project is a `calendar_entries` type, never a `projects` table or project-management feature; no project status, budgets, members, files, tasks, progress or multiple-department association.
- `EventDate` and `Project` cannot have Meeting Details.

## Authorization summary

- Department meetings: matching Head or CEO manages; all active employees view.
- Event dates: Events Head or CEO manages; all active employees view.
- Client meetings: active committee members and CEO create/view; original creator or CEO modifies.
- On-site meetings: CEO manages; all active employees view.
- Projects: CEO and active global `Administration` role holders manage either scope; a matching Head manages only the Head's Department scope. Department Projects are visible to CEO, global Administration and current active members of that department; CompanyWide Projects are visible to every active employee.

## Data and integration boundaries

Calendar owns `calendar_entries` and its participant tables. Project scope is exactly `Department` with one department or `CompanyWide` with none. Project `start_date` and inclusive `end_date` are date-only and require `end_date >= start_date`. Visibility uses stored scope and active database assignments.

## Expected implementation locations

- Calendar production module under `src/Modules/`.
- Authorization, domain and PostgreSQL tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Merge the shared employment, authorization and identity contracts first.
- Ratify Calendar's physical fields, two-scope Project mapping, exact constraints/indexes, sole owners and migration ordering before a later migration.
- Preserve the dependency contract required by Meeting Details.

## Required completion evidence

- Positive, negative, cross-department, inactive-user and hidden-client-meeting non-disclosure tests.
- Project scope/date constraints, cancellation history and concurrency tests against PostgreSQL.
- All/Projects filter and direct-ID smoke tests plus independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Calendar and Meeting visibility decision](../../docs/internal-system/decisions/D-005-CALENDAR-AND-MEETING-VISIBILITY.md)
- [Implementation sequence](../../docs/internal-system/IMPLEMENTATION_SEQUENCE.md)
