# D-012 — Vendor Directory Physical and Behavior

- Status: **Accepted / owner-ratified**
- Date: 2026-09-18
- Owner: Vendor Directory
- Related: [D-002](D-002-ROLE-AND-COMMITTEE-SEPARATION.md), [D-006](D-006-CEO-AUTHORITY-AND-PRIVACY.md), [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md)

## Status and authority

This record is **Accepted / owner-ratified** and governs Vendor Directory V1 product behavior, schema, authorization, privacy, audit, lifecycle, API, ownership, and migration ordering. Conflicting older Vendor Directory wording is superseded by this record per the documentation authority order.

- Backend module: `src/Modules/VendorDirectory`.
- Migration: `20260918202831_AddVendorDirectory` (`AddVendorDirectory`), sixth after `20260910165614_AddMeetingDetails`.
- Inventory: **6 / 6 / 1 / 1 / 1**.

| **Migration gate:** Migration `20260918202831_AddVendorDirectory` (`AddVendorDirectory`) is generated and validated. Migrations 1–5 remain unchanged. Inventory: **6 / 6 / 1 / 1 / 1**. |
|---|

---

## VD-1 — Module and persistence boundaries

Vendor Directory has exactly four module projects:

1. `A.Square.InternalSystem.VendorDirectory.Api`
2. `A.Square.InternalSystem.VendorDirectory.Application`
3. `A.Square.InternalSystem.VendorDirectory.Domain`
4. `A.Square.InternalSystem.VendorDirectory.Infrastructure`

There was originally no fifth Vendor Directory Persistence project. **Amended by [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md) (Accepted / owner-ratified):** the module has a mapping-only `A.Square.InternalSystem.VendorDirectory.Persistence` project that holds the EF mapping; no other decision in this record changes. Namespaces use `A.Square.InternalSystem.VendorDirectory...` and do not contain `.Modules.`.

The Infrastructure project is configuration-only and contributes Vendor-owned EF mappings through `IInternalModelConfigurationContributor`. Central `A.Square.InternalSystem.Persistence` remains the sole writable persistence and migrations assembly and owns:

- Vendor Directory query and command service implementations
- Vendor Directory Shared Audit snapshot validation
- Cross-module employee foreign keys

Vendor Directory Domain stores employee identifiers as scalar UUIDs and does not reference Organization Domain.

---

## VD-2 — Authorization

Every operation requires an authenticated, linked, active employee. Authorization uses current database relationships and assignments, never caller-supplied role, department, or committee claims.

### View

An active caller may view Vendor Directory when any one is true:

- Caller has the active `CEO` role.
- Caller has the active global `Administration` role (D-049).
- Caller is a current active member of Events department (`10000000-0000-0000-0000-000000000003`, stable code `EVENTS`).
- Caller has an active membership in organizational group `ADMINISTRATION_COMMITTEE`.
- Caller has an active `HeadOfDepartment` role scoped to Events. This explicit limb ensures the Events Head can view what that role may manage; Events department membership is not additionally required.

### Manage

An active caller may create, fully replace, archive, or restore vendors when either is true:

- Caller has the active `CEO` role.
- Caller has the active global `Administration` role (D-049).
- Caller has an active `HeadOfDepartment` role scoped to Events.

Events department membership is **not** additionally required for Events Head manage authority.

Administration Committee authority comes only from active `organizational_group_memberships` and grants view, not manage. Independently, D-049 grants an active global `Administration` role holder default view/open/manage authority.

### HTTP and audit behavior

| Situation | Result |
|---|---|
| Unauthenticated | **401** |
| Authenticated but unlinked/inactive | **403** |
| List caller lacks view | **403** |
| Per-ID read or mutation caller lacks view | Indistinguishable empty **404**; no denial audit |
| Vendor is visible but caller lacks mutation authority | **403** plus one denial audit |
| Syntactically valid stale `rowVersion` | **409**; no partial write and no audit |

