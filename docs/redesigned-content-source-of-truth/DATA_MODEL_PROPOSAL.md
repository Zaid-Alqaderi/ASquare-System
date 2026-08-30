# Data model proposal (D-20)

Proposed **typed additive** schema for WP14 content synchronization. **No migrations in WP14C** — design only.

This document locks **one** append-only revision lifecycle and **one** concrete schema pattern. No alternate topologies.

## Append-only revision lifecycle (locked)

Distinguish four event kinds:

| Kind                            | Mutability                                 | Purpose                                                         |
| ------------------------------- | ------------------------------------------ | --------------------------------------------------------------- |
| **Content revision**            | Immutable after insert                     | Typed payload snapshot                                          |
| **Root pointer transition**     | Concurrency-controlled update on root only | Moves draft/published revision+event pointers / archive flags   |
| **Publication event**           | Append-only typed table per aggregate      | Records who/when a specific root/revision pair became published |
| **Authorization / audit event** | Append-only                                | Role assignment and content-governance audit (separate module)  |

### Rules

1. A **stable aggregate root** owns: aggregate ID; optional `active_draft_revision_id`; optional `published_revision_id` **and** `published_event_id` (paired); archive/publication state where applicable; optimistic concurrency token (`row_version`).

2. Every **Save**:
   - validates the current root concurrency token;
   - **inserts a completely new immutable revision**;
   - copies unchanged fields from the prior draft or published revision;
   - applies requested edits only on the **new** revision;
   - atomically sets `active_draft_revision_id` to the new revision via the **aggregate-scoped composite FK**;
   - **never updates** any previous revision row (including an active draft).

3. **Publishing** (PostgreSQL-enforced order):
   - validates root concurrency and that the exact `active_draft_revision_id` is the revision being published;
   - validates publication completeness invariants;
   - **inserts** one immutable row into the aggregate’s **typed** publication-event table (root/revision composite FK);
   - atomically sets **both** `published_revision_id` and `published_event_id` via the root→event composite FK;
   - optionally clears `active_draft_revision_id`;
   - **never changes** the revision row or any prior event row.

4. **Further editing** after publish: inserts a **new** revision copied from the published revision; does not reopen or mutate the published revision.

5. **Restore**: copies a historical revision into a **new** revision; assigns it as `active_draft_revision_id`; requires normal review/publication.

6. **Archive / unpublish**: updates the stable root pointers under concurrency control (published revision/event pair cleared together when unpublishing); preserves every revision and publication event.

**Do not** store mutable publisher state inside immutable revision rows.
**Do not** use a polymorphic `content_publication_events` table, `aggregate_type` discriminator, or underspecified constraint trigger for publication integrity.

## Aggregate-scoped revision pointers (locked)

A root must **never** point to another aggregate’s revision.

For every stable root / revision pair:

1. Revision PK: `id`
2. Revision root FK: `<root_id>` → root PK, `ON DELETE RESTRICT` / `NO ACTION`
3. Alternate unique key on every revision table: `UNIQUE (<root_id>, id)`
4. Root draft pointer (nullable):

   `FOREIGN KEY (id, active_draft_revision_id) REFERENCES <revisions>(<root_id>, id)`
   `ON DELETE RESTRICT` / `NO ACTION`

5. Root published revision pointer (nullable):

   `FOREIGN KEY (id, published_revision_id) REFERENCES <revisions>(<root_id>, id)`
   `ON DELETE RESTRICT` / `NO ACTION`

6. Root published **event** pointer (nullable) — see Typed publication events:

   CHECK: both `published_revision_id` and `published_event_id` are null, or both are non-null.

   `FOREIGN KEY (id, published_revision_id, published_event_id)`
   → typed `<aggregate>_publication_events (<root_id>, <revision_id>, id)`
   `ON DELETE RESTRICT` / `NO ACTION`

When a pointer is non-null, PostgreSQL proves the revision belongs to **that exact root** and that a matching typed publication event exists. Simple single-column FKs from root pointer → `revisions(id)` are **forbidden**.

No cascade deletion of revisions or events. Tests that attempt cross-root draft/published pointers **must fail at PostgreSQL level**.

Applies to every initial WP14 revisioned aggregate:

- company profile
- department
- service
- contact channel
- department catalog
- service catalog
- contact catalog

## Initial WP14 aggregate coverage

| Aggregate                                      | In initial WP14 revision schema            |
| ---------------------------------------------- | ------------------------------------------ |
| Company profile / Home                         | Yes                                        |
| Company values                                 | Yes (children of company profile revision) |
| Departments                                    | Yes                                        |
| Department features                            | Yes (children of department revision)      |
| Services                                       | Yes                                        |
| Contact channels                               | Yes                                        |
| Department catalog (public list order)         | Yes                                        |
| Service catalog (per-department service order) | Yes                                        |
| Contact catalog (public contact order)         | Yes — sole ordering authority              |
| Careers CMS / opportunity authoring            | **No** — out of scope                      |

### Legacy extended vs new D-20 aggregate roots

| Category                                            | Roots                                                                                     | Migration A                                                        | Migration B                                                                                                   |
| --------------------------------------------------- | ----------------------------------------------------------------------------------------- | ------------------------------------------------------------------ | ------------------------------------------------------------------------------------------------------------- |
| **Legacy extended** (historical migrations)         | `company_profile`, three `departments`, eighteen `services`                               | Add nullable revision pointer columns; tables retain existing rows | Legacy fingerprint preflight only; backfill revisions on existing rows — **never** insert missing legacy rows |
| **New D-20 aggregate** (introduced by WP14C schema) | two `contact_channels`, `department_catalog`, three `service_catalogs`, `contact_catalog` | Root tables created **empty**                                      | Insert exactly **seven** stable roots (manifest UUIDs/keys) **before** revisions referencing them             |

See [`INITIALIZATION_AND_MIGRATION.md`](INITIALIZATION_AND_MIGRATION.md) for the locked Migration B sequence and baseline manifest constants.

### Careers boundary

