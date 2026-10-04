# A Square Feature Coordination Index

## Purpose and authority

This root `features/` directory is a non-normative coordination index for the thirteen business features. It records status, dependencies, implementation checkpoints, source and test references, smoke-test expectations, reviews and handoffs. It contains no production implementation.

[AGENTS.md](../AGENTS.md) and the normative documents under [`docs/internal-system/`](../docs/internal-system/README.md) are authoritative. A feature README cannot introduce, remove or change a requirement, RBAC rule, schema decision, ownership boundary or security rule. When a coordination page is incomplete or conflicts with a normative source, the normative source governs and work stops for clarification.

## Repository boundaries

- Root `features/`: coordination documentation only.
- `frontend/src/features/`: production location for frontend feature code; the current coordination statuses below remain authoritative for implementation progress.
- `src/Modules/`: ASP.NET Core production modules.
- `tests/`: ASP.NET Core automated tests.

The shared foundation supplies common architecture, persistence, identity-handoff contracts and health checks. Shared Audit, Profiles V1, Calendar, and Meeting Details backends are **implemented** ([D-010](../docs/internal-system/decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) is **Accepted / owner-ratified**; migration `20260910165614_AddMeetingDetails`; inventory **5 / 5 / 1 / 1 / 1**). Other business features remain unimplemented unless their status below says otherwise.

## Feature index

| No. | Feature | Coordination folder | Current status | Expected backend/integration owner | Public-site reconciliation |
|---|---|---|---|---|---|
| 01 | Website Content Management | [Open](01-website-content-management/README.md) | Not started | Public website migration stream plus an approved internal adapter/contract; internal owner remains gated | Required |
| 02 | Careers | [Open](02-careers/README.md) | Not started | Public website migration stream plus an approved internal adapter/contract; internal owner remains gated | Required |
| 03 | Career Submissions | [Open](03-career-submissions/README.md) | Not started | Public website migration stream plus an approved internal adapter/contract; internal owner remains gated | Required |
| 04 | Services | [Open](04-services/README.md) | Not started | Public website migration stream plus an approved internal adapter/contract; internal owner remains gated | Required |
| 05 | Service Submissions | [Open](05-service-submissions/README.md) | Not started | Public website migration stream plus an approved internal adapter/contract; internal owner remains gated | Required |
| 06 | Calendar | [Open](06-calendar/README.md) | **Implemented** (backend; D-009 Accepted / owner-ratified; migration `20260909194410_AddCalendarEntries`) | Calendar | No public overlap currently approved; reconcile any discovered overlap |
| 07 | Task Management | [Open](07-task-management/README.md) | Not started | Tasks | No public overlap currently identified |
| 08 | Vendors Directory | [Open](08-vendors-directory/README.md) | Not started | Vendors | No public overlap currently identified |
| 09 | Files Repository | [Open](09-files-repository/README.md) | Backend implemented (D-014); automated validation complete; manual acceptance pending | Files Repository + File Storage foundation | Public attachment reuse/adaptation remains gated if introduced |
| 10 | Profiles | [Open](10-profiles/README.md) | **Implemented** (V1 bio/phone backend per D-008) | Profiles | No public overlap currently identified |
| 11 | Meeting Details | [Open](11-meeting-details/README.md) | **Implemented** (backend; [D-010](../docs/internal-system/decisions/D-010-MEETING-DETAILS-PHYSICAL-AND-BEHAVIOR.md) **Accepted / owner-ratified**; migration `20260910165614_AddMeetingDetails`) | Meeting Details | No public overlap currently identified |
| 12 | Employment Portal | [Open](12-employment-portal/README.md) | Backend implemented (D-015 Accepted / owner-ratified); automated validation complete; manual acceptance pending | Employment Portal (`src/Modules/EmploymentPortal`); Bootstrap/D-011 remains `src/Modules/Employment`; identity-link writes remain Authentication-owned; committee membership writes via Organization contract | No public overlap currently identified |
| 13 | Chat System | [Open](13-chat-system/README.md) | Not started | Chat, using File-storage foundation for attachments | No public overlap currently identified |

**Also implemented (foundation, not a numbered feature row):** Shared Audit (`shared_audit_events`) via migration `AddSharedAuditFoundation`.

## Common workflow

1. Confirm the normative requirements and RBAC policy.
2. Ratify the physical model, exact constraints and indexes, sole table owners, application contracts and migration ordering for the feature.
3. Implement on a dedicated feature branch based on the latest reviewed `main`.
4. Add any approved migration only through the central internal migration stream and designated maintainer.
5. Run focused and repository-wide automated tests.
6. Run feature-specific smoke tests.
7. Complete an independent review and resolve every finding.
8. Commit only after review approval.

## Normative references

- [Requirements baseline](../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../docs/internal-system/RBAC_POLICY.md)
- [Canonical logical data model](../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Module ownership](../docs/internal-system/MODULE_OWNERSHIP.md)
- [Public-site reconciliation gate](../docs/internal-system/PUBLIC_SITE_RECONCILIATION.md)
- [Implementation sequence](../docs/internal-system/IMPLEMENTATION_SEQUENCE.md)
- [Decision records](../docs/internal-system/decisions/)
