---
title: "Data Model"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API only"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# Data Model

PostgreSQL conventions, logical ERD, table dictionary, lifecycle rules, constraints, and essential indexes.

> **Scope:** Website-owned public ASP.NET Core data model consumed by the separate Internal API. Implemented tables include the public-read baseline, Service slugs (**D-14**), Submissions foundation persistence via `AddSubmissionFoundation` (**D-12**), and additive workflow/audit fields. **WP13** persists accepted Career Applications and Service Requests into those tables; `ServiceId` remains nullable for department-scoped requests. The protected Website inbox/workflow contract and Internal proxy are implemented; scan-result processing, receipt/email workers, and live provider evidence remain gated. Phone, budget range, and assignment are omitted/unreachable at launch (**D-17**, **D-18**). Normative submission field rules and shared scalar normalization: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) (§3 and field tables).

## 8. Data Architecture & ERD

### 8.1 Data conventions

- UUID primary keys; opaque IDs are never used as public confirmation codes.

- UTC timestamptz for instants; date only where time is not meaningful.

- Lowercase kebab-case unique slugs for public department and opportunity routes; Service slugs are implemented per Department (**D-14**).

- Unique reference codes and idempotency keys **per submission aggregate table** (`career_applications` and `service_requests` each enforce their own unique indexes). The foundation does not provide a cross-type global registry; future internal lookup must include submission type (or query the correct aggregate table).

- Restrict deletion of referenced departments, services, opportunities, and accepted submissions; unpublish/archive instead.

- Public pages are UI compositions, not tables. English content is stored directly; there are no translation tables.

- PostgreSQL stores submission metadata only; private Azure Blob storage stores file bytes in `submission-quarantine` / `submission-clean` (**D-16** topology locked; Blob versioning disabled; snapshots prohibited; 7-day soft delete; account **target but not yet implemented**).

### 8.2 Logical entity-relationship diagram

```mermaid
erDiagram
    COMPANY_PROFILE ||--o{ CONTACT_CHANNEL : publishes
    DEPARTMENT ||--o{ SERVICE : owns
    DEPARTMENT ||--o{ PORTFOLIO_ITEM : owns
    PORTFOLIO_ITEM ||--o{ PORTFOLIO_MEDIA : contains
    DEPARTMENT ||--o{ CAREER_OPPORTUNITY : owns
    CAREER_OPPORTUNITY ||--o{ OPPORTUNITY_SKILL : requires
    CAREER_OPPORTUNITY ||--o{ CAREER_APPLICATION : receives
    CAREER_APPLICATION ||--|| CV_FILE : includes
    CAREER_APPLICATION ||--o{ CAREER_APPLICATION_STATUS_HISTORY : records
    DEPARTMENT ||--o{ SERVICE_REQUEST : selected_by
    SERVICE o|--o{ SERVICE_REQUEST : selected_by
    SERVICE_REQUEST ||--o{ SERVICE_REQUEST_ATTACHMENT : includes
    SERVICE_REQUEST ||--o{ SERVICE_REQUEST_STATUS_HISTORY : records
```

`NOTIFICATION_OUTBOX` is an infrastructure table owned by the Submissions module. It associates logically with `SERVICE_REQUEST` or `CAREER_APPLICATION` through `aggregate_type` and `aggregate_id`; there is deliberately no cross-aggregate foreign key. Outbox worker processing remains unimplemented.

### 8.3 Relationship and lifecycle rules

| **Relationship**                                       | **Cardinality**                 | **Rule**                                                                                        |
| ------------------------------------------------------ | ------------------------------- | ----------------------------------------------------------------------------------------------- |
| company_profile → contact_channels                     | 1 to many                       | Only published channels of a published profile are public; FK uses restrictive/NO ACTION delete |
| department → services/portfolio/opportunities          | 1 to many                       | Parent unpublish hides every child from public queries                                          |
| portfolio_item → portfolio_media                       | 1 to many                       | Ordered media; controlled cascade on intentional item deletion                                  |
| department/service → service_request                   | required dept; optional service | Department required; service optional; composite FK enforces pairing when service present       |
| opportunity → application                              | 1 to many                       | Opportunity cannot be deleted after applications; closing blocks new rows                       |
| application → cv_file                                  | exactly 1 to 1                  | Unique FK plus application service transaction                                                  |
| service_request → attachments                          | 0 to 5                          | Per approved attachment limits                                                                  |
| career_application → career_application_status_history | 1 to many                       | Concrete FK; append-only; no silent history-destroying cascade                                  |
| service_request → service_request_status_history       | 1 to many                       | Concrete FK; append-only; no silent history-destroying cascade                                  |
| submission → outbox                                    | logical 1 to many               | Polymorphic aggregate reference; created in the same transaction where required                 |

### 8.4 Table dictionary

