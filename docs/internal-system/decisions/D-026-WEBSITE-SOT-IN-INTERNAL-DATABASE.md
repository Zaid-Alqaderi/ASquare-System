---
title: Website Public SoT Owned by Internal System Database
status: accepted
date: 2026-09-16
supersedes_for_scope: PUBLIC_SITE_RECONCILIATION open-gate (closed for SoT persistence move)
related: D-007
---

# Decision

- Status: Accepted
- Date: 2026-09-16

The ASquare-System PostgreSQL database (`internal` schema, single `InternalSystemDbContext` migration stream) is the authoritative source of truth for website public content, careers, portfolio, and public submissions persistence.

Organization `internal.departments` remains HR/membership-only. Public marketing departments are stored as `internal.website_departments` (WebsiteDepartments module) and linked via `internal.website_department_organization_links`. The entities are not merged.

PublicApi’s separate database/migration stream remains historically valid until cutover; this decision authorizes the System-side SoT schema and does not by itself delete PublicApi hosts or change frontend routing.

# Consequences

- New website SoT tables are owned by System modules: WebsiteDepartments, WebsiteContent, Careers, Portfolio, WebsiteSubmissions, ContentGovernance.
- Future website content/careers/submissions writes target System after API cutover.
- D-007 remains in force for one System DbContext / one migration assembly / `internal` schema; website tables adapt naming where collisions exist (`website_departments`).
