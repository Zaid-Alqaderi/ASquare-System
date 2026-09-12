# A Square Internal System Documentation

## Status

This directory is the version-controlled source of truth for the A Square internal company-management system. The functional requirements and Checkpoint 3C logical model are locked. D-007 ratifies the dedicated internal database and the implemented shared physical foundation. [D-008](decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) is **Accepted / owner-ratified**: Profiles V1 delivery is biography and work phone only; photograph and normalized skills remain approved product requirements deferred (not cancelled). Shared Audit and Profiles V1 physical models are **owner-ratified (design)** and **implemented** (migrations generated and applied in disposable PostgreSQL validation). [D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified**: Calendar physical model and behavior govern V1; Calendar backend is **implemented** (module under `src/Modules/Calendar`, migration `20260909194410_AddCalendarEntries`). Meeting Details backend is **implemented** (module under `src/Modules/MeetingDetails`, migration `20260910165614_AddMeetingDetails`); [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified**. Inventory: **5 / 5 / 1 / 1 / 1**. Recurrence remains deferred. Public-schema reconciliation remains open for public-integrated features.

## Authority order

When documents conflict, use this order:

1. A later team-approved decision record under `decisions/`
2. `REQUIREMENTS_BASELINE.md`
3. `RBAC_POLICY.md`
4. `CANONICAL_DATA_MODEL.md`
5. `MODULE_OWNERSHIP.md`
6. `PUBLIC_SITE_RECONCILIATION.md`
7. `IMPLEMENTATION_SEQUENCE.md`
8. Older meeting notes, Word documents, issues and chat messages

No contributor or agent may silently resolve a conflict. Record the conflict and obtain approval. A decision record that is still **pending owner ratification** does not yet supersede Locked documents.

## Document index

| Document | Purpose | Status |
|---|---|---|
| `REQUIREMENTS_BASELINE.md` | All thirteen features and system-wide behavior | Locked (v1.3; D-008 Accepted / owner-ratified; V1 bio/phone **implemented**) |
| `RBAC_POLICY.md` | Roles, groups, scopes and feature authorization | Locked (v1.3; Profiles §8 notes D-008 Accepted / owner-ratified; V1 bio/phone **implemented**) |
| `CANONICAL_DATA_MODEL.md` | Logical tables, columns, relationships and invariants | Locked logical model (v1.4; Shared Audit + Profiles V1 design owner-ratified; V1 **implemented**) |
| `PHYSICAL_DATA_MODEL.md` | Implemented 11-table foundation; Shared Audit + Profiles V1 physical models; Calendar physical section; Accepted Meeting Details section | Foundation + **Shared Audit + Profiles V1 ratified and implemented**; Calendar **Accepted / owner-ratified** and backend **implemented** ([D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)); Meeting Details **Accepted / owner-ratified** and backend **implemented** ([D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md); migration `20260910165614_AddMeetingDetails`) |
| `DATABASE_CONSTRAINTS_AND_INDEXES.md` | Named physical enforcement | Foundation + **Shared Audit + Profiles V1 ratified and implemented**; Calendar **Accepted / owner-ratified** and backend **implemented** ([D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)); Meeting Details **Accepted / owner-ratified** and backend **implemented** ([D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md); migration `20260910165614_AddMeetingDetails`) |
| `AUTHENTICATION_HANDOFF_CONTRACT.md` | Authentication-adapter and current-employee boundary | Ratified contract |
| `MIGRATION_STRATEGY.md` | Single internal context and migration stream | Ratified by D-007; Audit→Profiles→Calendar→Meeting Details order **implemented** (`20260909194410_AddCalendarEntries`, `20260910165614_AddMeetingDetails`); inventory **5 / 5 / 1 / 1 / 1** |
| `MODULE_OWNERSHIP.md` | Write owners, dependencies and migration boundaries | Foundation + Shared Audit + Profiles V1 + Calendar + Meeting Details **implemented**; Calendar ownership **Accepted / owner-ratified**; Meeting Details **Accepted / owner-ratified** and backend **implemented** ([D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md)) |
| `PUBLIC_SITE_RECONCILIATION.md` | Public-schema inventory and reuse/adaptation decisions | Open gate |
| `IMPLEMENTATION_SEQUENCE.md` | Branches, checkpoints and acceptance gates | Active plan (Checkpoint 3A Shared Audit + Checkpoint 4 Profiles V1 + Checkpoint 5 Calendar + Checkpoint 6 Meeting Details backends **implemented**; D-010 **Accepted / owner-ratified**) |
| `decisions/` | Focused, durable decisions that must not be rediscovered | Locked where marked; D-008 Accepted / owner-ratified; D-009 **Accepted / owner-ratified** (Calendar backend **implemented**); D-010 **Accepted / owner-ratified** (Meeting Details backend **implemented**) |

The non-normative [feature coordination index](../../features/README.md) tracks implementation status, dependencies and evidence without changing these requirements.

## Project scope

A Square has three departments:

- IT Solutions
- Marketing
- Events

The internal system covers:

1. Website Content Management
2. Career Management
3. Career Submissions
4. Service Management
5. Service Requests
6. Calendar
7. Task Management
8. Vendor Directory
9. Files Repository
10. Employee Profiles
11. Meeting Details
12. Employment Portal
13. Chat

## Technology and ownership boundary

- ASP.NET Core backend
- PostgreSQL and EF Core/Npgsql
- Cloudflare Tunnels and Cloudflare Access at the protected network boundary
- Authentication and external identity provisioning owned by another contributor
- Database-backed business authorization enforced by each backend module

## Current implementation state

- Internal repository: `a2mbyd/ASquare-System`
- The combined repository contains the Next.js frontend under `frontend/` and the shared .NET 10 modular-monolith foundation under the root solution, `src/`, and `tests/` structure.
- The shared foundation includes internal persistence, host health endpoints and automated validation.
- The root `features/` directory contains coordination documentation only. Shared Audit, Profiles V1, Calendar, and Meeting Details backends are **implemented**; Calendar physical/behavior documentation remains **Accepted / owner-ratified** ([D-009](decisions/D-009-CALENDAR-PHYSICAL-AND-BEHAVIOR.md)); [D-010](decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified** (migration `20260910165614_AddMeetingDetails`; inventory **5 / 5 / 1 / 1 / 1**); the other business features remain unimplemented.
- The public website backend has a separate implemented schema and migration history.
- The internal foundation has one `InternalSystemDbContext`, one migration stream, the 11 foundation tables plus `shared_audit_events`, `employee_profiles`, Calendar tables, and Meeting Details tables under `internal`, Profiles endpoints under `/api/v1/profiles`, Calendar endpoints under the Calendar API, and Meeting Details nested under `/api/v1/calendar/{calendarEntryId}/details`.
- Public-site reconciliation must be approved before any overlapping public integration or migration is created.

## Immediate next checkpoint

1. Shared Audit + Profiles V1 + Calendar + Meeting Details backends are **implemented**; commit only after owner approval. Do **not** implement photograph or skills (D-008 deferral). Do **not** implement recurrence.
2. Apply migrations only against disposable PostgreSQL containers until shared-environment deployment is separately approved.
3. Designate the migration maintainer.
4. Complete `PUBLIC_SITE_RECONCILIATION.md` before public-integrated work.
5. Implemented migration order: `20260903050237_InitialInternalFoundation` → `20260908212048_AddSharedAuditFoundation` → `20260908212823_AddEmployeeProfiles` → `20260909194410_AddCalendarEntries` → `20260910165614_AddMeetingDetails` (inventory: **5** migrations, **5** migration designers, **1** model snapshot, **1** production `DbContext`, **1** central migration stream).
6. Meeting Details backend is **implemented** under Accepted D-010; do not modify migrations 1–4 (or rewrite published Meeting Details migration history).

The remaining gate is intentional: no later migration may be generated from the logical model alone, and no internal migration may overlap the public migration stream before reconciliation approval. Shared Audit, Profiles V1, Calendar, and Meeting Details physical documentation in this packet is **owner-ratified (design)** and **implemented** for the delivered scope.