> **WP14C additive design (D-20), implemented in WP14D.** Singular append-only revision lifecycle with **aggregate-scoped composite revision pointers**, **typed** `*_publication_events` tables and paired `published_event_id`, typed catalogs (department / service / contact), `SystemBaseline` publication events for Migration B, **seven new stable roots** inserted in Migration B (manifest UUIDs — not random), **`department_catalogs.singleton_key` PostgreSQL singleton**, and exact tables are in [`docs/redesigned-content-source-of-truth/DATA_MODEL_PROPOSAL.md`](../redesigned-content-source-of-truth/DATA_MODEL_PROPOSAL.md). Service `slug` remains existing `varchar(100)` (no widen). Contact public order is owned by the contact catalog only. Careers CMS is outside initial WP14. Do not seed location/LinkedIn/statistics/placeholder careers. Mission Home block is authoritative; legacy `mission` is transitional. Tables below describe the **pre-WP14D** physical public-read model; the authoritative current schema is the EF migration history ending in `AddContentSourceOfTruthFoundation` + `ApplyRedesignedContentBaseline`.

#### company_profile

Physical table name: `company_profile`.

| **Field**    | **PostgreSQL type** | **Nullability**       | **Purpose / rule**                              |
| ------------ | ------------------- | --------------------- | ----------------------------------------------- |
| id           | uuid                | not null, primary key | Internal identifier                             |
| name         | varchar(160)        | not null              | Published company name                          |
| tagline      | varchar(500)        | not null              | Primary value proposition                       |
| definition   | text                | not null              | Concise company explanation                     |
| story        | text                | not null              | Approved company story                          |
| mission      | text                | nullable              | Approved mission                                |
| vision       | text                | nullable              | Approved vision                                 |
| values_json  | jsonb               | nullable              | Ordered approved values; see schema rules below |
| is_published | boolean             | not null              | Public visibility flag                          |
| created_at   | timestamptz         | not null              | UTC audit timestamp                             |
| updated_at   | timestamptz         | not null              | UTC audit timestamp                             |

Do not add slug, display order, soft-delete, frontend presentation fields, or contact data directly onto the profile.

##### Singleton publication invariant

- Zero or more unpublished/draft profiles may exist.
- At most one profile may have `is_published = true`.
- Enforce this physically with a filtered/partial unique index named `ux_company_profile_single_published`.
- The index applies only where `is_published = true`.
- The public query uses zero-or-one semantics for the published profile.
- Do not enforce a fixed public UUID.

##### `values_json` schema

- SQL type is `jsonb`.
- Null is allowed.
- Null and `[]` both represent no public values.
- When non-null, the stored value must be a JSON array.
- Preserve array order because it is the public value order.
- Every array item has exactly `title` and `description`.
- Both item properties are required nonblank strings.
- Items must not store IDs, icons, colors, gradients, ordering numbers, or animation metadata.
- Duplicate titles are not automatically permitted by the public seed; production seed titles are unique.

Physical baseline check:

```text
values_json IS NULL OR jsonb_typeof(values_json) = 'array'
```

Recommended constraint name: `ck_company_profile_values_json_array`.

Full item-shape validation remains a domain/seed validation responsibility because this relational check only proves that the root is an array.

#### contact_channels

Physical table name: `contact_channels`.

| **Field**          | **PostgreSQL type** | **Nullability**       | **Purpose / rule**                        |
| ------------------ | ------------------- | --------------------- | ----------------------------------------- |
| id                 | uuid                | not null, primary key | Identifier                                |
| company_profile_id | uuid                | not null, foreign key | Owning profile                            |
| channel_type       | varchar(50)         | not null              | Lowercase allowlist value; see below      |
| label              | varchar(100)        | not null              | Public label                              |
| value              | varchar(255)        | not null              | Displayed value                           |
| url                | varchar(2048)       | nullable              | Approved HTTPS/mail/tel link when present |
| is_published       | boolean             | not null              | Visibility                                |
| display_order      | integer             | not null              | Non-negative ordering                     |

Do not add timestamps to `contact_channels`.
Do not add frontend icons, colors, or component names.

##### Contact-channel type constraint

Stored lowercase allowlist:

- `email`
- `phone`
- `social`
- `address`

Use a database check constraint named `ck_contact_channels_channel_type`.
Do not use a PostgreSQL enum type in this slice.

##### Contact-channel URL constraint

`url` may be null. When present, `ck_contact_channels_url_scheme` enforces the type-aware transport boundary: `email` uses `mailto:`, `phone` uses `tel:`, and `social`/`address` use an absolute lowercase `https://` URL. Whitespace/control-character forms, scheme-relative URLs, and incompatible schemes are rejected. This is scheme validation only; every future controlled content update must separately verify ownership and authenticity before publication.

##### Display-order constraint

Require:

```text
display_order >= 0
```

Recommended constraint name: `ck_contact_channels_display_order_nonnegative`.

##### Foreign key and deletion

