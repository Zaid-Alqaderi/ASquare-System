---
title: A Square Public Website and Internal System Schema Reconciliation
version: 0.2
status: open-gate
last_updated: 2026-09-02
---

# 1. Purpose

The public website has an existing PostgreSQL/EF Core migration stream. The internal system must manage public content, careers, services and submissions without creating competing authoritative records or a second incompatible migration history.

# 2. Evidence available

The `Website Compressed.zip` public-backend export was inspected. It contains:

- `A.Square.PublicApi.slnx`, observed inside the export and not expected to exist in the internal-system repository
- `PublicWebsiteDbContext`
- `PublicWebsiteDbContextModelSnapshot`
- Migrations covering Departments, Services, Company Content, Portfolio, Careers, service slugs, Submissions and redesigned content
- Domain entities and EF configurations for Careers, Company Content, Content Governance, Departments/Services, Portfolio and Submissions
- Architecture and decision documents

The export also contained build output, which is irrelevant to reconciliation. The exact public repository branch and commit represented by that export remain unknown and must be recorded before final ratification. Public-schema reconciliation therefore remains open, and the EF Core migration gate remains active for public-overlapping work. Under D-007, it does not block migrations confined to the dedicated internal database and `internal` schema.

# 3. Current rule

Until this document is completed and approved:

- Do not recreate or rename public-owned tables.
- Do not generate internal migrations for public Departments, Services, Careers, Content, Portfolio, Submissions, submission attachments or notification outbox.
- Do not assume public and internal records can share a `DbContext` merely because they share PostgreSQL.
- Do not duplicate status enumerations, public identifiers, slugs or attachment roots.
- Internal management APIs must adapt to or call the public owner through approved contracts.
- The internal `departments` table is authoritative only for internal organizational membership; it does not replace the public department records.

# 4. Reconciliation classification

For every relevant public object, select exactly one classification:

| Classification | Meaning |
|---|---|
| Reuse | Internal system reads/writes the existing table through the public owner or an approved shared owner |
| Extend | Existing table remains authoritative and receives approved compatible fields/migrations from its owner |
| Reference | Internal table stores only the public record identifier and does not duplicate the record |
| Adapt | An application/integration contract translates between separate models |
| Create | No equivalent exists; the internal owner may create a new physical table after approval |

# 5. Required inventory

Record for each public table:

- Physical table and schema name
- Primary key and public/business identifiers
- Columns, types and nullability
- Foreign keys and delete behavior
- Unique/check constraints
- Indexes
- EF entity and configuration
- Creating and latest modifying migration
- Current write owner
- Internal use case
- Chosen classification
- Required contract or migration

# 6. Objects requiring explicit decisions

| Domain | Questions to resolve | Status |
|---|---|---|
| Departments | Is the public `departments` table the shared canonical department root or a public projection? | Open |
| Services | Does internal management write through the existing service owner? | Open |
| Careers | Does internal management write through the existing career owner? | Open |
| Company Content | Which public revision/publication tables remain authoritative? | Open |
| Submissions | Which public status/history definitions are preserved, and how does CEO-only processing attach? | Open |
| Attachments | Can internal `stored_file_objects` be shared, or is an adapter required for public submission files? | Open |
| Notification outbox | Reuse public outbox, create module-specific outbox, or define one shared integration owner? | Open |
| Portfolio | Confirm whether the internal system manages Portfolio in version one and through which owner | Open |

# 7. Required output

Checkpoint 3C.6 closes only when the team approves:

- Completed inventory and classification
- Final physical ER diagram
- Final data dictionary
- Constraint and index specification
- Table and migration ownership matrix
- Migration/deployment order
- Application contracts between internal and public modules
- Exact public snapshot branch and commit

# 8. Gate

No internal EF Core migration may overlap the public migration stream before this checkpoint is approved. D-007 permits only migrations exclusive to the separate internal database; it does not close or weaken this public-integration gate.