Existing Careers persistence remains empty and **public-read-only** for WP14. Career CMS/revision authoring is **outside** initial WP14. A future separately reviewed package must apply these same append-only principles before real opportunities can be internally authored. This package does **not** claim Careers CMS is implemented in the initial WP14 revision schema.

## Shared patterns

### Root columns (every content / catalog root)

| Column                     | Type        | Null                   | Notes                                                         |
| -------------------------- | ----------- | ---------------------- | ------------------------------------------------------------- |
| `id`                       | uuid        | NOT NULL PK            | Stable aggregate ID                                           |
| `active_draft_revision_id` | uuid        | NULL                   | Composite FK only; never a simple revision-id FK              |
| `published_revision_id`    | uuid        | NULL                   | Paired with `published_event_id`                              |
| `published_event_id`       | uuid        | NULL                   | Paired with `published_revision_id`; typed event composite FK |
| `is_archived`              | boolean     | NOT NULL DEFAULT false | Soft lifecycle; roots are archived, not physically deleted    |
| `row_version`              | bigint      | NOT NULL DEFAULT 0     | Optimistic concurrency                                        |
| `created_at`               | timestamptz | NOT NULL               | Root creation                                                 |
| `updated_at`               | timestamptz | NOT NULL               | Root pointer/metadata updates only                            |

CHECK (`published_revision_id` IS NULL) = (`published_event_id` IS NULL).

### Revision header columns (every content / catalog revision)

| Column                 | Type         | Null                  | Notes                                 |
| ---------------------- | ------------ | --------------------- | ------------------------------------- |
| `id`                   | uuid         | NOT NULL PK           | Immutable                             |
| `{root}_id`            | uuid         | NOT NULL              | FK → root; `ON DELETE RESTRICT`       |
| `schema_version`       | integer      | NOT NULL CHECK (>= 1) |                                       |
| `content_checksum`     | varchar(128) | NOT NULL              | Of typed payload                      |
| `created_at`           | timestamptz  | NOT NULL              | Insert time                           |
| `created_by_tenant_id` | uuid         | NULL                  | Required for Human-authored revisions |
| `created_by_object_id` | uuid         | NULL                  | Required for Human-authored revisions |

UNIQUE (`{root}_id`, `id`) on every revision table.

Baseline Migration B revisions use typed `SystemBaseline` publication events (below); revision `created_by_*` may be null for baseline-created rows and must be non-null for later human Save operations.

No `published_at` / `published_by_*` on revision rows.

### Typed publication-event tables (locked — no polymorphic alternative)

**Removed / forbidden:** any generic `content_publication_events` design using `aggregate_type`, generic `aggregate_id`, generic `revision_id`, application-only validation, or an underspecified discriminator trigger.

Content Governance/Audit owns these **append-only** typed tables. Business modules own the corresponding roots and revisions.

| Table                                   | Root FK column          | Revision FK column               |
| --------------------------------------- | ----------------------- | -------------------------------- |
| `company_profile_publication_events`    | `company_profile_id`    | `company_profile_revision_id`    |
| `department_publication_events`         | `department_id`         | `department_revision_id`         |
| `service_publication_events`            | `service_id`            | `service_revision_id`            |
| `contact_channel_publication_events`    | `contact_channel_id`    | `contact_channel_revision_id`    |
| `department_catalog_publication_events` | `department_catalog_id` | `department_catalog_revision_id` |
| `service_catalog_publication_events`    | `service_catalog_id`    | `service_catalog_revision_id`    |
| `contact_catalog_publication_events`    | `contact_catalog_id`    | `contact_catalog_revision_id`    |

#### Common columns (every typed publication-event table)

| Column                    | Type        | Null        | Notes                                                         |
| ------------------------- | ----------- | ----------- | ------------------------------------------------------------- |
| `id`                      | uuid        | NOT NULL PK |                                                               |
| `<root_id>`               | uuid        | NOT NULL    | Typed root FK column as in table map                          |
| `<revision_id>`           | uuid        | NOT NULL    | Typed revision FK column as in table map                      |
| `actor_kind`              | varchar(32) | NOT NULL    | CHECK IN (`Human`,`SystemBaseline`)                           |
| `entra_tenant_id`         | uuid        | NULL        | Human only                                                    |
| `actor_object_id`         | uuid        | NULL        | Human only                                                    |
| `system_actor_code`       | varchar(64) | NULL        | SystemBaseline only                                           |
| `baseline_id`             | varchar(64) | NULL        | SystemBaseline only                                           |
| `baseline_payload_sha256` | varchar(64) | NULL        | SystemBaseline only; CHECK `~ '^[0-9a-f]{64}$'` when non-null |
| `correlation_id`          | uuid        | NOT NULL    | Always required                                               |
| `published_at`            | timestamptz | NOT NULL    | Publish or migration timestamp                                |

Public APIs never expose these tables. **Do not invent a fake Entra UUID** for Migration B.

#### Event → revision integrity

For each typed event table:

1. Matching revision table already has `UNIQUE (<root_id>, id)`.
2. Event composite FK:

   `FOREIGN KEY (<root_id>, <revision_id>) REFERENCES <revisions>(<root_id>, id)`
   `ON DELETE RESTRICT` / `NO ACTION`

3. Event alternate unique key:

   `UNIQUE (<root_id>, <revision_id>, id)`

This proves the root exists, the revision exists, the revision belongs to that exact root, and the event type matches the table’s aggregate.

#### Root → event integrity

For each root:

`FOREIGN KEY (id, published_revision_id, published_event_id)`
→ typed events `(<root_id>, <revision_id>, id)`
`ON DELETE RESTRICT` / `NO ACTION`

It is impossible to establish a published pointer without a matching typed publication event. No deferred polymorphic trigger is used for pointer existence.

Publishing order:

1. Revision already exists.
2. Insert typed publication event.
3. Update root’s `published_revision_id` + `published_event_id` in the same transaction.

#### Actor CHECK (exact; reject every mixed/incomplete representation)

Human:

```text
actor_kind = 'Human'
AND entra_tenant_id IS NOT NULL
AND actor_object_id IS NOT NULL
AND system_actor_code IS NULL
AND baseline_id IS NULL
AND baseline_payload_sha256 IS NULL
AND correlation_id IS NOT NULL
```

SystemBaseline:

```text
actor_kind = 'SystemBaseline'
AND entra_tenant_id IS NULL
AND actor_object_id IS NULL
AND system_actor_code = 'wp14-baseline-migration'
AND baseline_id IS NOT NULL
AND baseline_payload_sha256 IS NOT NULL
AND baseline_payload_sha256 ~ '^[0-9a-f]{64}$'
AND correlation_id IS NOT NULL
```

**SHA-256 format CHECK (every typed event table and baseline-application checksum):**

```text
baseline_payload_sha256 IS NULL
OR baseline_payload_sha256 ~ '^[0-9a-f]{64}$'
```

Together with the actor CHECK:

- Human → checksum **must** be null;
- SystemBaseline → checksum **must** be non-null and match exactly `^[0-9a-f]{64}$` (64 lowercase hex digits only).

Reject shorter/longer values, uppercase hex, non-hex characters, leading/trailing whitespace, blank-padded values, and empty strings. Do **not** use `char(64)` (padding would break exact-length hex).

#### Baseline uniqueness

For each typed event table, partial unique index:

```text
UNIQUE (<root_id>, baseline_id) WHERE actor_kind = 'SystemBaseline'
```

Prevents more than one baseline publication event for the same root/baseline.

#### Immutability and orphan prevention

One shared PostgreSQL function, owned by the migration/DB owner:

```sql
CREATE FUNCTION asq_forbid_mutation_of_immutable_history()
RETURNS trigger
LANGUAGE plpgsql
AS $$
BEGIN
  RAISE EXCEPTION
    'ASQ immutable history: % on %.% is forbidden',
    TG_OP, TG_TABLE_SCHEMA, TG_TABLE_NAME
    USING ERRCODE = 'ASQ01';
END;
$$;
```

**Error contract:**

- `ASQ01` is the exact five-character application-defined PostgreSQL SQLSTATE.
- Mutation attempts against immutable revisions, typed publication events, or immutable catalog/child history **must** return that exact code.
- Application code must classify the failure through the PostgreSQL exception’s **SQLSTATE** property only — **not** through message matching.
- The immutable-history trigger must normatively use `RAISE EXCEPTION ... USING ERRCODE = 'ASQ01';`.

Attach as `BEFORE UPDATE OR DELETE` `FOR EACH ROW` on:

- every typed publication-event table listed above;
- every immutable revision table (`*_revisions`);
- immutable catalog entry history (`department_catalog_entries`, `service_catalog_entries`, `contact_catalog_entries`) and Home/value/feature child revision tables.

Also enforce:

- application runtime roles: `INSERT`/`SELECT` only where appropriate on events/revisions; **no** `UPDATE`/`DELETE` grants;
- FK delete behavior `RESTRICT` / `NO ACTION`;
- stable roots are **archived**, not physically deleted;
- historical events and revisions cannot be orphaned under normal operation;
- migration/DB-owner emergency operations are controlled break-glass only, not normal application behavior.

### Text field policy

No unbounded `text` columns in the WP14 revision schema. Every new long-form field uses `varchar(n)` with a locked `n`. Existing repository limits are reused where entities already define them (`name` 160, `tagline` 500, contact `label` 100, `value` 255, `url` 2048, **service `slug` varchar(100)**).

---

## 1. Company profile / Home

### `company_profile` (root — existing table extended)

| Column                                                                                      | Type     | Null                   | Max / check                                                                                                    | API |
| ------------------------------------------------------------------------------------------- | -------- | ---------------------- | -------------------------------------------------------------------------------------------------------------- | --- |
| `id`                                                                                        | uuid PK  | NOT NULL               | Fixed seed UUID                                                                                                | No  |
| `active_draft_revision_id`                                                                  | uuid     | NULL                   | Composite FK `(id, active_draft_revision_id)` → `company_profile_revisions(company_profile_id, id)` RESTRICT   | No  |
| `published_revision_id`                                                                     | uuid     | NULL                   | Paired with `published_event_id`                                                                               | No  |
| `published_event_id`                                                                        | uuid     | NULL                   | Triple FK → `company_profile_publication_events(company_profile_id, company_profile_revision_id, id)` RESTRICT | No  |
| `is_archived`                                                                               | boolean  | NOT NULL DEFAULT false |                                                                                                                | No  |
| `row_version`                                                                               | bigint   | NOT NULL DEFAULT 0     |                                                                                                                | No  |
| Legacy columns (`name`, `tagline`, …, `mission`, `values_json`, `is_published`, timestamps) | existing |                        | Transitional until Migration B; public reads use published revision after cutover                              | —   |

### `company_profile_revisions`

| Column                 | Type           | Null     | Max                                | API (via site DTO) |
| ---------------------- | -------------- | -------- | ---------------------------------- | ------------------ |
| `id`                   | uuid PK        | NOT NULL |                                    | No                 |
| `company_profile_id`   | uuid           | NOT NULL | FK → `company_profile.id` RESTRICT | No                 |
| `schema_version`       | int            | NOT NULL | >= 1                               | No                 |
| `content_checksum`     | varchar(128)   | NOT NULL |                                    | No                 |
| `name`                 | varchar(160)   | NOT NULL | nonempty when published            | Yes `name`         |
| `tagline`              | varchar(500)   | NOT NULL |                                    | Yes                |
| `definition`           | varchar(8000)  | NOT NULL | app max 8000 chars                 | Yes                |
| `story`                | varchar(16000) | NOT NULL | app max 16000                      | Yes                |
| `vision`               | varchar(8000)  | NULL     | app max 8000                       | Yes                |
| `home_hero_headline`   | varchar(500)   | NULL     |                                    | Yes                |
| `home_hero_body`       | varchar(4000)  | NULL     |                                    | Yes                |
| `created_at`           | timestamptz    | NOT NULL |                                    | No                 |
| `created_by_tenant_id` | uuid           | NULL     | Required after baseline for Human  | No                 |
| `created_by_object_id` | uuid           | NULL     | Required after baseline for Human  | No                 |