- `contact_channels.company_profile_id` references `company_profile.id`.
- Use restrictive / NO ACTION deletion.
- Deleting a profile requires channels to be removed deliberately first.
- Normal content lifecycle uses publishing/unpublishing rather than destructive deletion.
- Do not use cascade delete.

##### Contact-channel index

Create a composite index named `ix_contact_channels_profile_public_order` in this exact column order:

1. `company_profile_id`
2. `is_published`
3. `display_order`

Public deterministic ordering continues after the indexed keys with:

1. `channel_type`
2. `label`
3. Internal channel ID

Do not make `display_order` unique; ties are permitted and resolved deterministically.

##### Company Content seed boundary

- Exactly one deterministic published company profile is initially seeded.
- Canonical name: `A Square`.
- Approved tagline, definition, story, mission, and vision are seeded.
- `values_json` contains exactly six values in this order:
  1. Collaboration
  2. Innovation
  3. Growth
  4. Impact
  5. Community
  6. Integrity
- Community uses the wording `ten percent of our net profits`.
- The ten-percent commitment is owner-approved.
- No contact-channel rows are initially seeded.
- Placeholder email, address, phone, and social links remain frontend-only.
- Later verified contact channels require a separately reviewed data update.

##### Company Content migration boundary

- The next incremental migration creates only `company_profile` and `contact_channels`.
- Prior migrations remain immutable.
- No Portfolio or Careers tables are introduced by this slice.
- No frontend, CORS, package, or unrelated persistence changes are introduced by this slice.
- `CompanyContent` owns entity configurations and model contribution.
- Shared `PublicWebsiteDbContext` and the migration stream remain governed by **D-PERSIST**.
- SharedKernel remains deferred.

#### departments

| **Field**               | **Type / key**  | **Req.** | **Purpose / rule**         |
| ----------------------- | --------------- | -------- | -------------------------- |
| id                      | uuid PK         | Yes      | Identifier                 |
| name                    | varchar(160)    | Yes      | Department name            |
| slug                    | varchar(100) UK | Yes      | Lowercase public route key |
| summary                 | varchar(500)    | Yes      | Card summary               |
| description             | text            | Yes      | Detail content             |
| is_published            | boolean         | Yes      | Visibility                 |
| display_order           | integer         | Yes      | Non-negative order         |
| created_at / updated_at | timestamptz     | Yes      | UTC timestamps             |

`ck_departments_slug_kebab` requires non-empty lowercase kebab-case slugs matching `^[a-z0-9]+(-[a-z0-9]+)*$`; the existing unique index remains authoritative for uniqueness. The current production seed contains exactly `it-solutions`, `event-coordination`, and `marketing`.

#### services

| **Field**               | **Type / key** | **Req.** | **Purpose / rule**                          |
| ----------------------- | -------------- | -------- | ------------------------------------------- |
| id                      | uuid PK        | Yes      | Identifier                                  |
| department_id           | uuid FK        | Yes      | Owning department                           |
| slug                    | varchar(100)   | Yes      | Per-department public identity (kebab-case) |
| title                   | varchar(160)   | Yes      | Service name                                |
| description             | text           | Yes      | Outcome-oriented details                    |
| is_published            | boolean        | Yes      | Visibility; parent must also be published   |
| display_order           | integer        | Yes      | Order                                       |
| created_at / updated_at | timestamptz    | Yes      | UTC timestamps                              |

**Current implemented model (D-14 via `AddServiceSlugs`):**

- Canonical lowercase kebab-case `slug` column added by incremental migration `AddServiceSlugs`; `AddServices` was not rewritten
- Uniqueness scoped **per Department**: unique `(department_id, slug)` — implemented
- Candidate key `ak_services_id_department_id` on `(id, department_id)` for composite FKs from service requests — implemented
- Public Services list and Department Detail embedded services expose `slug` — implemented
- Existing eighteen seeded Services have deterministic reviewed slugs, including deterministic legacy fallback
- Kebab-case CHECK is implemented
- Composite Service/Department FK on `service_requests` is implemented
- Service slug implementation is **not** a remaining production gate
- No flat `/services/{slug}` public route is approved

#### portfolio_items

Physical table name: portfolio_items.

| **Field**               | **Type / key** | **Req.** | **Purpose / rule**                              |
| ----------------------- | -------------- | -------- | ----------------------------------------------- |
| id                      | uuid PK        | Yes      | Identifier                                      |
| department_id           | uuid FK        | Yes      | Owning canonical department; exactly one parent |
| title                   | varchar(160)   | Yes      | Portfolio item title                            |
| summary                 | varchar(500)   | Yes      | Card summary                                    |
| details                 | text           | Yes      | Approved case/project detail                    |
| external_url            | varchar(2048)  | No       | Approved HTTPS link                             |
| completed_on            | date           | No       | Completion date                                 |
| is_featured             | boolean        | Yes      | Featured selection                              |
| is_published            | boolean        | Yes      | Visibility; parent must also be published       |
| display_order           | integer        | Yes      | Non-negative order                              |
| created_at / updated_at | timestamptz    | Yes      | UTC timestamps                                  |

