---
title: A Square Public Website and Internal System Schema Reconciliation
version: 0.3
status: closed-for-persistence-sot
last_updated: 2026-09-25
---

# 1. Purpose

Reconcile the former PublicApi website SoT with the ASquare-System database so System owns website persistence without colliding with Organization HR departments.
# 2. Outcome (2026-09-16)

**Gate closed for persistence/domain SoT** under [D-026](decisions/D-026-WEBSITE-SOT-IN-INTERNAL-DATABASE.md).
**Module packaging** updated under [D-027](decisions/D-027-WEBSITE-MODULE-OWNERSHIP-REFACTOR.md):

```text
Careers | Services | Website.Content | Website.Submissions
```

`entra_role_assignment_audit_events` / ContentGovernance ownership was removed; the table is dropped by migration `DropEntraRoleAssignmentAuditEvents`.

**Amended 2026-09-25 ([D-036](decisions/D-036-PUBLIC-SITE-UI-AND-SUBMISSIONS-REVIEW.md)):** the gate is **closed for persistence source of truth**. Public content is edited in the public site's CMS inspector through `/api/v1/cms/*` at launch; the public forms live only on the public website (the internal copies are deleted); public submissions are reviewed through an internal review screen delivered before launch (committee members list/view, CEO-only transitions with a required note, status history, shared audit event, outbox e-mail).

**Amended 2026-10-03 ([D-049](decisions/D-049-PARTICIPANT-VISIBILITY-ADMINISTRATION-AND-PROJECT-WORKFLOW.md)):** active global Administration may also list, view, and change status for Career Applications and Service Requests. Meeting Booking transitions remain CEO-only.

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

## Dedicated-internal Reports and Notes classification

Reports, report recipients, report attachments, and personal notes are exclusively internal. They do not recreate, adapt, reference, or write public Website Content, Careers, Services, or Submissions tables. Report bytes use the internal File Storage foundation. Migration `20261002025953_AddReportsAndPrivateNotes` has no public-site schema overlap.

# 5. Remaining follow-ups

- Port Application/API handlers to System Host (not in D-026 persistence phase).
- Export/import non-seed production submission rows if any exist.
- Retire PublicApi database after frontend/BFF cutover.