Authorization and visibility are evaluated before any result can disclose a vendor identifier, existence, count, or content.

---

## VD-3 — API

Route group: `/api/v1/vendors`.

| Method | Route | Behavior |
|---|---|---|
| `GET` | `/api/v1/vendors` | Paginated visible list of summaries |
| `GET` | `/api/v1/vendors/capabilities` | Caller's own `{ canView, canOpen, canManage }` for UI gating |
| `GET` | `/api/v1/vendors/{vendorId}` | Visible vendor detail |
| `POST` | `/api/v1/vendors` | Create full aggregate |
| `PUT` | `/api/v1/vendors/{vendorId}` | Full aggregate replacement |
| `POST` | `/api/v1/vendors/{vendorId}/archive` | Archive with optimistic concurrency |
| `POST` | `/api/v1/vendors/{vendorId}/restore` | Restore with optimistic concurrency |

PUT replaces the complete active aggregate. Omitted existing child rows are soft-removed; supplied children form the new active collections. No independent child mutation or delete routes exist.

### Pagination

- `page`: default `1`
- `pageSize`: default `50`, maximum `100`
- `includeArchived`: default `false`
- Response envelope: `items`, `page`, `pageSize`, `totalCount`
- Stable order: display name, then vendor id
- Items are summaries only: `id`, `displayName`, `category`, `status`, `isArchived`, `archivedAt`, `createdAt`,
  `updatedAt`, `contactCount`, `serviceOfferingCount`, `linkCount`. Description, address, internal notes, contacts,
  service offerings, links and `rowVersion` are returned only by GET by id, which requires open authority (D-042
  `Vendors.View` lists; `Vendors.Open` opens).

### Capabilities

`GET /api/v1/vendors/capabilities` returns the caller's own `canView`, `canOpen` and `canManage`, computed by
`VendorDirectoryAuthorization` from the same limbs as above plus D-042 permissions. It answers **401** when
unauthenticated and otherwise always **200** (all `false` for unlinked, inactive or unauthorized callers), so it discloses
nothing about vendors. It is for UI gating only; every operation re-checks authority.

---

## VD-4 — Lifecycle and response semantics

Business `status` has exactly two values: `Active` and `Inactive`.

Archive state is independent from business status and is represented only by the paired nullable fields:

- `archived_at`
- `archived_by_employee_id`

Both archive fields are null or both are non-null. Responses expose business `status`, `isArchived`, `archivedAt`, and `archivedByEmployeeId`. They never manufacture a synthetic `Archived` status.

- Default list excludes archived vendors.
- `includeArchived=true` may return archived vendors.
- Authorized GET-by-id may return an archived vendor.
- Archived vendors cannot be updated until restored.
- Restore clears archive metadata and preserves business status.
- Archive of an already archived vendor is an idempotent **200** no-op with no audit.
- Restore of a non-archived vendor is an idempotent **200** no-op with no audit.
- Vendors are never hard-deleted through normal application behavior.

---

## VD-5 — Physical schema

Schema: `internal`. Sole write owner: Vendor Directory.

### `internal.vendors`

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `display_name` | `varchar(255)` | NO | Nonempty |
| `category` | `varchar(128)` | NO | Nonempty |
| `description` | `varchar(4000)` | YES | |
| `address` | `varchar(1000)` | YES | |
| `internal_notes` | `varchar(4000)` | YES | |
| `status` | `varchar(16)` | NO | `Active` or `Inactive` |
| `created_by_employee_id` | `uuid` | NO | FK to `employees.id`, Restrict |
| `created_at` | `timestamptz` | NO | UTC |
| `updated_at` | `timestamptz` | NO | `updated_at >= created_at` |
| `archived_at` | `timestamptz` | YES | Paired with archive actor; not earlier than creation |
| `archived_by_employee_id` | `uuid` | YES | FK to `employees.id`, Restrict; paired with archive time |
| `row_version` | `uuid` | NO | Aggregate optimistic-concurrency token |