Rules:

- Do not add a public slug column in this slice.
- Do not store client names, technologies, tags, metrics, or frontend presentation fields.
- FK portfolio_items.department_id → departments.id uses restrictive/NO ACTION delete.
- Public queries return an item only when both the item and its owning department are published.
- `ck_portfolio_items_external_url_https` permits `external_url` to be null or an absolute lowercase `https://` URL without whitespace/control characters; HTTP, executable/data/file schemes, relative, and scheme-relative forms are rejected. This is a transport/scheme boundary, not domain reputation or ownership approval.
- The initial production seed contains zero portfolio_items rows.

#### portfolio_media

Physical table name: portfolio_media.

| **Field**         | **Type / key** | **Req.** | **Purpose / rule**                                         |
| ----------------- | -------------- | -------- | ---------------------------------------------------------- |
| id                | uuid PK        | Yes      | Identifier                                                 |
| portfolio_item_id | uuid FK        | Yes      | Owning item                                                |
| storage_key       | varchar(512)   | Yes      | Generated public-media object key                          |
| media_type        | varchar(50)    | Yes      | Approved image/video type                                  |
| alt_text          | varchar(250)   | Yes\*    | Required for informative media; empty only when decorative |
| display_order     | integer        | Yes      | Non-negative order                                         |
| created_at        | timestamptz    | Yes      | UTC creation time                                          |

Rules:

- FK portfolio_media.portfolio_item_id → portfolio_items.id cascades on intentional item deletion.
- The table exists in this slice so the physical model matches the approved schema.
- Media is not exposed by GET /api/v1/portfolio in this slice.
- Blob upload, signed URLs, and media URL generation remain deferred.
- The initial production seed contains zero portfolio_media rows.

##### Portfolio migration boundary

- The next incremental migration creates only portfolio_items and portfolio_media.
- Prior migrations remain immutable.
- Careers tables are introduced by a later Careers migration boundary, not by Portfolio.
- Portfolio owns entity configurations and model contribution.
- Portfolio.Infrastructure may reference Departments.Domain solely for the department FK mapping and published-department joins.
- Shared PublicWebsiteDbContext and the migration stream remain governed by **D-PERSIST**.
- SharedKernel remains deferred.

#### service_requests

Foundation persistence exists via `AddSubmissionFoundation` under Submissions (**D-12**). **WP13** public acceptance routes are implemented with production enablement switches false; field rules remain normative in [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).

| **Field**              | **Type / key** | **Req.** | **Purpose / rule**                                                                                                                                                                                                         |
| ---------------------- | -------------- | -------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| id                     | uuid PK        | Yes      | Internal ID                                                                                                                                                                                                                |
| reference_code         | varchar(32) UK | Yes      | `ASQ-XXXX-XXXX-XXXX-XXXX` confirmation only                                                                                                                                                                                |
| idempotency_key        | uuid UK        | Yes      | UUIDv4 from `Idempotency-Key` header                                                                                                                                                                                       |
| request_fingerprint    | char(64)       | Yes      | Server-computed SHA-256 canonical fingerprint                                                                                                                                                                              |
| department_id          | uuid FK        | Yes      | Required published department                                                                                                                                                                                              |
| service_id             | uuid FK        | No       | Optional; composite-paired with department                                                                                                                                                                                 |
| requester_name         | varchar(100)   | Yes      | 2–100 after shared normalization (§3)                                                                                                                                                                                      |
| email                  | varchar(254)   | Yes      | Delivery/contact address                                                                                                                                                                                                   |
| phone                  | varchar(32)    | No       | Omitted from launch API (**D-17**); max 32 remains the defensive bound if later enabled                                                                                                                                    |
| organization           | varchar(150)   | No       | Optional; max 150                                                                                                                                                                                                          |
| request_title          | varchar(160)   | Yes      | 5–160 after shared normalization (§3)                                                                                                                                                                                      |
| detailed_description   | text           | Yes      | 20–4,000; multiline normalization (§3)                                                                                                                                                                                     |
| preferred_timeline     | varchar(200)   | No       | Optional; max 200                                                                                                                                                                                                          |
| budget_range           | varchar(100)   | No       | Omitted from launch API (**D-17**); allowlist deferred; max 100 remains the defensive bound                                                                                                                                |
| security_status        | varchar(30)    | Yes      | PendingScan/Clean/SecurityRejected/ScanFailed; coupled to business_status (see lifecycle CHECK)                                                                                                                            |
| business_status        | varchar(30)    | No       | Nullable until Clean; required non-null when Clean; launch values per **D-18**. `Assigned` is reserved and unreachable at launch                                                                                           |
| workflow_version       | bigint         | Yes      | Website `AddSubmissionWorkflowManagement` field; initial `0`, incremented once per successful business transition, and consumed through `expectedVersion`. |
| privacy_consent_at     | timestamptz    | Yes      | Server consent time                                                                                                                                                                                                        |
| privacy_policy_version | varchar(50)    | Yes      | Accepted notice version; format `privacy-YYYY-MM-DD-vN` (**D-15**); first published value is a live gate                                                                                                                   |
| created_at             | timestamptz    | Yes      | Submission time                                                                                                                                                                                                            |