UNIQUE (`company_profile_id`, `id`)

**Publication completeness (company):** published revision requires nonempty `name`, `tagline`, `definition`, `story`; exactly one Home block of each kind `Mission`, `Ecosystem`, `GivingBack`, `CallToAction`; CallToAction title/body match locked baseline strings when publishing the WP14 baseline revision.

### `home_content_block_revisions`

| Column                        | Type          | Null     | Constraints                                                  | API        |
| ----------------------------- | ------------- | -------- | ------------------------------------------------------------ | ---------- |
| `id`                          | uuid PK       | NOT NULL |                                                              | No         |
| `company_profile_revision_id` | uuid FK       | NOT NULL | RESTRICT                                                     | No         |
| `block_kind`                  | varchar(40)   | NOT NULL | CHECK IN (`Mission`,`Ecosystem`,`GivingBack`,`CallToAction`) | Yes `kind` |
| `title`                       | varchar(500)  | NOT NULL | nonempty                                                     | Yes        |
| `description`                 | varchar(8000) | NOT NULL | app max 8000                                                 | Yes        |
| `display_order`               | integer       | NOT NULL | CHECK `>= 0 AND < 1000000`                                   | Yes        |

UNIQUE (`company_profile_revision_id`, `display_order`)
UNIQUE (`company_profile_revision_id`, `block_kind`)

### `company_value_revisions`

| Column                        | Type          | Null     | Constraints                | API |
| ----------------------------- | ------------- | -------- | -------------------------- | --- |
| `id`                          | uuid PK       | NOT NULL |                            | No  |
| `company_profile_revision_id` | uuid FK       | NOT NULL | RESTRICT                   | No  |
| `title`                       | varchar(160)  | NOT NULL | nonempty                   | Yes |
| `description`                 | varchar(4000) | NOT NULL | app max 4000               | Yes |
| `display_order`               | integer       | NOT NULL | CHECK `>= 0 AND < 1000000` | Yes |

UNIQUE (`company_profile_revision_id`, `display_order`)

---

## 2. Departments

### `departments` (root — existing extended)

| Column                                                                           | Type         | Null                            | Constraints                                                                                        | API                  |
| -------------------------------------------------------------------------------- | ------------ | ------------------------------- | -------------------------------------------------------------------------------------------------- | -------------------- |
| `id`                                                                             | uuid PK      | NOT NULL                        | Fixed seed UUIDs                                                                                   | No                   |
| `slug`                                                                           | varchar(100) | NOT NULL                        | Unique; kebab-case CHECK (existing); locked `it-solutions`/`marketing`/`event-coordination`        | Yes `slug`           |
| `public_route_key`                                                               | varchar(100) | NULL→NOT NULL after Migration B | CHECK IN (`it`,`marketing`,`event-planning`); UNIQUE; **stable non-editable identity**             | Yes `publicRouteKey` |
| `active_draft_revision_id`                                                       | uuid         | NULL                            | Composite FK `(id, active_draft_revision_id)` → `department_revisions(department_id, id)` RESTRICT | No                   |
| `published_revision_id`                                                          | uuid         | NULL                            | Paired with `published_event_id`                                                                   | No                   |
| `published_event_id`                                                             | uuid         | NULL                            | Triple FK → `department_publication_events(department_id, department_revision_id, id)` RESTRICT    | No                   |
| `is_archived`                                                                    | boolean      | NOT NULL DEFAULT false          |                                                                                                    | No                   |
| `row_version`                                                                    | bigint       | NOT NULL DEFAULT 0              |                                                                                                    | No                   |
| Legacy `name`,`summary`,`description`,`display_order`,`is_published`, timestamps | existing     |                                 | Transitional                                                                                       | —                    |

`public_route_key` is **not** part of editable revision payload.

### `department_revisions`

| Column                 | Type           | Null                  | Max                      | API |
| ---------------------- | -------------- | --------------------- | ------------------------ | --- |
| `id`                   | uuid PK        | NOT NULL              |                          | No  |
| `department_id`        | uuid           | NOT NULL              | FK RESTRICT              | No  |
| `schema_version`       | int            | NOT NULL              | >= 1                     | No  |
| `content_checksum`     | varchar(128)   | NOT NULL              |                          | No  |
| `name`                 | varchar(160)   | NOT NULL              | nonempty when published  | Yes |
| `summary`              | varchar(2000)  | NOT NULL              |                          | Yes |
| `description`          | varchar(16000) | NOT NULL              | app max 16000            | Yes |
| `tagline`              | varchar(500)   | NOT NULL              |                          | Yes |
| `short_description`    | varchar(4000)  | NULL                  |                          | Yes |
| `listing_title`        | varchar(500)   | NULL                  |                          | Yes |
| `listing_body`         | varchar(8000)  | NULL                  |                          | Yes |
| `leadership_paragraph` | varchar(4000)  | NULL→NOT NULL after B | exact approved paragraph | Yes |
| header fields          | as shared      |                       |                          | No  |

UNIQUE (`department_id`, `id`)

**Publication completeness:** nonempty `name`, `summary`, `description`, `tagline`, `leadership_paragraph`; `public_route_key` set on root.

**Do not add:** statistics, identity, biography, portrait.

### `department_feature_revisions`

| Column                   | Type          | Null     | Constraints                                                                          | API |
| ------------------------ | ------------- | -------- | ------------------------------------------------------------------------------------ | --- |
| `id`                     | uuid PK       | NOT NULL |                                                                                      | No  |
| `department_revision_id` | uuid FK       | NOT NULL | RESTRICT                                                                             | No  |
| `title`                  | varchar(160)  | NOT NULL | nonempty                                                                             | Yes |
| `description`            | varchar(4000) | NULL     | `NULL` **or** `description ~ '[^[:space:]]'` (at least one non-whitespace character) | Yes |
| `display_order`          | integer       | NOT NULL | CHECK `>= 0 AND < 1000000`                                                           | Yes |