### `internal.vendor_contacts`

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `vendor_id` | `uuid` | NO | FK to `vendors.id`, Restrict |
| `full_name` | `varchar(255)` | NO | Nonempty |
| `job_title` | `varchar(255)` | YES | |
| `email` | `varchar(320)` | YES | |
| `phone_number` | `varchar(64)` | YES | |
| `is_primary` | `boolean` | NO | At most one active primary contact per vendor |
| `created_at` | `timestamptz` | NO | UTC |
| `updated_at` | `timestamptz` | NO | Not earlier than creation/removal |
| `removed_at` | `timestamptz` | YES | Soft-removal; not earlier than creation |

### `internal.vendor_service_offerings`

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `vendor_id` | `uuid` | NO | FK to `vendors.id`, Restrict |
| `service_name` | `varchar(255)` | NO | Nonempty |
| `description` | `varchar(4000)` | YES | |
| `created_at` | `timestamptz` | NO | UTC |
| `removed_at` | `timestamptz` | YES | Soft-removal |

### `internal.vendor_links`

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `vendor_id` | `uuid` | NO | FK to `vendors.id`, Restrict |
| `link_type` | `varchar(64)` | NO | Nonempty |
| `url` | `varchar(2048)` | NO | HTTPS; case-insensitive regex `^https://` |
| `created_at` | `timestamptz` | NO | UTC |
| `removed_at` | `timestamptz` | YES | Soft-removal |

Children have nullable `removed_at` and are active only when `removed_at IS NULL`. PUT omission soft-removes an active child; services must not use `EntityState.Deleted`, `DbSet.Remove`, or `RemoveRange`. The central hard-delete guard covers the aggregate. Maximum active collection size is **100** independently for contacts, service offerings, and links.

---

## VD-6 — Exact constraints, indexes, and foreign keys

### Primary keys

- `pk_vendors`
- `pk_vendor_contacts`
- `pk_vendor_service_offerings`
- `pk_vendor_links`

### CHECK constraints

| Name | Rule |
|---|---|
| `ck_vendors_status` | `status IN ('Active', 'Inactive')` |
| `ck_vendors_display_name_nonempty` | `btrim(display_name) <> ''` |
| `ck_vendors_category_nonempty` | `btrim(category) <> ''` |
| `ck_vendors_archive_pair` | Archive timestamp and actor are both null or both non-null |
| `ck_vendors_timestamp_chronology` | Updated/archive timestamps do not precede creation; update does not precede archive |
| `ck_vendor_contacts_full_name_nonempty` | `btrim(full_name) <> ''` |
| `ck_vendor_contacts_timestamp_chronology` | Updated/removal timestamps do not precede creation; update does not precede removal |
| `ck_vendor_service_offerings_service_name_nonempty` | `btrim(service_name) <> ''` |
| `ck_vendor_links_link_type_nonempty` | `btrim(link_type) <> ''` |
| `ck_vendor_links_https_url` | `url ~* '^https://'` |

### Unique and supporting indexes

| Name | Definition |
|---|---|
| `ux_vendor_contacts_primary_per_vendor` | UNIQUE (`vendor_id`) WHERE `is_primary = true AND removed_at IS NULL` |
| `ix_vendors_status_category_display_name` | (`status`, `category`, `display_name`) |
| `ix_vendors_archived_at` | (`archived_at`) |
| `ix_vendor_contacts_active_vendor_id` | (`vendor_id`) WHERE `removed_at IS NULL` |
| `ix_vendor_service_offerings_active_vendor_id` | (`vendor_id`) WHERE `removed_at IS NULL` |
| `ix_vendor_links_active_vendor_id` | (`vendor_id`) WHERE `removed_at IS NULL` |

### Foreign keys

Every FK uses **ON DELETE RESTRICT / NO ACTION**.