Relational consistency (implemented with foundation schema; **WP13** acceptance routes persist through these constraints when effectively enabled):

- Unique candidate key on `services(id, department_id)` (`ak_services_id_department_id`)
- When `service_id` is present, enforce composite FK:

  ```text
  service_requests(service_id, department_id) → services(id, department_id)
  ```

- Application validation checks publication and canonical slugs at acceptance time; the composite FK is the database defense for pairing

Do not model preferred-contact-method as a required public field.

#### service_request_attachments

Foundation persistence exists via `AddSubmissionFoundation` under Submissions. **WP13** public Service Request acceptance stages quarantine objects and persists attachment metadata when effectively enabled; malware scanning and clean promotion remain **target but not yet implemented**.

| **Field**                | **Type / key**  | **Req.** | **Purpose / rule**                                                                                                                                                                                                                     |
| ------------------------ | --------------- | -------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| id                       | uuid PK         | Yes      | Metadata ID                                                                                                                                                                                                                            |
| service_request_id       | uuid FK         | Yes      | Owning request                                                                                                                                                                                                                         |
| original_filename        | varchar(255)    | Yes      | Sanitized display name only                                                                                                                                                                                                            |
| storage_key              | varchar(512) UK | Yes      | Opaque generated private key; object must exist                                                                                                                                                                                        |
| content_type             | varchar(100)    | Yes      | Server-detected allowed type                                                                                                                                                                                                           |
| size_bytes               | bigint          | Yes      | Positive; max `20,000,000` per file (PostgreSQL CHECK). Aggregate max `50,000,000` and max five attachments are locked acceptance rules enforced later in the acceptance transaction/application layer, not by this foundation schema. |
| checksum                 | char(64)        | Yes      | SHA-256 integrity value                                                                                                                                                                                                                |
| scan_status              | varchar(30)     | Yes      | Pending/Clean/Malicious/Failed                                                                                                                                                                                                         |
| scanned_at / uploaded_at | timestamptz     | No / Yes | Latest scan time / successful upload time                                                                                                                                                                                              |

Allowed formats and OOXML/PDF/image rules: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §6. Maximum five attachments per request is a locked target rule; concurrency-safe count enforcement remains with the future acceptance transaction (not a PostgreSQL CHECK in this foundation).

#### career_opportunities

| **Field**               | **Type / key**  | **Req.** | **Purpose / rule**                                                      |
| ----------------------- | --------------- | -------- | ----------------------------------------------------------------------- |
| id                      | uuid PK         | Yes      | Identifier                                                              |
| department_id           | uuid FK         | Yes      | Owning department                                                       |
| title                   | varchar(160)    | Yes      | Opportunity title                                                       |
| slug                    | varchar(100) UK | Yes      | Public route key (lowercase kebab-case)                                 |
| summary                 | varchar(500)    | Yes      | List summary                                                            |
| description             | text            | Yes      | Complete opportunity content                                            |
| engagement_type         | varchar(50)     | Yes      | Canonical allowlist: `internship`, `full-time`, `part-time`, `contract` |
| status                  | varchar(30)     | Yes      | Draft/Open/Closed/Archived (never exposed publicly)                     |
| published_at            | timestamptz     | No       | Public start time                                                       |
| deadline                | timestamptz     | No       | Final accepted instant; null means no deadline                          |
| display_order           | integer         | Yes      | Non-negative list ordering                                              |
| created_at / updated_at | timestamptz     | Yes      | UTC timestamps                                                          |

Rules:

- Restrictive FK `career_opportunities.department_id` → `departments.id`.
- Unique `career_opportunities.slug`.
- Canonical slug CHECK: lowercase kebab-case (`^[a-z0-9]+(-[a-z0-9]+)*$`).
- Status CHECK allowlist: `Draft`, `Open`, `Closed`, `Archived`.
- Engagement-type CHECK allowlist: `internship`, `full-time`, `part-time`, `contract`.
- Display-order CHECK: `display_order >= 0`.
- Public visibility requires `status = Open`, non-null `published_at <= now`, (`deadline` is null or `deadline >= now`), and a published owning Department.
- Deferred fields (not modeled in this slice): location, work arrangement, duration, experience level, salary, external application URL, application instructions, frontend presentation data.
- The initial production seed contains zero `career_opportunities` rows.

#### opportunity_skills