UNIQUE (`department_revision_id`, `display_order`)

**Owner clarification (2026-08-28):** Feature descriptions are optional because the approved redesigned baseline has titles only. Migration B stores SQL `NULL` for every baseline feature description — never duplicated titles, empty strings, or invented prose. A non-null description requires separately approved content and a new immutable feature revision. Public DTO type is `string | null`. Clients must not synthesize descriptions from titles. Absence of a description must not suppress an otherwise valid feature.

---

## 3. Department catalog (public list order)

Concrete catalog pattern for **IT → Marketing → Events**.

### `department_catalogs` (PostgreSQL-enforced singleton root)

| Column                     | Type     | Null                   | Constraints                                                                                                         |
| -------------------------- | -------- | ---------------------- | ------------------------------------------------------------------------------------------------------------------- |
| `id`                       | uuid PK  | NOT NULL               | Fixed manifest UUID `44444444-4444-4444-4444-444444444401`                                                          |
| `singleton_key`            | smallint | NOT NULL DEFAULT 1     | `CHECK (singleton_key = 1)`; `UNIQUE (singleton_key)` — **database-enforced singleton**; not application convention |
| `active_draft_revision_id` | uuid     | NULL                   | Composite FK `(id, active_draft_revision_id)` → `department_catalog_revisions(department_catalog_id, id)` RESTRICT  |
| `published_revision_id`    | uuid     | NULL                   | Paired with `published_event_id`                                                                                    |
| `published_event_id`       | uuid     | NULL                   | Triple FK → `department_catalog_publication_events(department_catalog_id, department_catalog_revision_id, id)`      |
| `row_version`              | bigint   | NOT NULL DEFAULT 0     |                                                                                                                     |
| `is_archived`              | boolean  | NOT NULL DEFAULT false |                                                                                                                     |

PostgreSQL permits at most one `department_catalogs` row. The WP14 baseline row uses `singleton_key = 1`. The public read path resolves the single published department catalog unambiguously. Do **not** rely only on application row-count checks, a documented UUID, or API filtering.

### `department_catalog_revisions`

| Column                  | Type         | Null              |
| ----------------------- | ------------ | ----------------- |
| `id`                    | uuid PK      | NOT NULL          |
| `department_catalog_id` | uuid         | NOT NULL RESTRICT |
| `schema_version`        | int          | NOT NULL          |
| `content_checksum`      | varchar(128) | NOT NULL          |
| created_*               | as shared    |                   |

UNIQUE (`department_catalog_id`, `id`)

### `department_catalog_entries`

| Column                           | Type    | Null              | Constraints                |
| -------------------------------- | ------- | ----------------- | -------------------------- |
| `id`                             | uuid PK | NOT NULL          |                            |
| `department_catalog_revision_id` | uuid FK | NOT NULL RESTRICT |                            |
| `department_id`                  | uuid FK | NOT NULL RESTRICT | → `departments.id`         |
| `display_order`                  | integer | NOT NULL          | CHECK `>= 0 AND < 1000000` |

UNIQUE (`department_catalog_revision_id`, `display_order`)
UNIQUE (`department_catalog_revision_id`, `department_id`)

**Publication completeness:** exactly three entries for the three locked departments with orders 0,1,2 = IT, Marketing, Events.

Public `GET /departments` order = published catalog entry order. Catalog publication is atomic (typed publication event + published revision/event pointer pair in one transaction).

---

## 4. Services

### `services` (root — existing extended)

| Column                     | Type         | Null                   | Constraints                                                                                  | API                   |
| -------------------------- | ------------ | ---------------------- | -------------------------------------------------------------------------------------------- | --------------------- |
| `id`                       | uuid PK      | NOT NULL               | Fixed seed UUIDs                                                                             | No                    |
| `department_id`            | uuid FK      | NOT NULL               | Existing; `UNIQUE (id, department_id)` via `ak_services_id_department_id`                    | No (parent via embed) |
| `slug`                     | varchar(100) | NOT NULL               | **Existing DB type — do not widen in Migration A**; per-dept unique (**D-14**)               | Yes                   |
| `active_draft_revision_id` | uuid         | NULL                   | Composite FK `(id, active_draft_revision_id)` → `service_revisions(service_id, id)` RESTRICT | No                    |
| `published_revision_id`    | uuid         | NULL                   | Paired with `published_event_id`                                                             | No                    |
| `published_event_id`       | uuid         | NULL                   | Triple FK → `service_publication_events(service_id, service_revision_id, id)` RESTRICT       | No                    |
| `is_archived`              | boolean      | NOT NULL DEFAULT false |                                                                                              | No                    |
| `row_version`              | bigint       | NOT NULL DEFAULT 0     |                                                                                              | No                    |

No Migration A/B schema change is authorized for `services.slug`. Retain existing uniqueness and Department relationship semantics.

### `service_revisions`

| Column             | Type          | Null     | Max          | API |
| ------------------ | ------------- | -------- | ------------ | --- |
| `id`               | uuid PK       | NOT NULL |              | No  |
| `service_id`       | uuid          | NOT NULL | FK RESTRICT  | No  |
| `schema_version`   | int           | NOT NULL |              | No  |
| `content_checksum` | varchar(128)  | NOT NULL |              | No  |
| `title`            | varchar(200)  | NOT NULL | nonempty     | Yes |
| `description`      | varchar(8000) | NOT NULL | app max 8000 | Yes |
| created_*          | as shared     |          |              | No  |

UNIQUE (`service_id`, `id`)

### `service_catalogs` (exactly one root per department — Migration B creates baseline rows)

