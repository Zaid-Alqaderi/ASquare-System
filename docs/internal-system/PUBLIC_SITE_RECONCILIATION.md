---
title: A Square Public Website and Internal System Schema Reconciliation
version: 0.3
status: closed-for-persistence-sot
last_updated: 2026-09-16
---

# 1. Purpose

Reconcile the former PublicApi website SoT with the ASquare-System database so System owns website persistence without colliding with Organization HR departments.
tell cusror
# 2. Outcome (2026-09-16)

**Gate closed for persistence/domain SoT** under [D-026](decisions/D-026-WEBSITE-SOT-IN-INTERNAL-DATABASE.md).
**Module packaging** updated under [D-027](decisions/D-027-WEBSITE-MODULE-OWNERSHIP-REFACTOR.md):

```text
Careers | Services | Website.Content | Website.Submissions
```

`EntraRoleAssignmentAuditEvent` remains deferred under slim ContentGovernance (not website-specific).

# 3. Department classification

| Object | Classification | Notes |
| --- | --- | --- |
| Organization `internal.departments` | Keep (HR) | Canonical company departments |
| Public CMS pages | `internal.website_departments` as `DepartmentPageContent` | Owns `organization_department_id`; link table dropped after backfill |
| Careers / Services / Portfolio / ServiceRequest | FK Organization departments | Remapped in `AddCanonicalDepartmentOwnership` |

# 4. Classification for other public objects

| Domain | Classification | System owner |
| --- | --- | --- |
| Services + catalogs/revisions | Create (adapted) | Services |
| Company profile / contact / home / legal / dept pages / portfolio / website publication audit | Create (adapted) | Website.Content |
| Careers | Create (adapted) | Careers |
| Career/service submissions, meetings, outbox | Create (adapted) | Website.Submissions |
| Entra role assignment audit | Deferred | ContentGovernance (not website-specific) |

# 5. Remaining follow-ups

- Port Application/API handlers to System Host (not in D-026 persistence phase).
- Export/import non-seed production submission rows if any exist.
- Retire PublicApi database after frontend/BFF cutover.
