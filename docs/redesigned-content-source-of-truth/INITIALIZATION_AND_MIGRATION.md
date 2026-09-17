# Initialization and migration policy (D-20)

Transition from current EF Core `HasData` production seeds to PostgreSQL runtime source of truth with immutable revisions and authenticated internal editing.

## Current state (implemented in WP14D)

| Area               | Seed mechanism                                                                    | Notes                                      |
| ------------------ | --------------------------------------------------------------------------------- | ------------------------------------------ |
| Departments (3)    | Historical `HasData` in InitialDepartments; WP14D removed mutable model `HasData` | Fixed UUIDs; redesigned copy in revisions  |
| Services (18)      | Historical `HasData` in AddServices                                               | Fixed UUIDs; revisions published in B      |
| Company profile    | Historical `HasData` in AddCompanyContent                                         | Fixed UUID; Home/values in revisions       |
| Contact channels   | Migration B seven-root baseline                                                   | Email + Instagram only                     |
| Catalogs           | Migration B                                                                       | Department singleton + 3 service + contact |
| Portfolio, Careers | None                                                                              | Empty; no Career CMS                       |
| App startup        | No runtime seeder                                                                 | Must remain so                             |

Historical migrations already insert the legacy department, service, and company-profile rows for **every** database that reaches WP14. Therefore Migration B never treats “missing legacy row” as a fresh-insert opportunity — **absence is always failure**.

Migration B **does** create seven **new** D-20 aggregate roots (two contact channels, one department catalog, three service catalogs, one contact catalog). That initial root creation is **not** legacy-row reconstruction and must never run when a required legacy row is missing or mismatched.

## Locked strategy

Two additive migrations — **never** startup seeding, **never** routine force overwrite, **never** automatic insert-if-missing after baseline, **never** silent overwrite, **never** random root UUID generation at migration execution.

### Migration A — additive staging schema (safe to leave applied)

1. Introduce `content_baseline_applications` (empty).
2. Add **new columns as nullable** on **existing** roots (including every field that will later be `NOT NULL`, such as `public_route_key` and `leadership_paragraph`).
3. Create new WP14C root/revision/event/catalog tables and constraints as designed.
4. **Leave all new WP14C root tables empty** — no baseline content, no root inserts, no catalog rows, no publication events.
5. Add only constraints that are valid **before** backfill (e.g. optional FKs that allow nulls; no required uniqueness on unfilled columns; `department_catalogs.singleton_key` may be deferred until Migration B if needed).
6. Remove mutable `HasData` model metadata from entity configurations.
7. **Explicitly test** that generated Migration A SQL contains **no `DeleteData`** on content tables. If EF emits deletes, replace with a reviewed no-op / empty migration.
8. Historical migrations remain unchanged.

Migration A may remain applied if Migration B is later blocked. It must contain only safe nullable/additive schema. Migration A leaves all four WP14C root tables empty: `contact_channels`, `department_catalogs`, `service_catalogs`, and `contact_catalogs`. Therefore, none of the seven new stable roots exists before Migration B.

### Migration B — guarded baseline / backfill (all-or-nothing)

Required sequence inside **one transaction**:

1. **Begin transaction.**
2. Confirm the expected WP14 baseline marker (`baseline_id = 'wp14-approved-v1'`) is **absent**. If present → no-op commit (already applied).
3. **Global legacy fingerprint preflight — validate the complete legacy data set before any mutation:**
   - The company-profile fixed-UUID row exists **exactly once**.
   - All **three** department fixed-UUID rows exist **exactly once**.
   - All **eighteen** service fixed-UUID rows exist **exactly once**.
   - Expected values and relationships match the locked baseline manifest (including department ↔ service ownership).
   - Fingerprints use an **explicit canonical serialization:** fixed column order per aggregate type; normalized UTF-8; explicit null marker; invariant formatting (no locale-dependent numbers/dates); deterministic child ordering; every persisted business value and relationship included.
   - **Any** missing, modified, duplicated, or unexpected legacy target → **abort before any mutation**. Never insert a missing legacy company/department/service row. Never silently overwrite a mismatch.
4. **Verify new WP14C root tables contain no unexpected rows.** Fresh post–Migration A state must have **zero** rows in: `contact_channels`, `department_catalogs`, `service_catalogs`, `contact_catalogs` (and their revision/event tables if present). Any pre-existing unexpected row → **abort before any mutation**.
5. **Insert exactly seven new stable roots** using canonical UUID constants and canonical keys from the locked WP14 baseline manifest (fixed manifest constants — **not** generated randomly at migration execution):
   - two contact-channel roots: **Email** (`canonical_channel_key = email`), **Instagram** (`canonical_channel_key = instagram`);
   - one department-catalog root (`singleton_key = 1`);
   - three service-catalog roots: **IT**, **Marketing**, **Events** (each bound to the correct legacy department UUID);
   - one contact-catalog root (bound to the legacy company-profile UUID).
