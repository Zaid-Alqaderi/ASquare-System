# Company Bootstrap and Development tools

Operator documentation for Company Bootstrap V1 and Development sample seeding per [D-011](../../docs/internal-system/decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md).

## Manifests

- Committed fake example only: `tools/bootstrap/manifests/company.manifest.example.json`
- Real local manifests: gitignored (`*.local.json` / `company.manifest.local.json`)
- Never invent real A Square employee PII in committed fixtures
- Never put identity-provider secrets in a manifest

### Owner-data collection checklist (real manifest)

1. Stable UUID per real employee (generate once; keep custody)
2. Official `employee_number`, `display_name`, Purelymail `work_email`
3. Initial `employment_status`, `hired_at`, `activated_at` (UTC)
4. Active `jobAssignment` object: UUID + title + start instant
5. Active `departmentMembership` object when applicable: UUID + department code + start instant
6. Each `roleAssignments[]` object: UUID + role code + optional HeadOfDepartment scope + start instant
7. Each Administration Committee `organizationalGroupMemberships[]` object only when explicitly true
8. `statusHistory` and `changeSet` objects with their own UUIDs and timestamps (`changeSet.operationType` must be a DB-allowed value such as `Hire` or `Activate`)
9. Which employee is the bootstrap CEO
10. Optional later identity subjects for the separate identity-link phase
11. Confirm no invented A Square PII appears in committed fixtures

## Commands

See `src/Tools/A.Square.InternalSystem.Bootstrap.Cli` and [docker/infrastructure/postgres/README.md](../../docker/infrastructure/postgres/README.md).

Exit codes: `0` success/idempotent match; `2` validation; `3` drift; `4` environment refused; `5` lock busy; `6` partial identity completion; `1` unexpected.