| Name | From → To | Owner |
|---|---|---|
| `fk_vendors_created_by` | `vendors.created_by_employee_id` → `employees.id` | Central cross-module configuration |
| `fk_vendors_archived_by` | `vendors.archived_by_employee_id` → `employees.id` | Central cross-module configuration |
| `fk_vendor_contacts_vendor` | `vendor_contacts.vendor_id` → `vendors.id` | Vendor Directory contributor |
| `fk_vendor_service_offerings_vendor` | `vendor_service_offerings.vendor_id` → `vendors.id` | Vendor Directory contributor |
| `fk_vendor_links_vendor` | `vendor_links.vendor_id` → `vendors.id` | Vendor Directory contributor |

---

## VD-7 — PUT replacement and concurrency

- PUT is full aggregate replacement: vendor header plus all three active child collections.
- Existing children omitted from the submitted collection receive `removed_at`; retained/supplied children remain or become active according to the command contract.
- Historical removed child rows remain stored and are excluded from normal responses.
- One vendor-level UUID `row_version` protects the whole aggregate; children have no independent concurrency tokens.
- A stale token returns **409** before any partial mutation, child soft-removal, insertion, or success audit can commit.
- Vendor mutation and Shared Audit append commit in the same database transaction.

---

## VD-8 — Shared Audit

All Vendor Directory audit events use:

- `module_code = VendorDirectory`
- `resource_type = Vendor`
- Snapshot schema version `1` for successful events

| Action | Outcome | Snapshot contract |
|---|---|---|
| `VendorCreated` | `Succeeded` | Before null; safe after snapshot |
| `VendorUpdated` | `Succeeded` | Safe before and after; after includes nonempty, unique, ordinally sorted `changed_fields` |
| `VendorArchived` | `Succeeded` | Safe before and after |
| `VendorRestored` | `Succeeded` | Safe before and after |
| `VendorCreateDenied` | `Denied` | Null before/after and null schema version |
| `VendorManageDenied` | `Denied` | Null before/after and null schema version |

Safe snapshots contain identifiers, category, business status, archive state/attribution, timestamps, active child counts, content-presence booleans, and update changed-field codes only. They contain no display name, description, address, internal notes, contact names/job titles/emails/phones, service names/descriptions, URLs, or child payloads.

There is no audit event for:

- Blind or indistinguishable 404
- Validation failure
- Concurrency conflict
- Idempotent archive/restore no-op

Visible unauthorized create uses `VendorCreateDenied`; visible unauthorized existing-vendor mutation uses `VendorManageDenied`. Successful mutation and audit insertion share the same transaction so either both commit or both roll back.

---

## VD-9 — Migration status

Approved additive order:

1. `20260903050237_InitialInternalFoundation`
2. `20260908212048_AddSharedAuditFoundation`
3. `20260908212823_AddEmployeeProfiles`
4. `20260909194410_AddCalendarEntries`
5. `20260910165614_AddMeetingDetails`
6. `20260918202831_AddVendorDirectory`

Inventory is **6** migrations, **6** designers, **1** model snapshot, **1** production `DbContext`, and **1** central migration stream: **6 / 6 / 1 / 1 / 1**.

Existing migrations 1–5 must not be modified or regenerated.

---

## Owner decision inventory

| ID | Topic |
|---|---|
| VD-1 | Four-project module and central Persistence boundaries |
| VD-2 | Active-caller, view/manage authority, non-disclosure, denial behavior |
| VD-3 | Route group, endpoint set, PUT replacement, pagination, ordering |
| VD-4 | Active/Inactive business status and independent archive lifecycle |
| VD-5 | Four-table physical schema, lengths, soft-removal, collection caps |
| VD-6 | Exact CHECK, PK, index, and FK names |
| VD-7 | Full replacement, UUID concurrency, atomicity |
| VD-8 | Shared Audit actions, safe snapshots, and no-audit outcomes |
| VD-9 | Sixth migration ordering and inventory |

**This record is Accepted / owner-ratified.**