6. Insert immutable baseline revisions and catalog entries referencing those roots (company profile, departments, services, the two new contact channels, department catalog, per-department service catalogs, contact catalog). Fill nullable root columns such as `public_route_key`. Do **not** set published pointers yet.
7. Insert approved child records under those revisions (Home blocks, values, features, catalog entries). Contact catalog entries cover email + Instagram only.
8. For **every** root/catalog whose published pointer will be established, insert exactly one immutable typed `*_publication_events` row with:
   - `actor_kind = SystemBaseline`
   - `system_actor_code = wp14-baseline-migration`
   - Entra tenant/object IDs **null** (never invent a fake Entra UUID)
   - typed `<root_id>` + `<revision_id>` composite FK
   - `baseline_id`, `baseline_payload_sha256` (canonical lowercase hex SHA-256 matching `^[0-9a-f]{64}$`, validated before insert), NOT NULL `correlation_id`, `published_at` = database/migration timestamp
9. Update each root with the exact `published_revision_id` + `published_event_id` pair (triple composite FK) in the same transaction.
10. Verify exact counts, relationships, ordering, publication completeness, and absence of extras (including department display order **IT → Marketing → Events**, closed `public_route_key` allowlist, CTA copy, Leadership paragraph, contact catalog membership/order, aggregate-scoped pointers).
11. Add `NOT NULL`, uniqueness, check (including SHA-256 `^[0-9a-f]{64}$`), composite FK, immutability triggers (`ERRCODE = 'ASQ01'`), and catalog integrity constraints that were deferred from Migration A (including service slug remaining `varchar(100)` — **no widen**).
12. Insert `content_baseline_applications` (`baseline_id`, lowercase hex `content_checksum` matching `^[0-9a-f]{64}$`, `system_actor_code`, `migration_correlation_id`, `applied_at`) in the **same transaction**.
13. **Commit** atomically. Any failure after step 5 rolls back all seven roots, all revisions/events/pointers, and the marker — **no partial root persistence**.

**Locked rule:** Migration B must not set published pointers without typed publication events. Published revision and event pointers are always paired. The canonical baseline checksum is explicitly **lowercase hexadecimal** and validated before insertion.

### WP14 baseline manifest — seven new stable roots (locked constants)

Canonical root UUIDs and canonical keys are fixed parts of the WP14 baseline manifest and checksum input. They are **not** generated at migration runtime.

| New root kind      | Canonical key / invariant                 | Root UUID                              | Parent legacy root                 |
| ------------------ | ----------------------------------------- | -------------------------------------- | ---------------------------------- |
| Contact channel    | `canonical_channel_key = email`           | `33333333-3333-3333-3333-333333333301` | `company_profile` `22222222-…2201` |
| Contact channel    | `canonical_channel_key = instagram`       | `33333333-3333-3333-3333-333333333302` | `company_profile` `22222222-…2201` |
| Department catalog | `singleton_key = 1` (PostgreSQL enforced) | `44444444-4444-4444-4444-444444444401` | —                                  |
| Service catalog    | IT department                             | `44444444-4444-4444-4444-444444444411` | department `11111111-…1101`        |
| Service catalog    | Events department                         | `44444444-4444-4444-4444-444444444412` | department `11111111-…1102`        |
| Service catalog    | Marketing department                      | `44444444-4444-4444-4444-444444444413` | department `11111111-…1103`        |
| Contact catalog    | company-profile ownership                 | `44444444-4444-4444-4444-444444444421` | `company_profile` `22222222-…2201` |

Duplicate prevention (PostgreSQL):

- contact-channel roots: `UNIQUE (canonical_channel_key)`;
- service-catalog roots: `UNIQUE (department_id)` — at most one catalog per department;
- contact-catalog root: `UNIQUE (company_profile_id)` — at most one catalog per company profile;
- department-catalog root: `singleton_key smallint NOT NULL DEFAULT 1` with `CHECK (singleton_key = 1)` and `UNIQUE (singleton_key)` — at most one row in the entire table.

### Legacy vs new-root distinction (locked)

| Category                               | Roots                                                                                     | Migration B behavior                                                                                  |
| -------------------------------------- | ----------------------------------------------------------------------------------------- | ----------------------------------------------------------------------------------------------------- |
| **Legacy extended** (pre-exist)        | `company_profile`, three `departments`, eighteen `services`                               | Preflight fingerprint only; backfill revisions on existing rows; **never** insert missing legacy rows |
| **New D-20 aggregate** (empty after A) | two `contact_channels`, `department_catalog`, three `service_catalogs`, `contact_catalog` | Insert exactly seven stable roots (step 5) before any revision referencing them                       |

If any expected legacy row is absent or mismatched, abort **before** creating a new root. If any new-root table already contains an unexpected row before step 5, abort **before** creating roots. All seven root insertions, revisions, events, pointers, and the marker share the same transaction.

### Clarifications (locked)