| **Field**      | **Type / key** | **Req.** | **Purpose / rule**            |
| -------------- | -------------- | -------- | ----------------------------- |
| id             | uuid PK        | Yes      | Identifier                    |
| opportunity_id | uuid FK        | Yes      | Owning opportunity            |
| skill_name     | varchar(120)   | Yes      | Required/preferred skill text |
| display_order  | integer        | Yes      | Non-negative order            |

Rules:

- Cascade FK `opportunity_skills.opportunity_id` → `career_opportunities.id` on intentional opportunity deletion.
- Display-order CHECK: `display_order >= 0`.
- Public detail returns skills as an ordered string array only.
- The initial production seed contains zero `opportunity_skills` rows.

##### Careers migration boundary

- The incremental Careers migration creates only `career_opportunities` and `opportunity_skills`.
- Prior migrations remain immutable.
- `career_applications`, CV/file metadata, applicant PII, private Blob intake, malware scanning, consent/retention, notifications/outbox, frontend, CORS, and unrelated persistence changes are not introduced by this slice.
- Careers owns entity configurations and model contribution.
- Careers.Infrastructure may reference Departments.Domain solely for the department FK mapping and published-department joins (**D-CAREERS-DEPT**).
- Shared PublicWebsiteDbContext and the migration stream remain governed by **D-PERSIST**.
- SharedKernel remains deferred.

##### Backend closure migration boundary

- `20260815130000_HardenPublicReadBackend` follows all five prior migrations; prior migrations and designers remain immutable.
- It deletes only historical Department ID `11111111-1111-1111-1111-111111111199` and adds `ck_departments_slug_kebab`, `ck_portfolio_items_external_url_https`, and `ck_contact_channels_url_scheme`.
- Fresh migration produces exactly the three approved production Departments. Incremental migration from `20260815021421_AddPortfolio` preserves approved Department and representative Portfolio data before adding Careers and closure constraints.
- No Portfolio/Careers production content, application/CV/PII schema, CORS, SharedKernel, or frontend concern is introduced.

#### career_applications

Foundation persistence exists via `AddSubmissionFoundation` under Submissions (**D-12**). Not created by the Careers public-read migration (`AddCareers`). **WP13** implements `POST /api/v1/career-opportunities/{slug}/applications` (fail-closed; production enablement switches remain false). Normative rules: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).

| **Field**              | **Type / key** | **Req.** | **Purpose / rule**                                                                                                                                                                                                         |
| ---------------------- | -------------- | -------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| id                     | uuid PK        | Yes      | Internal ID                                                                                                                                                                                                                |
| reference_code         | varchar(32) UK | Yes      | `ASQ-XXXX-XXXX-XXXX-XXXX` confirmation only                                                                                                                                                                                |
| idempotency_key        | uuid UK        | Yes      | UUIDv4 from `Idempotency-Key` header                                                                                                                                                                                       |
| request_fingerprint    | char(64)       | Yes      | Server-computed SHA-256 canonical fingerprint                                                                                                                                                                              |
| opportunity_id         | uuid FK        | Yes      | Mandatory open opportunity                                                                                                                                                                                                 |
| applicant_name         | varchar(100)   | Yes      | Full name; 2–100 after shared normalization (§3)                                                                                                                                                                           |
| email                  | varchar(254)   | Yes      | Applicant email                                                                                                                                                                                                            |
| phone                  | varchar(32)    | No       | Omitted from launch API (**D-17**); max 32 remains the defensive bound if later enabled                                                                                                                                    |
| cover_note             | text           | No       | Optional; max 2,000; multiline normalization (§3)                                                                                                                                                                          |
| security_status        | varchar(30)    | Yes      | PendingScan/Clean/SecurityRejected/ScanFailed; coupled to business_status (see lifecycle CHECK)                                                                                                                            |
| business_status        | varchar(30)    | No       | Nullable until Clean; required non-null when Clean; launch values per **D-18**                                                                                                                                             |
| workflow_version       | bigint         | Yes      | Website `AddSubmissionWorkflowManagement` field; initial `0`, incremented once per successful business transition, and consumed through `expectedVersion`. |
| privacy_consent_at     | timestamptz    | Yes      | Server consent time                                                                                                                                                                                                        |
| privacy_policy_version | varchar(50)    | Yes      | Accepted notice version; format `privacy-YYYY-MM-DD-vN` (**D-15**); first published value is a live gate                                                                                                                   |
| created_at             | timestamptz    | Yes      | Submission time                                                                                                                                                                                                            |

Do **not** add LinkedIn, portfolio URL, salary, address, date of birth, national ID, photo, or other unapproved applicant fields. Idempotency key and fingerprint remain for the full retention lifetime of the record.

#### cv_files

