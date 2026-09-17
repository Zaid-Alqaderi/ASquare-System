# Test and rollout plan (D-20)

**WP14D implemented** the PostgreSQL schema, Migration A/B, immutable-history, catalog, and baseline-content gates below. **WP14E implemented** public-read projection, D-20 cache headers, and frontend source-of-truth cutover. Content-management HTTP commands and the internal system remain later packages.

## Gates

### Baseline A/B

- [ ] Migration A: nullable additive schema; no `DeleteData`; service `slug` remains `varchar(100)` (no widen)
- [ ] Migration A: all new WP14C root tables empty (zero rows in contact channels, catalogs)
- [ ] Migration B: global legacy fingerprint preflight; abort before any mutation
- [ ] Migration B: verify new-root tables contain no unexpected rows before root creation
- [ ] Migration B: insert exactly seven new stable roots (manifest UUIDs/keys) before revisions
- [ ] Migration B: immutable baseline revisions + catalog revisions after root creation
- [ ] Migration B: exactly one typed `SystemBaseline` publication event per published root/catalog
- [ ] Migration B: update each root with paired `published_revision_id` + `published_event_id`
- [ ] Migration B: verify counts/relationships/completeness; insert baseline-application marker; commit atomically
- [ ] Migration B: induced failure after root creation rolls back all seven roots and downstream baseline data
- [ ] Successful baseline application cannot create a second baseline/root set
- [ ] Human actor fields rejected on `SystemBaseline` events and vice versa
- [ ] Failure to insert any publication event rolls back all pointers/baseline data
- [ ] Department catalog order IT → Marketing → Events
- [ ] Contact catalog: email + Instagram URL only; sole ordering authority
- [ ] Owner clarification (2026-08-28): Migration A creates nullable `department_feature_revisions.description`
- [ ] Owner clarification (2026-08-28): Migration B stores SQL `NULL` for every baseline feature description (never title duplication or empty string)
- [ ] Owner clarification (2026-08-28): canonical payload uses `__NULL__` for absent feature descriptions; checksum matches marker and publication events
- [ ] Valid non-null feature description succeeds; empty/whitespace-only non-null description fails `description IS NULL OR description ~ '[^[:space:]]'`; overlength fails

### Seven-root baseline creation (PostgreSQL)

- [ ] Fresh Migration A state: zero rows in `contact_channels`, `department_catalogs`, `service_catalogs`, `contact_catalogs`
- [ ] Migration B creates exactly seven roots with manifest UUIDs/keys
- [ ] Contact channels: `email` and `instagram` canonical keys only
- [ ] Service catalogs bind to IT, Events, Marketing department UUIDs
- [ ] Contact catalog binds to legacy company-profile UUID
- [ ] Duplicate `canonical_channel_key` fails
- [ ] Duplicate service catalog per department fails
- [ ] Pre-existing unexpected new-root row aborts before mutation
- [ ] Missing/mismatched legacy rows abort before root creation
- [ ] Post-root failure rolls back all seven roots and all later baseline data
- [ ] Second baseline application is rejected (marker present / no duplicate roots)

### Department-catalog singleton (PostgreSQL)

- [ ] First root with `singleton_key = 1` succeeds
- [ ] Second root fails `UNIQUE (singleton_key)`
- [ ] `singleton_key` ≠ 1 fails `CHECK (singleton_key = 1)`
- [ ] Baseline migration creates exactly one department catalog
- [ ] Failed duplicate insertion cannot alter published catalog or history

### Publication integrity (PostgreSQL)

- [ ] No polymorphic `content_publication_events` / `aggregate_type` publication FK
- [ ] Pointer without event fails
- [ ] Pointer with event from another root fails
- [ ] Pointer with mismatched revision fails
- [ ] Event referencing another root’s revision fails
- [ ] Update immutable revision → SQLSTATE `ASQ01`
- [ ] Delete immutable revision → SQLSTATE `ASQ01`
- [ ] Update publication event → SQLSTATE `ASQ01`
- [ ] Delete publication event → SQLSTATE `ASQ01`
- [ ] Update/delete immutable catalog history → SQLSTATE `ASQ01`
- [ ] Assert `ASQ01` via exception SQLSTATE property (not message matching)
- [ ] Duplicate `SystemBaseline` event for root/baseline fails
- [ ] Null baseline `correlation_id` fails
- [ ] Normal Human publication succeeds with valid Entra identity
- [ ] Valid 64-char lowercase SHA-256 succeeds; 63/65, uppercase, non-hex, whitespace fail
- [ ] Null SystemBaseline checksum fails; non-null Human checksum fails
- [ ] No `char(64)` checksum columns; all use `varchar(64)` + `^[0-9a-f]{64}$`

### Aggregate-scoped pointers

- [ ] Every root uses composite FK `(root.id, pointer)` → `revisions(root_id, id)`
- [ ] Cross-root draft/published pointers fail at PostgreSQL
- [ ] No simple single-column revision-pointer FKs
- [ ] Published revision/event pair CHECK and triple FK to typed events

### Service catalog Department integrity

- [ ] IT catalog cannot contain a Marketing Service
- [ ] Forged/copied mismatched `department_id` fails
- [ ] Duplicate Service membership fails
- [ ] Duplicate display order fails

### Contact catalog ordering

- [ ] Duplicate order / membership fails
- [ ] Cross-root catalog pointers fail
- [ ] No joined-table contact-order index as ordering authority
- [ ] `contact_channel_revisions` has no authoritative public `display_order`

### Append-only revisions

- [ ] Save inserts new revision; prior draft row unchanged
- [ ] Publish writes typed publication event; revision row unchanged
- [ ] Restore creates new draft revision
- [ ] Later human publication uses Entra identity (`actor_kind = Human`)
- [ ] Careers CMS tables absent from initial WP14 schema

### Cache

- [ ] Next fetches use `cache: "no-store"` (no revalidate)
- [ ] API headers: `max-age=0, s-maxage=<TTL>, must-revalidate`
- [ ] Careers list **and** detail both `s-maxage=30`
- [ ] No stale-while-revalidate / stale-if-error
- [ ] After expiry + origin failure → error UI; Age beyond TTL rejected

### Entra audit ingestion

- [ ] Diagnostic export → Event Hub configured
- [ ] Dedup tenant+event ID; watermark reconciliation
- [ ] Fail-closed internal readiness on gap/unhealthy ingestion

### Frontend / routes

- [ ] Placeholders removed; `/careers/apply` → `/careers`
- [ ] No career detail **page**; no Portfolio UI launch gate
- [ ] Routes only `/departments/it|marketing|event-planning`

### Roles / rollback

- [ ] No self-assignment; assignment audit ingested
- [ ] Post-cutover rollback = DB-backed release; no hardcoded fallback

## Rollout

1. Migration A → B
2. DTO extensions
3. Departments/Services FE
4. Site/Home FE
5. Careers empty-state
6. Contact + static legal
7. Internal CMS + Entra audit worker (parallel)