| Topic                    | Rule                                                                                                                                        |
| ------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------- |
| New databases            | Historical migrations ensure legacy rows exist before Migration B; absence is always failure                                                |
| Fresh-insert path        | **Removed** — never insert missing **legacy** rows during baseline; seven **new** D-20 roots are created only after legacy preflight passes |
| New-root UUIDs           | Fixed manifest constants only — never random at migration execution                                                                         |
| Partial root persistence | **Forbidden** — any Migration B failure rolls back all seven roots and downstream baseline data                                             |
| Migration A alone        | Safe schema only; deployment stops if Migration B is blocked                                                                                |
| Operator action          | Explicit review required; retry only after resolving the mismatch                                                                           |
| Resurrection             | None — unpublished/archived content is not automatically restored                                                                           |
| Force mode               | No routine production `--force`                                                                                                             |
| Startup                  | No automatic startup seeding                                                                                                                |
| Strings in Migration B   | Initialization history only; after success, PostgreSQL + internal system are runtime truth                                                  |

### Department display order (baseline and public)

Canonical published order (locked):

1. **IT** (`public_route_key = it`, slug `it-solutions`)
2. **Marketing** (`public_route_key = marketing`, slug `marketing`)
3. **Events** (`public_route_key = event-planning`, slug `event-coordination`)

This order governs baseline data, API responses, frontend parity, and ordering tests.

### Approved baseline payload includes

- Company profile identity fields; name exactly **A Square**
- Typed Home blocks: `Mission`, `Ecosystem`, `GivingBack`, `CallToAction`
  - CallToAction title: `Ready to Build With A Square?`
  - CallToAction body: `Collaborate with A Square student teams for software engineering, growth marketing, or event planning.`
- Guarded copy of legacy `company_profile.mission` into the typed Mission revision (legacy column becomes transitional only)
- Company values
- Departments with `public_route_key`, tagline, descriptions, Leadership paragraph, features (titles only; feature `description` SQL `NULL`), display order above
- Eighteen verified services
- Contact channels: `contact@a-square.org` and Instagram `https://www.instagram.com/asquare.jo/`

### Approved baseline payload excludes

- Eleven placeholder careers
- Department statistics
- Leadership identities / biographies / portraits
- Portfolio items
- LinkedIn
- Location / address channels
- `it-department@asquare.org`, `contact@a-square.com`
- Google site verification token
- Department feature descriptions (no approved prose in the redesigned baseline; stored as SQL `NULL`, never title-duplication or invented text)

## Required-column sequencing

| Phase       | Rule                                                                                                                                                 |
| ----------- | ---------------------------------------------------------------------------------------------------------------------------------------------------- |
| Migration A | `public_route_key`, `leadership_paragraph`, and every other new required field start **nullable**                                                    |
| Migration B | Backfill + validate, then establish `NOT NULL` / check / unique constraints                                                                          |
| Rollback A  | Drop additive nullable columns/tables if rolling back Migration A before B; restore prior model snapshot carefully; no content loss expected         |
| Rollback B  | Transaction abort leaves DB unchanged except Migration A schema; if B failed mid-flight, transaction must roll back completely — no partial baseline |

## Backup and recovery procedures

| State                                    | Procedure                                                                                                                                                                                                                                                                                |
| ---------------------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Before Migration A                       | Take PostgreSQL backup / confirm PITR readiness; record schema version                                                                                                                                                                                                                   |
| Migration A applied, Migration B blocked | Leave A applied; **do not** force B; operator diagnoses fingerprint mismatch; fix environment only under review; re-run B after resolution                                                                                                                                               |
| Migration B transaction failure          | Automatic rollback of B; investigate logs; no baseline marker inserted; retry only after fix                                                                                                                                                                                             |
| Successful migration                     | Retain pre-A backup through soak; verify checksum; enable content integration slices                                                                                                                                                                                                     |
| Multi-environment rollout                | Apply A→B per environment independently; each environment must pass its own preflight; never copy production rows blindly into staging without fingerprint awareness                                                                                                                     |
| Disaster recovery                        | Restore from pre-deployment backup or PITR to last known-good; optionally design a future import/export tool that **refuses to overwrite an applied baseline by default**; UI recovery uses Git tag only as visual/parity reference — **not** a post-cutover production content fallback |

## Baseline Git tag role (locked)

Tag `baseline/redesigned-hardcoded-ui` (`66a7ad1`) is:

- Visual / content **reference**
- Parity-test **input**
- **Pre-cutover** recovery point for the hardcoded UI era

It is **not** a post-cutover production fallback. After PostgreSQL is authoritative, application rollback uses the last known-good **database-backed** release while preserving DB/migration state (see [`FRONTEND_INTEGRATION.md`](FRONTEND_INTEGRATION.md)).

## Optional future import/export

May be designed later for DR / new-environment edge cases. Must refuse to overwrite an applied baseline by default. Must never run on startup. Not required for initial WP14.
