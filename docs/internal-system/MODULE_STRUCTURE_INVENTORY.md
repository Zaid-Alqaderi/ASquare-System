# Module Structure Inventory (post D-027 + module restructure)

Updated: 2026-09-24 after ContentGovernance removal, Chat 5-project layout, and Content/Cms split.

## Final tree (in scope)

```text
src/Modules/
  Identity/
  Organization/             # includes department service management
  Careers/
  Services/                 # Domain + Persistence; owns service publication events
  Chat/                     # Api, Application, Domain, Infrastructure, Persistence
  Website/
    Content/                # published website content + public read API
    Cms/                    # drafts, publication log, audit, seeding, cms API (+ Persistence)
    Submissions/
```

## Removed top-level packages

WebsiteDepartments, WebsiteContent, WebsiteSubmissions, Portfolio (merged into Website.Content / Services).
ContentGovernance (unused `entra_role_assignment_audit_events` dropped).
Departments (orphan Entra-era service management; replaced by Organization.ServiceManagement).

## Identity / Organization employees

**Not touched.** No merge, FK, handler move, or employment redesign.
