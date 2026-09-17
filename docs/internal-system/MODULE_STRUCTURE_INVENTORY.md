# Module Structure Inventory (post D-027)

Updated: 2026-09-16 after Domain/Persistence ownership refactor.

## Final tree (in scope)

```text
src/Modules/
  Identity/                 # untouched employee/auth behavior
  Organization/             # employee model untouched; Department canonical
  Careers/
  Services/
  ContentGovernance/        # deferred: entra_role_assignment_audit_events only
  Website/
    Content/
    Submissions/
```

## Removed top-level packages

WebsiteDepartments, WebsiteContent, WebsiteSubmissions, Portfolio (merged into Website.Content / Services).

## Identity / Organization employees

**Not touched.** No merge, FK, handler move, or employment redesign.
