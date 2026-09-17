# A Square Internal System Documentation

## Status

This directory is the version-controlled source of truth for the A Square internal company-management system. The functional requirements and Checkpoint 3C logical model are locked. D-007 ratifies the dedicated internal database and the implemented shared physical foundation. Public-schema reconciliation remains open for public-integrated features.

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

No contributor or agent may silently resolve a conflict. Record the conflict and obtain approval.

## Document index

| Document | Purpose | Status |
|---|---|---|
| `REQUIREMENTS_BASELINE.md` | All thirteen features and system-wide behavior | Locked |
| `RBAC_POLICY.md` | Roles, groups, scopes and feature authorization | Locked |
| `CANONICAL_DATA_MODEL.md` | Logical tables, columns, relationships and invariants | Locked logical model |
| `PHYSICAL_DATA_MODEL.md` | Implemented 11-table shared foundation and ER diagram | Ratified foundation |
| `DATABASE_CONSTRAINTS_AND_INDEXES.md` | Named physical foundation enforcement | Ratified foundation |
| `CHAT_PHYSICAL_MODEL.md` | Chat and file-storage physical model | Implementation candidate; ratification required for production migration |
| `AUTHENTICATION_HANDOFF_CONTRACT.md` | Authentication-adapter and current-employee boundary | Ratified contract |
| `MIGRATION_STRATEGY.md` | Single internal context and migration stream | Ratified by D-007 |
| `MODULE_OWNERSHIP.md` | Write owners, dependencies and migration boundaries | Foundation ratified; future tables gated |
| `PUBLIC_SITE_RECONCILIATION.md` | Public-schema inventory and reuse/adaptation decisions | Open gate |
| `IMPLEMENTATION_SEQUENCE.md` | Branches, checkpoints and acceptance gates | Active plan |
| `decisions/` | Focused, durable decisions that must not be rediscovered | Locked where marked |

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
- The root `features/` directory contains coordination documentation only. Profiles, Calendar, Meeting Details and the other business features remain unimplemented.
- The public website backend has a separate implemented schema and migration history.
- The internal foundation has one `InternalSystemDbContext`, one migration stream and 11 tables under `internal`; it contains no business feature endpoints.
- Public-site reconciliation must be approved before any overlapping public integration or migration is created.

## Immediate next checkpoint

1. Review and validate the combined code-and-documentation foundation.
2. Apply `InitialInternalFoundation` only against a disposable PostgreSQL container until shared-environment deployment is separately approved.
3. Designate the migration maintainer.
4. Complete `PUBLIC_SITE_RECONCILIATION.md` before public-integrated work.
5. Implement feature branches in the approved dependency order without competing contexts or table owners.

The remaining gate is intentional: no later migration may be generated from the logical model alone, and no internal migration may overlap the public migration stream before reconciliation approval.