| Column                     | Type    | Null                   | Constraints                                                                                                  |
| -------------------------- | ------- | ---------------------- | ------------------------------------------------------------------------------------------------------------ |
| `id`                       | uuid PK | NOT NULL               | Fixed manifest UUID per department (IT / Events / Marketing)                                                 |
| `department_id`            | uuid FK | NOT NULL               | → `departments.id` RESTRICT                                                                                  |
| `active_draft_revision_id` | uuid    | NULL                   | Composite FK `(id, active_draft_revision_id)` → `service_catalog_revisions(service_catalog_id, id)` RESTRICT |
| `published_revision_id`    | uuid    | NULL                   | Paired with `published_event_id`                                                                             |
| `published_event_id`       | uuid    | NULL                   | Triple FK → `service_catalog_publication_events(service_catalog_id, service_catalog_revision_id, id)`        |
| `row_version`              | bigint  | NOT NULL DEFAULT 0     |                                                                                                              |
| `is_archived`              | boolean | NOT NULL DEFAULT false |                                                                                                              |

UNIQUE (`id`, `department_id`)
UNIQUE (`department_id`) — exactly one catalog per Department

### `service_catalog_revisions`

| Column               | Type         | Null     | Constraints                         |
| -------------------- | ------------ | -------- | ----------------------------------- |
| `id`                 | uuid PK      | NOT NULL |                                     |
| `service_catalog_id` | uuid         | NOT NULL |                                     |
| `department_id`      | uuid         | NOT NULL | Copied from catalog root; immutable |
| `schema_version`     | int          | NOT NULL |                                     |
| `content_checksum`   | varchar(128) | NOT NULL |                                     |
| created_*            | as shared    |          |                                     |

UNIQUE (`service_catalog_id`, `id`)
UNIQUE (`id`, `department_id`) — supports entry composite FKs
FK: `FOREIGN KEY (service_catalog_id, department_id) REFERENCES service_catalogs (id, department_id)` `ON DELETE RESTRICT`

### `service_catalog_entries`

| Column                        | Type    | Null     | Constraints                            |
| ----------------------------- | ------- | -------- | -------------------------------------- |
| `id`                          | uuid PK | NOT NULL |                                        |
| `service_catalog_revision_id` | uuid    | NOT NULL |                                        |
| `department_id`               | uuid    | NOT NULL | Same Department as catalog and Service |
| `service_id`                  | uuid    | NOT NULL |                                        |
| `display_order`               | integer | NOT NULL | CHECK `>= 0 AND < 1000000`             |

UNIQUE (`service_catalog_revision_id`, `display_order`)
UNIQUE (`service_catalog_revision_id`, `service_id`)

Required composite FKs (`ON DELETE RESTRICT` / `NO ACTION`):

1. `FOREIGN KEY (service_catalog_revision_id, department_id) REFERENCES service_catalog_revisions (id, department_id)`
2. `FOREIGN KEY (service_id, department_id) REFERENCES services (id, department_id)` via `ak_services_id_department_id`

Therefore the entry’s `department_id` must belong to **both** its catalog revision and its Service. Lying about `department_id` cannot bypass integrity.

**PostgreSQL tests required:**

- an IT catalog cannot contain a Marketing Service;
- forged/copied mismatched `department_id` fails;
- duplicate Service membership fails;
- duplicate `display_order` fails.

**Service publication completeness:** nonempty `title` and `description`; public department detail includes a service only when listed in that department’s published service catalog and the service root has a non-null published revision/event pair and `is_archived = false`.

**Service catalog publication completeness:** every entry references a non-archived service of that catalog’s `department_id`; orders contiguous from 0 for the published set. Atomic catalog publication (typed event + revision/event pointer pair).

Public department detail `services[]` order = published service catalog for that department.

---

## 5. Contact channels and contact catalog

### `contact_channels` (root — Migration B creates baseline rows)

| Column                     | Type        | Null                   | Constraints                                                                                                    | API |
| -------------------------- | ----------- | ---------------------- | -------------------------------------------------------------------------------------------------------------- | --- |
| `id`                       | uuid PK     | NOT NULL               | Fixed manifest UUIDs for baseline Email/Instagram roots                                                        | No  |
| `company_profile_id`       | uuid FK     | NOT NULL               | Existing RESTRICT → legacy company profile                                                                     | No  |
| `canonical_channel_key`    | varchar(32) | NOT NULL               | `UNIQUE`; baseline keys `email`, `instagram` — duplicate canonical key fails at PostgreSQL                     | No  |
| `active_draft_revision_id` | uuid        | NULL                   | Composite FK `(id, active_draft_revision_id)` → `contact_channel_revisions(contact_channel_id, id)` RESTRICT   | No  |
| `published_revision_id`    | uuid        | NULL                   | Paired with `published_event_id`                                                                               | No  |
| `published_event_id`       | uuid        | NULL                   | Triple FK → `contact_channel_publication_events(contact_channel_id, contact_channel_revision_id, id)` RESTRICT | No  |
| `is_archived`              | boolean     | NOT NULL DEFAULT false |                                                                                                                | No  |
| `row_version`              | bigint      | NOT NULL DEFAULT 0     |                                                                                                                | No  |

Table is **empty after Migration A**. Migration B inserts exactly two baseline roots (`email`, `instagram`) with manifest UUIDs before any contact-channel revision. This is initial creation of new D-20 aggregate roots — **not** reconstruction of missing legacy company/department/service rows.

Legacy `channel_type`,`label`,`value`,`url`,`display_order`,`is_published` transitional until revision cutover. After cutover, legacy `display_order` is **not** authoritative.

### `contact_channel_revisions`

| Column               | Type          | Null              | Constraints                                               | API               |
| -------------------- | ------------- | ----------------- | --------------------------------------------------------- | ----------------- |
| `id`                 | uuid PK       | NOT NULL          |                                                           | No                |
| `contact_channel_id` | uuid          | NOT NULL RESTRICT |                                                           | No                |
| `schema_version`     | int           | NOT NULL          |                                                           | No                |
| `content_checksum`   | varchar(128)  | NOT NULL          |                                                           | No                |
| `channel_type`       | varchar(50)   | NOT NULL          | CHECK IN (`email`,`phone`,`social`,`address`)             | Yes `channelType` |
| `label`              | varchar(100)  | NOT NULL          |                                                           | Yes               |
| `value`              | varchar(255)  | NOT NULL          |                                                           | Yes               |
| `url`                | varchar(2048) | NULL              | scheme rules as existing `ck_contact_channels_url_scheme` | Yes               |
| created_*            | as shared     |                   |                                                           | No                |