Foundation persistence exists via `AddSubmissionFoundation` under Submissions. Not created by the Careers public-read migration. Replaces the earlier deferred `resume_files` naming in documentation. **WP13** Career acceptance stages quarantine Blob objects and persists CV metadata when effectively enabled; scan-result processing and clean promotion remain **target but not yet implemented**.

| **Field**                | **Type / key**  | **Req.** | **Purpose / rule**                              |
| ------------------------ | --------------- | -------- | ----------------------------------------------- |
| id                       | uuid PK         | Yes      | Metadata ID                                     |
| application_id           | uuid FK UK      | Yes      | Exactly one CV per application                  |
| original_filename        | varchar(255)    | Yes      | Sanitized display name only                     |
| storage_key              | varchar(512) UK | Yes      | Opaque generated private key; object must exist |
| content_type             | varchar(100)    | Yes      | Server-detected allowed type (PDF/DOCX)         |
| size_bytes               | bigint          | Yes      | Positive; maximum `10,000,000` bytes            |
| checksum                 | char(64)        | Yes      | SHA-256 integrity value                         |
| scan_status              | varchar(30)     | Yes      | Pending/Clean/Malicious/Failed                  |
| scanned_at / uploaded_at | timestamptz     | No / Yes | Latest scan time / successful upload time       |

#### career_application_status_history

Foundation persistence exists via `AddSubmissionFoundation` under Submissions. Concrete FK ownership; not polymorphic. Reviewer transitions and public exposure remain unimplemented.

| **Field**                 | **Type / key** | **Req.** | **Purpose / rule**                                                            |
| ------------------------- | -------------- | -------- | ----------------------------------------------------------------------------- |
| id                        | uuid PK        | Yes      | Primary key                                                                   |
| career_application_id     | uuid FK        | Yes      | Owning application; no silent history-destroying cascade                      |
| previous_business_status  | varchar(30)    | No       | Nullable for initial system-authored Submitted transition                     |
| new_business_status       | varchar(30)    | Yes      | New business status                                                           |
| changed_at                | timestamptz    | Yes      | UTC transition timestamp                                                      |
| reviewer_subject          | varchar(200)   | Yes      | Foundation column. Insufficient for launch audit                              |
| reviewer_display_snapshot | varchar(200)   | No       | Foundation snapshot only                                                      |
| reason                    | text           | No       | Foundation column; launch writes use `reason_code` / `reason_note` (**D-18**) |
| correlation_id            | varchar(100)   | No       | Trace/correlation metadata where appropriate                                  |

#### service_request_status_history

Foundation persistence exists via `AddSubmissionFoundation` under Submissions. Concrete FK ownership; not polymorphic. Reviewer transitions and public exposure remain unimplemented.

| **Field**                 | **Type / key** | **Req.** | **Purpose / rule**                                                            |
| ------------------------- | -------------- | -------- | ----------------------------------------------------------------------------- |
| id                        | uuid PK        | Yes      | Primary key                                                                   |
| service_request_id        | uuid FK        | Yes      | Owning request; no silent history-destroying cascade                          |
| previous_business_status  | varchar(30)    | No       | Nullable for initial system-authored Submitted transition                     |
| new_business_status       | varchar(30)    | Yes      | New business status                                                           |
| changed_at                | timestamptz    | Yes      | UTC transition timestamp                                                      |
| reviewer_subject          | varchar(200)   | Yes      | Foundation column. Insufficient for launch audit                              |
| reviewer_display_snapshot | varchar(200)   | No       | Foundation snapshot only                                                      |
| reason                    | text           | No       | Foundation column; launch writes use `reason_code` / `reason_note` (**D-18**) |
| correlation_id            | varchar(100)   | No       | Trace/correlation metadata where appropriate                                  |

Rules for both history tables:

- Append-only
- No polymorphic aggregate type/ID pair
- Security-scan state is distinct from reviewer business history
- Public APIs never expose status history
- The additive Website migrations `AddSubmissionWorkflowManagement`, `AddSubmissionWorkflowActorDisplayName`, and `AddSubmissionWorkflowAuditChecks` add the **D-18** §8 fields to both history tables: `actor_type`, `actor_tenant_id`, `actor_object_id`, `actor_application_role`, `actor_scope_group_id`, `actor_department_id`, `actor_display_name_snapshot`, `reason_code`, `reason_note`, `operation_id`, `version_before`, `version_after`. Never rewrite `AddSubmissionFoundation`.
- User transitions require tenant ID, object ID, authorizing role, scope-group ID, and Department ID. System transitions cannot impersonate a user.
- `operation_id` is UUIDv4 and unique per aggregate/history owner.
- Stale `expectedVersion` returns `409`. Do not require HTTP ETag at launch.

#### notification_outbox

Foundation persistence exists via `AddSubmissionFoundation` under Submissions. Outbox worker/provider processing remains unimplemented.

