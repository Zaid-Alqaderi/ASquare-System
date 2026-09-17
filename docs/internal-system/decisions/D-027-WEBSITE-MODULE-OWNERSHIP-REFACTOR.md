---
title: Website Module Ownership Refactor (Careers, Services, Website.Content, Website.Submissions)
status: accepted
date: 2026-09-16
supersedes_for_scope: D-026 module packaging names
related: D-007, D-026
---

# Decision

- Status: Accepted
- Date: 2026-09-16

Public website SoT packaging in ASquare-System is:

```text
Careers
Services
Website.Content
Website.Submissions
```

plus deferred `ContentGovernance` ownership for `entra_role_assignment_audit_events` only.

`Organization.Department` is the canonical company department. Business FKs on Careers, Services, Portfolio items, and service requests target Organization departments. Website department page CMS remains in `website_departments` (entity `DepartmentPageContent`) with `organization_department_id`.

`EntraRoleAssignmentAuditEvent` is general Entra membership audit, not website-specific. It is **not** moved into Website.Content. Identity/Organization employee reconciliation remains frozen; this audit table stays under slim ContentGovernance until a later owner decision.

# Consequences

- Obsolete top-level modules removed: WebsiteDepartments, WebsiteContent, WebsiteSubmissions, Portfolio (merged).
- Migration `AddCanonicalDepartmentOwnership` remaps business `department_id` values after dropping website_departments FKs, then drops `website_department_organization_links`.
- Physical table names are preserved except link-table drop.