UNIQUE (`contact_channel_id`, `id`)

**No authoritative `display_order` on contact channel revisions.** Public ordering is owned solely by the contact catalog.

**Contact channel publication completeness:** nonempty `label`/`value`; `channel_type` allowlisted; URL scheme valid when `url` is non-null. Baseline WP14 published channels are only email + Instagram social as locked below.

### `contact_catalogs` (site-scoped root — Migration B creates baseline row)

| Column                     | Type    | Null                   | Constraints                                                                                                  |
| -------------------------- | ------- | ---------------------- | ------------------------------------------------------------------------------------------------------------ |
| `id`                       | uuid PK | NOT NULL               | Fixed manifest UUID `44444444-4444-4444-4444-444444444421`                                                   |
| `company_profile_id`       | uuid FK | NOT NULL UNIQUE        | → `company_profile.id` RESTRICT — at most one contact catalog per company profile                            |
| `active_draft_revision_id` | uuid    | NULL                   | Composite FK `(id, active_draft_revision_id)` → `contact_catalog_revisions(contact_catalog_id, id)` RESTRICT |
| `published_revision_id`    | uuid    | NULL                   | Paired with `published_event_id`                                                                             |
| `published_event_id`       | uuid    | NULL                   | Triple FK → `contact_catalog_publication_events(contact_catalog_id, contact_catalog_revision_id, id)`        |
| `row_version`              | bigint  | NOT NULL DEFAULT 0     |                                                                                                              |
| `is_archived`              | boolean | NOT NULL DEFAULT false |                                                                                                              |

| Column               | Type         | Null              |
| -------------------- | ------------ | ----------------- |
| `id`                 | uuid PK      | NOT NULL          |
| `contact_catalog_id` | uuid         | NOT NULL RESTRICT |
| `schema_version`     | int          | NOT NULL          |
| `content_checksum`   | varchar(128) | NOT NULL          |
| created_*            | as shared    |                   |

UNIQUE (`contact_catalog_id`, `id`)

### `contact_catalog_entries`

| Column                        | Type    | Null     | Constraints                               |
| ----------------------------- | ------- | -------- | ----------------------------------------- |
| `id`                          | uuid PK | NOT NULL |                                           |
| `contact_catalog_revision_id` | uuid FK | NOT NULL | RESTRICT → `contact_catalog_revisions.id` |
| `contact_channel_id`          | uuid FK | NOT NULL | RESTRICT → `contact_channels.id`          |
| `display_order`               | integer | NOT NULL | CHECK `>= 0 AND < 1000000`                |

UNIQUE (`contact_catalog_revision_id`, `display_order`)
UNIQUE (`contact_catalog_revision_id`, `contact_channel_id`)

**Do not** invent a joined-table / partial unique index across `contact_channels` + revision `display_order`. That pattern is rejected.

Public contact order = published contact catalog entry order. Catalog publication is atomic (typed publication event + published revision/event pointer pair).

**Tests required:** duplicate order fails; duplicate membership fails; cross-root catalog pointers fail at PostgreSQL; catalog entry cannot reference an unpublished/archived channel for baseline completeness.

WP14 baseline published catalog entries **only**:

| channel (value / url)                                  | Notes                                       |
| ------------------------------------------------------ | ------------------------------------------- |
| `contact@a-square.org` / `mailto:contact@a-square.org` | `channel_type = email`                      |
| Instagram `https://www.instagram.com/asquare.jo/`      | `channel_type = social`, value `asquare.jo` |

Never baseline location/`address` or LinkedIn.

---

## 6. Baseline applications

### `content_baseline_applications`

Records that Migration B applied the approved baseline. This is **executor / migration metadata**, not publication identity (publication identity is the typed `*_publication_events` rows with `actor_kind = SystemBaseline`).

| Column                     | Type        | Null            | Notes                                                     |
| -------------------------- | ----------- | --------------- | --------------------------------------------------------- |
| `id`                       | uuid PK     | NOT NULL        |                                                           |
| `baseline_id`              | varchar(64) | NOT NULL UNIQUE | `wp14-approved-v1`                                        |
| `content_checksum`         | varchar(64) | NOT NULL        | Full baseline payload SHA-256; CHECK `~ '^[0-9a-f]{64}$'` |
| `applied_at`               | timestamptz | NOT NULL        | Migration commit time                                     |
| `system_actor_code`        | varchar(64) | NOT NULL        | Fixed `wp14-baseline-migration`                           |
| `migration_correlation_id` | uuid        | NOT NULL        | Same correlation as baseline publication events           |

No `applied_by varchar(256)`. No fake Entra UUID.

Before inserting this marker, Migration B verifies for every target root/catalog:

- non-null published revision/event pair;
- referenced event is `SystemBaseline`;
- event `baseline_id` / `baseline_payload_sha256` match the migration baseline;
- exactly one matching baseline event exists per target root;
- no extra `SystemBaseline` event exists for the baseline target set.

Failure aborts the transaction.

---

## 7. Content Governance / Audit module

Owns append-only **typed** publication-event tables and authorization audit. Does **not** own business payloads. **No** polymorphic `content_publication_events` table.

### Typed publication-event tables

Listed under Shared patterns (`company_profile_publication_events`, `department_publication_events`, `service_publication_events`, `contact_channel_publication_events`, `department_catalog_publication_events`, `service_catalog_publication_events`, `contact_catalog_publication_events`). Append-only; immutability trigger attached; PostgreSQL composite FKs enforce root/revision pairing.

### `content_authorization_audit_events`