| **Field**            | **Type / key** | **Req.** | **Purpose / rule**                                 |
| -------------------- | -------------- | -------- | -------------------------------------------------- |
| id                   | uuid PK        | Yes      | Job ID                                             |
| notification_type    | varchar(60)    | Yes      | Template/event selector                            |
| recipient            | varchar(254)   | Yes      | Delivery target                                    |
| aggregate_type       | varchar(30)    | Yes      | ServiceRequest or CareerApplication                |
| aggregate_id         | uuid           | Yes      | Logical owner; not a polymorphic FK                |
| payload_json         | jsonb          | Yes      | Minimal template data; no files or full submission |
| status               | varchar(30)    | Yes      | Pending/Processing/Sent/Failed/DeadLetter          |
| attempt_count        | integer        | Yes      | Starts at zero                                     |
| next_attempt_at      | timestamptz    | Yes      | Retry schedule                                     |
| created_at / sent_at | timestamptz    | Yes/No   | Lifecycle times                                    |
| last_error           | text           | No       | Sanitized provider failure                         |

### 8.5 Constraints and essential indexes

| **Area**                      | **Constraint/index**                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                     |
| ----------------------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Company Content               | Partial unique `ux_company_profile_single_published` where `is_published = true`; `ck_company_profile_values_json_array`; `ck_contact_channels_channel_type`; `ck_contact_channels_display_order_nonnegative`; type-aware `ck_contact_channels_url_scheme`; index `ix_contact_channels_profile_public_order` on (`company_profile_id`, `is_published`, `display_order`); FK `contact_channels.company_profile_id` → `company_profile.id` with restrictive/NO ACTION delete                                                                               |
| Public routes                 | Unique departments.slug and career_opportunities.slug; canonical kebab-case `ck_departments_slug_kebab`; unique `(department_id, slug)` on services with kebab CHECK and `ak_services_id_department_id` (**D-14**)                                                                                                                                                                                                                                                                                                                                       |
| Duplicate protection          | Unique `idempotency_key` and `reference_code` **on each submission aggregate table** (`career_applications`, `service_requests`); uniqueness is per-table/per-type, not global across both aggregates; keys retained for full record retention lifetime                                                                                                                                                                                                                                                                                                  |
| One CV                        | Unique cv_files.application_id and storage_key                                                                                                                                                                                                                                                                                                                                                                                                                                                                                                           |
| Ordering                      | CHECK display_order \>= 0; index parent_id + published/status + display_order                                                                                                                                                                                                                                                                                                                                                                                                                                                                            |
| Portfolio                     | Restrictive FK `portfolio_items.department_id` → `departments.id`; cascade FK `portfolio_media.portfolio_item_id` → `portfolio_items.id`; CHECK display_order \>= 0 on both tables; HTTPS-only nullable `ck_portfolio_items_external_url_https`; index `ix_portfolio_items_department_id_is_published_display_order`; index `ix_portfolio_media_item_id_display_order`; zero production seed rows for both tables                                                                                                                                        |
| Files (PostgreSQL foundation) | CHECK `size_bytes > 0`; Career CV ceiling `10000000`; Service Request **per-file** ceiling `20000000`; scan_status allowlist (foundation schema present). **WP13** quarantine Blob staging is implemented fail-closed; malware scanner/Defender scan-result processing remain **target but not yet implemented** (products locked by **D-16**). **Not** enforced by PostgreSQL in this foundation: maximum five Service Request attachments; maximum `50000000` aggregate attachment bytes — those remain acceptance-transaction/application-layer rules |
| Careers                       | Restrictive FK `career_opportunities.department_id` → `departments.id`; cascade FK `opportunity_skills.opportunity_id` → `career_opportunities.id`; unique slug; kebab-case slug CHECK; status and engagement-type allowlist CHECKs; CHECK display_order \>= 0 on both tables; index `ix_career_opportunities_status_published_at_deadline`; index `ix_opportunity_skills_opportunity_id_display_order`; zero production seed rows; application tables exist via `AddSubmissionFoundation`; **WP13** Career acceptance persists when effectively enabled |
| Requests                      | Required department FK; optional service with composite FK `(service_id, department_id)` → `services(id, department_id)`; indexes on business_status + created_at; security/business lifecycle coupling CHECKs (foundation present; **WP13** Service Request acceptance persists when effectively enabled; scan workers deferred)                                                                                                                                                                                                                        |
| Submission lifecycle coupling | For `career_applications` and `service_requests`: `Clean` requires non-null `business_status`; every non-`Clean` security status requires `business_status IS NULL` (`ck_*_security_business_coupling`)                                                                                                                                                                                                                                                                                                                                                  |
| Status history                | Concrete FKs on `career_application_status_history` and `service_request_status_history`; append-only; no polymorphic owner                                                                                                                                                                                                                                                                                                                                                                                                                              |
| Outbox                        | Index status + next_attempt_at; worker claims only due jobs (table present; worker deferred)                                                                                                                                                                                                                                                                                                                                                                                                                                                             |