| Column            | Type         | Null     | Constraints / notes                           | API |
| ----------------- | ------------ | -------- | --------------------------------------------- | --- |
| `id`              | uuid PK      | NOT NULL |                                               | No  |
| `occurred_at`     | timestamptz  | NOT NULL |                                               | No  |
| `actor_tenant_id` | uuid         | NOT NULL | Entra tenant                                  | No  |
| `actor_object_id` | uuid         | NOT NULL | Entra object                                  | No  |
| `action`          | varchar(80)  | NOT NULL | e.g. `Save`, `Publish`, `Restore`, `Archive`  | No  |
| `subject_kind`    | varchar(80)  | NOT NULL | Business subject label (not a publication FK) | No  |
| `subject_id`      | uuid         | NOT NULL |                                               | No  |
| `revision_id`     | uuid         | NULL     | When action targets a revision                | No  |
| `result`          | varchar(40)  | NOT NULL | `Succeeded` / `Rejected` / `Failed`           | No  |
| `correlation_id`  | uuid         | NULL     |                                               | No  |
| `detail_checksum` | varchar(128) | NULL     | Optional hash of non-PII detail payload       | No  |

Append-only. No FK cascade deletes. This table is **not** used for published-pointer integrity. Later human publication always uses Entra identity on the typed publication-event tables (`actor_kind = Human`).

### `entra_role_assignment_audit_events`

| Column                | Type          | Null     | Constraints / notes        | API |
| --------------------- | ------------- | -------- | -------------------------- | --- |
| `id`                  | uuid PK       | NOT NULL | Surrogate                  | No  |
| `tenant_id`           | uuid          | NOT NULL | Entra tenant               | No  |
| `entra_event_id`      | varchar(128)  | NOT NULL | Audit event ID             | No  |
| `event_timestamp`     | timestamptz   | NOT NULL | From AuditLog              | No  |
| `actor_object_id`     | uuid          | NULL     |                            | No  |
| `actor_object_type`   | varchar(80)   | NULL     |                            | No  |
| `target_object_id`    | uuid          | NULL     |                            | No  |
| `target_object_type`  | varchar(80)   | NULL     |                            | No  |
| `group_or_role_id`    | uuid          | NULL     | Group/role object ID       | No  |
| `operation`           | varchar(80)   | NOT NULL |                            | No  |
| `old_membership_json` | varchar(4000) | NULL     | App max 4000; omit secrets | No  |
| `new_membership_json` | varchar(4000) | NULL     | App max 4000               | No  |
| `result_status`       | varchar(80)   | NULL     |                            | No  |
| `correlation_id`      | varchar(128)  | NULL     |                            | No  |
| `raw_event_checksum`  | varchar(128)  | NOT NULL |                            | No  |
| `ingested_at`         | timestamptz   | NOT NULL | Ingestion timestamp        | No  |

UNIQUE (`tenant_id`, `entra_event_id`). Append-only.

## Module ownership

| Tables                                                                                               | Module                     |
| ---------------------------------------------------------------------------------------------------- | -------------------------- |
| company profile/revisions/blocks/values, contact channels/revisions, contact catalog*, baseline apps | CompanyContent             |
| departments/revisions/features, department catalogs*, services/revisions, service catalogs*          | Departments                |
| Careers tables (existing public-read)                                                                | Careers — **no WP14 CMS**  |
| typed `*_publication_events` + authorization + Entra assignment audit                                | Content Governance / Audit |

## Public serialization

CamelCase DTOs from **published** revisions only. Contact channel list order comes from the published **contact catalog**. Omit root pointers (`published_revision_id`, `published_event_id`), revision IDs, Entra IDs, checksums, publication/audit tables.

## Required PostgreSQL test contract

Documented implementation tests must prove:

### Seven-root baseline creation (Migration B)

- fresh Migration A state contains **none** of the seven new roots;
- Migration B creates **exactly seven** new roots;
- each canonical UUID and key matches the locked WP14 baseline manifest;
- contact channels are exactly **Email** (`canonical_channel_key = email`) and **Instagram** (`canonical_channel_key = instagram`);
- three service catalogs reference the correct three legacy department UUIDs (IT, Events, Marketing);
- department-catalog root uses `singleton_key = 1`; contact-catalog root references the legacy company-profile UUID;
- duplicate `canonical_channel_key` fails;
- duplicate service catalog for a department fails;
- a pre-existing unexpected new-root row causes pre-mutation abort;
- missing or mismatched legacy rows still cause pre-mutation abort;
- an induced failure after root creation rolls back all seven roots and all later baseline data;
- successful application cannot create a second baseline/root set.

### Department-catalog singleton enforcement

- first department-catalog root with `singleton_key = 1` succeeds;
- a second root fails the `UNIQUE (singleton_key)` constraint;
- any `singleton_key` value other than `1` fails the `CHECK`;
- baseline migration creates exactly one department catalog;
- failed duplicate insertion cannot alter the published catalog or its history.

### Publication / pointer integrity

- pointer without event fails;
- pointer with event from another root fails;
- pointer with mismatched revision fails;
- event referencing another root’s revision fails;
- deleting a referenced revision fails (RESTRICT);
- duplicate `SystemBaseline` event for root/baseline fails;
- null baseline `correlation_id` fails;
- mixed Human/SystemBaseline identity fields fail;
- failed event insertion rolls back baseline pointers and marker;
- normal Human publication succeeds with valid Entra identity;
- Migration B creates exactly one baseline event for every published target.

### Immutable-history SQLSTATE `ASQ01`

Assert via the PostgreSQL exception **SQLSTATE** property (not message text):

- update immutable revision → `ASQ01`;
- delete immutable revision → `ASQ01`;
- update publication event → `ASQ01`;
- delete publication event → `ASQ01`;
- update/delete immutable catalog history → `ASQ01`.

### Enforced lowercase SHA-256 (`varchar(64)` + CHECK)

- valid 64-character lowercase checksum succeeds;
- 63-character checksum fails;
- 65-character checksum fails;
- uppercase checksum fails;
- non-hex checksum fails;
- leading/trailing whitespace fails;
- null `SystemBaseline` checksum fails;
- non-null Human baseline checksum fails.
