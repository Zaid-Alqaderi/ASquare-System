# D-014 — Files Repository Physical and Behavior

- Status: **Accepted / owner-ratified** (authoritative documentation ready; backend **implemented**; automated validation **complete**; manual acceptance pending)
- Date: 2026-09-20
- Owner: Files Repository (logical/version/access-audit tables); File Storage foundation (`stored_file_objects`)
- Related: [D-002](D-002-ROLE-AND-COMMITTEE-SEPARATION.md), [D-006](D-006-CEO-AUTHORITY-AND-PRIVACY.md), [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-008](D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md), [D-012](D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md), [D-013](D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md)

## Status and authority

This record is **Accepted / owner-ratified** and governs Files Repository V1 product behavior, schema, authorization, privacy, audit, lifecycle, API, storage ownership boundaries, and migration ordering. Conflicting older Files Repository wording in Wave-4 requirements, the logical canonical model, RBAC summaries, donor branch material, or coordination notes is superseded by this record per the documentation authority order.

- Module root: `src/Modules/FilesRepository`
- File Storage foundation: `src/Modules/FileStorage` (owns `internal.stored_file_objects`)
- Migration: `20260920151313_AddFilesRepository` (eighth after `20260920005925_AddTaskManagement`)
- Inventory: **8 / 8 / 1 / 1 / 1**
- Donor attribution reference (not merged wholesale): commit `200ad37d18a6ea3627914ad1daa55482875ad130`, Omar Abualrub `<oabualrub77@gmail.com>`

| **Migration gate:** Migrations 1–7, their designers, and their migration bodies remain byte-for-byte unchanged. The model snapshot updates only through additive EF generation of migration 8. |
|---|

### Donor preservation and supersession

| Donor behavior | V1 disposition under D-014 |
|---|---|
| Company-wide repository with upload/view/download for active employees | **Preserved** (company-wide; no per-file scopes) |
| Uploader + CEO manage (rename/replace/archive/restore) | **Preserved** |
| Soft archive; no hard delete | **Preserved** |
| Immutable versions; replace creates next version | **Preserved** |
| Private object storage + PostgreSQL metadata; backend download stream | **Preserved** (dev local-filesystem adapter; prod private Azure Blob; **no** public/SAS URLs in V1) |
| SHA-256, size/type validation, scan-status model, blob compensation | **Preserved** with ratified allow-list and 100 MiB ceiling |
| `repository_file_access_audit_events` for download outcomes | **Preserved** (module-owned) |
| Per-file visibility scopes (`Everyone`/`Department`/`AdministrationCommittee`/`CEOOnly`) | **Superseded** — not in V1; future requires additive migration |
| Client `departmentId` list filter | **Superseded** — removed |
| `bigint` `row_version` | **Superseded** — UUID concurrency token |
| Donor `AuditEvent` / foundation audit table for mutations | **Superseded** — Shared Audit contract |
| MVC Controllers + per-module identity handoff | **Superseded** — minimal APIs + current Host identity conventions |
| Empty extension/content-type allow-lists | **Superseded** — explicit V1 allow-list |
| Fail-closed archived reads for everyone | **Superseded** — FR-3 archive access rules |
| Temporary/SAS URL generation as download path | **Superseded** for V1 — stream only |

---

## FR-1 — Module and persistence boundaries

Files Repository has exactly four module projects:

1. `A.Square.InternalSystem.FilesRepository.Api`
2. `A.Square.InternalSystem.FilesRepository.Application`
3. `A.Square.InternalSystem.FilesRepository.Domain`
4. `A.Square.InternalSystem.FilesRepository.Infrastructure`

There was originally no fifth Files Repository Persistence project. **Amended by [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md) (Accepted / owner-ratified):** the module has a mapping-only `A.Square.InternalSystem.FilesRepository.Persistence` project that holds the EF mapping; no other decision in this record changes. Namespaces use `A.Square.InternalSystem.FilesRepository...` and do not contain `.Modules.`.

File Storage foundation is a **distinct write owner** of `internal.stored_file_objects`. Its concrete module layout is under `src/Modules/FileStorage`. Files Repository must obtain stored-object creation and read streaming through an application contract owned by File Storage (or a thin central Persistence adapter implementing that contract). Files Repository must not write `stored_file_objects` columns directly except through that contract, must not own provider credentials, and must not expose container/key/credential configuration beyond opaque server-generated storage coordinates persisted by File Storage.

The Files Repository Infrastructure project is configuration-only and contributes Files Repository–owned EF mappings through `IInternalModelConfigurationContributor`. File Storage contributes `stored_file_objects` mappings through its own contributor (when implemented). Central `A.Square.InternalSystem.Persistence` remains the sole writable persistence and migrations assembly and owns:

- Files Repository query and command service implementations (or equivalent central Persistence adapters consistent with Vendor Directory / Task Management)
- Files Repository Shared Audit snapshot validation
- Cross-module foreign keys to `employees` and to `stored_file_objects`

Files Repository Domain stores employee identifiers and stored-object identifiers as scalar UUIDs and does not reference Organization Domain.

Request identity uses the current `IExternalRequestIdentityAccessor` and `ICurrentEmployeeContextResolver` / Development Identity seam. Per-module identity-handoff interfaces from the donor branch are rejected.

No frontend, Host, solution, package, Docker, or migration changes are authorized by this documentation packet alone.

---

## FR-2 — Authorization (company-wide V1)

Every operation requires an authenticated, linked, **active** employee. Authorization uses trusted database relationships and stored resource context. It never trusts client-supplied role, department, committee, visibility, or scope claims.

### Upload / list / view / versions / download (active files)

Every active employee may:

- Upload a new logical repository file
- List active (non-archived) repository files
- Get metadata for any active repository file
- List version history for any active repository file
- Download any **Clean**, **non-archived** version of any active repository file (current or historical `versionId`)

There are **no** per-file visibility scopes in V1. Do not add `visibility_scope`, `visibility_department_id`, committee-only, or CEO-only columns. Do not accept client-selected visibility. Future scoped visibility requires a separately approved additive migration.

### Manage (rename/metadata update, replace, archive, restore)

Only:

1. the original uploader (`owner_employee_id`), or
2. an active employee with the `CEO` role

may rename/update metadata, replace content, archive, or restore.

Global `Administration`, Administration Committee membership, Head of Department, and department membership grant **no** additional Files Repository management authority. Ownership never changes when content is replaced.

### Archived-file access (FR-3)

- Default list excludes archived files (`includeArchived` defaults to `false`).
- With `includeArchived=true`:
  - CEO may include **every** archived file (plus all active files);
  - an ordinary active employee may include **only** archived files they originally uploaded, in addition to all normally listed active files.
- Direct metadata GET, versions GET, and download for an **archived** file are allowed **only** to its original uploader or CEO.
- Reading metadata/versions/content of an archived file does not clear archive state.
- Archive is soft only; there is no hard-delete API.

### HTTP and audit behavior (FR-4)

| Situation | Result |
|---|---|
| Unauthenticated | **401** |
| Authenticated but unlinked/inactive | **403** (current Host identity conventions; fail closed) |
| List | Always under the active-employee company-wide predicate plus archive inclusion rules; may return empty **200** |
| Per-ID GET / versions / download where file is missing **or** archived and caller is neither owner nor CEO | Indistinguishable empty **404**; **no** Shared Audit manage-denial; **no** existence-revealing access-audit denial row for blind unknown-ID probes |
| Visible **active** file mutated by active non-owner/non-CEO | **403** plus exactly one privacy-safe Shared Audit `FileManageDenied` |
| Syntactically valid stale `rowVersion` | **409**; no partial write; no success or denial audit |
| Validation / body-parse / multipart failure after authorization | **400** (or **413** when size ceiling exceeded); no denial audit |
| Stored object present but not `Clean` on download | **422**; access-audit `NotClean` when the logical file was authorized for the caller |
| Storage/scanner unavailable or storage/DB consistency failure | **503** |

Authorization for mutations is evaluated before parsing mutation bodies wherever the established Vendor/Task pattern requires it, so parse errors cannot distinguish hidden archived or missing resources. Hidden/missing probes produce **no** `FileManageDenied` audit.

`FileUploadDenied` is **not** used in V1: every active employee may upload, and inactive/unlinked failures remain identity-boundary **403** without Shared Audit.

---

## FR-3 — API

Route group: `/api/v1/files` (minimal APIs; no MVC Controllers).

| Method | Route | Behavior |
|---|---|---|
| `GET` | `/api/v1/files` | Paginated company-wide list |
| `GET` | `/api/v1/files/{repositoryFileId}` | Authorized file metadata |
| `GET` | `/api/v1/files/{repositoryFileId}/versions` | Authorized immutable version history |
| `POST` | `/api/v1/files` | Multipart upload (creates logical file + version 1) |
| `PATCH` | `/api/v1/files/{repositoryFileId}` | Rename/update description |
| `POST` | `/api/v1/files/{repositoryFileId}/replace` | Multipart content replacement (new version) |
| `POST` | `/api/v1/files/{repositoryFileId}/archive` | Soft archive |
| `POST` | `/api/v1/files/{repositoryFileId}/restore` | Clear archive metadata |
| `GET` | `/api/v1/files/{repositoryFileId}/download` | Stream content; optional `versionId` |

No hard-delete endpoint. No department filter. No folders, tags, categories, or linked-business-resource routes in V1.

Headers:

- `X-Correlation-Id`: optional UUID; server generates one when absent
- Successful upload returns **201** with `Location: /api/v1/files/{repositoryFileId}`

### List query contract

| Parameter | Default / limit | Rule |
|---|---|---|
| `page` | default `1` | Integer ≥ 1; invalid → **400** |
| `pageSize` | default `50`, maximum `100` | Integer 1–100; invalid → **400** |
| `includeArchived` | default `false` | When `true`, apply FR-3 archive inclusion rules; never expands beyond those rules |

- Deterministic order: `updated_at` descending, then `id` ascending.
- Response envelope (Vendor/Task-consistent): `items`, `page`, `pageSize`, `totalCount`.

### Multipart upload (`POST /api/v1/files`)

| Field | Required | Rule |
|---|---|---|
| `file` | Yes | Binary content; empty rejected |
| `displayName` | No | Optional user-facing name; falls back to sanitized original filename stem/name rules in application |
| `description` | No | Optional; max 4000 after canonical trim |

No visibility field is accepted. Unknown form fields that the implementation treats as part of a strict contract are rejected (**400**).

### Multipart replace (`POST .../replace`)

| Field | Required | Rule |
|---|---|---|
| `file` | Yes | New binary content |
| `rowVersion` | Yes | Current logical-file UUID concurrency token (form field) |

Replace does not accept displayName/description changes in the same request; use PATCH for metadata.

### JSON mutation allowlists

Strict JSON (unknown properties rejected). Concurrency field name: `rowVersion` (UUID string).

| Endpoint | Allowed properties |
|---|---|
| `PATCH /api/v1/files/{repositoryFileId}` | `rowVersion`, `displayName`, `description` |
| `POST .../archive` | `rowVersion` |
| `POST .../restore` | `rowVersion` |

Archived files cannot be PATCH-renamed or replaced until restored:

- Non-owner/non-CEO targeting an archived file → indistinguishable **404**
- Owner/CEO rename or replace while archived → **422** (invalid lifecycle); no success audit
- Owner/CEO archive/restore follow the idempotency rules in FR-4

### Download

- Omit `versionId` → current version (`current_version_id`)
- Supply `versionId` → that historical version if it belongs to the logical file; otherwise **404**
- Only `Clean` stored objects are downloadable
- Response: streamed body; `Content-Type` from stored object; `Content-Length` when known; `Content-Disposition: attachment` with a sanitized filename derived from `original_file_name` (never a storage key); `Cache-Control: no-store`
- No public blob URLs and no SAS URLs in V1

### Response DTO shapes (logical)

List/detail item exposes at least:

- `id`, `displayName`, `description`, `ownerEmployeeId`
- `currentVersionId`, `createdAt`, `updatedAt`
- `archivedAt`, `archivedByEmployeeId`, `isArchived` (derived), `rowVersion`
- `currentVersion`: `id`, `versionNumber`, `originalFileName`, `uploadedAt`, `uploadedByEmployeeId`, `contentType`, `sizeBytes`, `scanStatus`

Version list items expose the version fields above (no storage keys, no SHA-256).

Ordinary list/detail/version responses **must not** include: SHA-256, storage container/key, provider credentials, filesystem paths, or URLs.

### Status semantics summary

| Code | When |
|---|---|
| **200** | Successful GET/PATCH/replace/archive/restore/download; idempotent archive/restore no-op |
| **201** | Successful upload |
| **400** | Validation / strict JSON / multipart field errors |
| **401** | Unauthenticated |
| **403** | Unlinked/inactive; or visible active manage denial |
| **404** | Missing or hidden archived (indistinguishable) |
| **409** | Stale `rowVersion` |
| **413** | Content exceeds 100 MiB technical/product ceiling |
| **422** | Not clean / invalid lifecycle (e.g. rename/replace while archived for authorized manager) |
| **503** | Storage, scanner, or storage/DB consistency unavailable |

---

## FR-4 — Versioning and lifecycle

- Upload creates logical file **version 1** and sets `current_version_id` to that version after the stored object is `Clean`.
- Replace creates a new immutable version with `version_number = prior + 1`, new stored object, and updates `current_version_id`. Previous versions remain readable under the logical file’s current archive/authorization rules.
- Rename/description update does **not** create a content version; it rotates `row_version` and updates `updated_at`.
- `owner_employee_id` is immutable.
- No folders, tags, categories, or linked-business-resource behavior in V1.

### Concurrency and idempotency (FR-6)

- Logical files use UUID `row_version`.
- Successful mutating changes rotate the logical-file token.
- Stale tokens return **409** even when the requested lifecycle state already matches.
- Repeated archive of an already-archived file with the **current** token → **200** no-op: no token rotation, no timestamp/attribution change, no audit, no storage operation.
- Repeated restore of a non-archived file with the **current** token → **200** no-op with the same no-side-effect rules.
- Immutable versions and access-audit events do not use client-managed concurrency updates.

---

## FR-5 — Storage ownership and providers

### Ownership

| Table | Sole write owner |
|---|---|
| `internal.stored_file_objects` | **File Storage foundation** |
| `internal.repository_files` | **Files Repository** |
| `internal.repository_file_versions` | **Files Repository** |
| `internal.repository_file_access_audit_events` | **Files Repository** |

Files Repository references stored objects through an application contract and central cross-module FK configuration. Profiles (future photograph) and Chat may reuse File Storage later; they do not automatically become repository files (unchanged product rule; photograph remains deferred by D-008).

### Providers (FR-8)

- **Development:** configurable private local-filesystem adapter under a server-controlled root (never client paths).
- **Automated tests:** deterministic temporary/fake storage.
- **Production:** private Azure Blob Storage with managed identity.
- Downloads stream through the backend only.
- Storage keys are opaque and server-generated. Suggested shape: `repository/{repositoryFileId}/{versionId}`.
- Original filenames are metadata only and must never become filesystem or blob paths.
- Upload/storage success followed by database failure requires compensating object deletion.
- Compensation failure fails loudly as **503** consistency/availability and must be operationally logged.
- A database row must never silently claim downloadable `Clean` content when its object is absent (`NotFound` access outcome on authorized download).

File Storage / Files Repository must not expose provider credentials in APIs, logs of success paths, or Shared Audit snapshots.

---

## FR-6 — File policy (size and allow-list)

Maximum accepted content length: **104857600** bytes (100 MiB). Enforcement must reject before unbounded buffering (capped streaming read).

### Accepted V1 extensions and MIME types

| Extension(s) | Required MIME type |
|---|---|
| `.pdf` | `application/pdf` |
| `.docx` | `application/vnd.openxmlformats-officedocument.wordprocessingml.document` |
| `.xlsx` | `application/vnd.openxmlformats-officedocument.spreadsheetml.sheet` |
| `.pptx` | `application/vnd.openxmlformats-officedocument.presentationml.presentation` |
| `.txt` | `text/plain` |
| `.csv` | `text/csv` |
| `.jpg`, `.jpeg` | `image/jpeg` |
| `.png` | `image/png` |
| `.webp` | `image/webp` |

Comparison is case-insensitive for extensions; MIME types are normalized to lowercase type/subtype without parameters.

### Explicitly excluded in V1

Executables; scripts; macro-enabled Office documents (e.g. `.docm`, `.xlsm`, `.pptm`); archives (including `.zip`); SVG; audio; video; GIF; unknown/unapproved extensions and content types.

### Validation requirements

- Non-empty content
- Bounded sanitized original filename (max 255; no path separators, no `.`/`..` alone, no control characters)
- Extension present and on the allow-list
- Extension/content-type agreement per table above
- Signature/magic-byte validation where applicable (PDF, JPEG, PNG, WebP, OOXML/ZIP local header for Office Open XML)
- SHA-256 integrity calculation (lowercase hex, 64 chars) stored on `stored_file_objects` only
- Exact 100 MiB enforcement

An empty allow-list must never be treated as “allow everything.”

### Text limits

| Field | Max |
|---|---|
| `original_file_name` | 255 |
| `display_name` | 255 |
| `description` | 4000 |

Display name and description use the Profiles/Calendar canonical edge-trim alphabet (`U+0020`, `U+0009`, `U+000A`, `U+000D`) before length checks. Empty display name after trim is rejected (fallback to validated original filename when upload omits displayName). Empty description after trim stores NULL.

---

## FR-7 — Malware scanning

- Schema retains bounded `scan_status`: `Pending`, `Clean`, `Infected`, `Failed`.
- Development may use a clean-result scanner **only** when explicitly enabled in Development configuration.
- Production fails closed unless a real scanner is configured (**503** when unavailable).
- A file is not downloadable unless its stored object is `Clean`.
- Rejected/not-clean uploads must not become visible repository versions (no logical file / version commit).
- `scanned_at` is NULL iff status is `Pending`; non-Pending requires non-NULL `scanned_at`.

---

## FR-8 — Physical schema

Schema: `internal`. UUID primary keys. UTC `timestamptz`. UUID logical-file concurrency. RESTRICT FKs. Named constraints/indexes only.

### `internal.stored_file_objects`

**Sole write owner:** File Storage foundation.

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `blob_container` | `varchar(63)` | NO | Opaque storage root/container label; never a public URL |
| `blob_key` | `varchar(1024)` | NO | Opaque server-generated object key |
| `content_type` | `varchar(255)` | NO | Normalized allow-listed MIME type |
| `size_bytes` | `bigint` | NO | `1 .. 104857600` |
| `sha256_hash` | `char(64)` | NO | Lowercase hex SHA-256 |
| `scan_status` | `varchar(16)` | NO | `Pending`, `Clean`, `Infected`, or `Failed` |
| `scanned_at` | `timestamptz` | YES | NULL iff `Pending` |
| `created_at` | `timestamptz` | NO | UTC |

PostgreSQL does **not** store file bytes. Tracked hard deletes of stored objects are prohibited in normal application paths; orphan cleanup is an operational concern after compensation failure.

### `internal.repository_files`

**Sole write owner:** Files Repository.

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `display_name` | `varchar(255)` | NO | Nonempty after canonical trim |
| `description` | `varchar(4000)` | YES | NULL or nonempty after canonical trim |
| `owner_employee_id` | `uuid` | NO | Original uploader; immutable; FK → `employees.id` Restrict |
| `current_version_id` | `uuid` | NO | Points to a version of **this** file |
| `created_at` | `timestamptz` | NO | UTC |
| `updated_at` | `timestamptz` | NO | `updated_at >= created_at` |
| `archived_at` | `timestamptz` | YES | Paired with archive actor |
| `archived_by_employee_id` | `uuid` | YES | FK → `employees.id` Restrict; paired with `archived_at` |
| `row_version` | `uuid` | NO | Optimistic concurrency token |

**No** visibility columns in V1.

### `internal.repository_file_versions`

**Sole write owner:** Files Repository. Rows are **immutable** after insert (DbContext rejects Modified/Deleted).

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `repository_file_id` | `uuid` | NO | FK → `repository_files.id` Restrict |
| `version_number` | `integer` | NO | `> 0`; unique per logical file |
| `stored_file_object_id` | `uuid` | NO | FK → `stored_file_objects.id` Restrict; **UNIQUE** (one version per stored object) |
| `original_file_name` | `varchar(255)` | NO | Nonempty sanitized original name |
| `uploaded_by_employee_id` | `uuid` | NO | FK → `employees.id` Restrict |
| `uploaded_at` | `timestamptz` | NO | UTC |

Alternate key: (`repository_file_id`, `id`) to support the current-version composite FK.

### `internal.repository_file_access_audit_events`

**Sole write owner:** Files Repository. Rows are **append-only** (DbContext rejects Modified/Deleted).

| Column | PostgreSQL type | Null | Rule |
|---|---|---|---|
| `id` | `uuid` | NO | PK |
| `repository_file_id` | `uuid` | NO | FK → `repository_files.id` Restrict |
| `repository_file_version_id` | `uuid` | NO | FK → `repository_file_versions.id` Restrict |
| `actor_employee_id` | `uuid` | NO | FK → `employees.id` Restrict |
| `outcome` | `varchar(16)` | NO | `Succeeded`, `Denied`, `NotClean`, or `NotFound` |
| `correlation_id` | `uuid` | NO | Request correlation |
| `accessed_at` | `timestamptz` | NO | UTC |

Access-audit rules:

- Hidden/missing authorization probes must **not** create existence-revealing denial rows.
- `NotFound` applies when the caller was authorized for the logical/version record but the expected stored object is missing — not for a blind unknown-ID probe.
- `Denied` applies when an authorized archived-download rule fails (owner/CEO archived path) or equivalent authorized-but-denied download cases that do not reveal hidden IDs.
- Failed validation, stale concurrency, and idempotent no-ops do not create success Shared Audit events and do not create success access-audit rows.

---

## FR-9 — Exact constraints, indexes, and foreign keys

### Primary keys

- `pk_stored_file_objects`
- `pk_repository_files`
- `pk_repository_file_versions`
- `pk_repository_file_access_audit_events`

### CHECK constraints

| Name | Rule |
|---|---|
| `ck_stored_file_objects_size_bytes` | `size_bytes BETWEEN 1 AND 104857600` |
| `ck_stored_file_objects_content_type` | `length(btrim(content_type, E' \t\n\r')) BETWEEN 1 AND 255 AND position('/' in content_type) > 1` |
| `ck_stored_file_objects_container` | `length(btrim(blob_container, E' \t\n\r')) BETWEEN 3 AND 63` |
| `ck_stored_file_objects_blob_key` | `length(btrim(blob_key, E' \t\n\r')) BETWEEN 1 AND 1024` |
| `ck_stored_file_objects_sha256` | `sha256_hash ~ '^[0-9a-f]{64}$'` |
| `ck_stored_file_objects_scan_status` | `scan_status IN ('Pending', 'Clean', 'Infected', 'Failed')` |
| `ck_stored_file_objects_scan_pair` | `(scan_status = 'Pending' AND scanned_at IS NULL) OR (scan_status <> 'Pending' AND scanned_at IS NOT NULL)` |
| `ck_repository_files_display_name` | `display_name = btrim(display_name, E' \t\n\r') AND char_length(display_name) BETWEEN 1 AND 255` |
| `ck_repository_files_description` | `description IS NULL OR (description = btrim(description, E' \t\n\r') AND char_length(description) BETWEEN 1 AND 4000)` |
| `ck_repository_files_archive_pair` | `(archived_at IS NULL AND archived_by_employee_id IS NULL) OR (archived_at IS NOT NULL AND archived_by_employee_id IS NOT NULL)` |
| `ck_repository_files_timestamp_chronology` | `updated_at >= created_at AND (archived_at IS NULL OR archived_at >= created_at) AND (archived_at IS NULL OR updated_at >= archived_at)` |
| `ck_repository_file_versions_number` | `version_number > 0` |
| `ck_repository_file_versions_original_name` | `length(btrim(original_file_name, E' \t\n\r')) BETWEEN 1 AND 255` |
| `ck_repository_file_access_audit_outcome` | `outcome IN ('Succeeded', 'Denied', 'NotClean', 'NotFound')` |

Application-owned coherence: allow-listed MIME/extension pairs; magic-byte checks; current version must be Clean before download; no visibility columns.

### Unique and supporting indexes

| Name | Definition |
|---|---|
| `ak_repository_file_versions_file_id` | UNIQUE (`repository_file_id`, `id`) — alternate key for current-version FK |
| `ux_repository_file_versions_number` | UNIQUE (`repository_file_id`, `version_number`) |
| `ux_repository_file_versions_stored_object` | UNIQUE (`stored_file_object_id`) — prevents silent sharing across versions |
| `ix_repository_files_archived_at_updated_at` | (`archived_at`, `updated_at` DESC) — list support |
| `ix_repository_files_owner_archived_at` | (`owner_employee_id`, `archived_at`) — owner archive inclusion |
| `ix_repository_file_versions_file_uploaded_at` | (`repository_file_id`, `uploaded_at`) |
| `ix_repository_file_access_audit_file_accessed_at` | (`repository_file_id`, `accessed_at`) |
| `ix_repository_file_access_audit_actor_accessed_at` | (`actor_employee_id`, `accessed_at`) |
| `ix_stored_file_objects_sha256_hash` | (`sha256_hash`) — integrity/duplicate detection support |

EF FK supporting indexes (ratified when required by EF conventions for Restrict FKs without duplicating unique indexes):

| Name | Definition |
|---|---|
| `ix_repository_files_archived_by_employee_id` | (`archived_by_employee_id`) |
| `ix_repository_file_versions_uploaded_by_employee_id` | (`uploaded_by_employee_id`) |
| `ix_repository_file_access_audit_version_id` | (`repository_file_version_id`) |

No unnecessary database-generated FK indexes outside this inventory. Do not add a separate non-unique index on `repository_files.owner_employee_id` beyond `ix_repository_files_owner_archived_at`. Do not add a non-unique index on `stored_file_object_id` beyond the unique constraint.

### Foreign keys

Every FK uses **ON DELETE RESTRICT / NO ACTION**.

| Name | From → To | Owner |
|---|---|---|
| `fk_repository_files_owner` | `repository_files.owner_employee_id` → `employees.id` | Central cross-module |
| `fk_repository_files_archived_by` | `repository_files.archived_by_employee_id` → `employees.id` | Central cross-module |
| `fk_repository_files_current_version` | (`repository_files.id`, `repository_files.current_version_id`) → (`repository_file_versions.repository_file_id`, `repository_file_versions.id`) | Files Repository contributor |
| `fk_repository_file_versions_file` | `repository_file_versions.repository_file_id` → `repository_files.id` | Files Repository contributor |
| `fk_repository_file_versions_stored_object` | `repository_file_versions.stored_file_object_id` → `stored_file_objects.id` | Central cross-module (Files Repository ↔ File Storage) |
| `fk_repository_file_versions_uploaded_by` | `repository_file_versions.uploaded_by_employee_id` → `employees.id` | Central cross-module |
| `fk_repository_file_access_audit_file` | `repository_file_access_audit_events.repository_file_id` → `repository_files.id` | Files Repository contributor |
| `fk_repository_file_access_audit_version` | `repository_file_access_audit_events.repository_file_version_id` → `repository_file_versions.id` | Files Repository contributor |
| `fk_repository_file_access_audit_actor` | `repository_file_access_audit_events.actor_employee_id` → `employees.id` | Central cross-module |

The current-version composite FK is mandatory so application convention alone cannot point `current_version_id` at another file’s version.

Insert ordering note: creating a logical file with version 1 requires a deferred constraint pattern or two-phase insert consistent with EF (insert version + file in one transaction with the composite relationship configured as in the donor’s alternate-key approach). Implementation must keep both rows committed together.

---

## FR-10 — Shared Audit privacy

All Files Repository Shared Audit events use:

- `module_code = FilesRepository`
- `resource_type = RepositoryFile`
- Snapshot schema version `1` for successful events with snapshots
- Denial events use null before/after snapshots and null schema version

### Success action codes

| Action | When |
|---|---|
| `FileUploaded` | New logical file + version 1 committed |
| `FileMetadataUpdated` | Successful PATCH rename/description |
| `FileReplaced` | New version committed |
| `FileArchived` | Archive metadata set |
| `FileRestored` | Archive metadata cleared |

### Visible-denial action codes

| Action | When |
|---|---|
| `FileManageDenied` | Visible **active** file; active non-owner/non-CEO mutation attempt |

`FileUploadDenied` is **not** part of V1.

### Allowed snapshot fields

Logical and version UUIDs; owner/actor employee UUIDs; version number/count; byte size; approved normalized content type; scan/lifecycle state codes; archive attribution/timestamps; boolean `has_description`; bounded changed-field identifiers; `snapshot_schema_version`.

### Forbidden snapshot content

File bytes or extracted content; display names; descriptions; original filenames; SHA-256 values; storage provider/container/key; filesystem paths; URLs or SAS values; identity subjects; employee names/contact information; malware payload details.

The integrity hash remains on `stored_file_objects` and is excluded from Shared Audit and ordinary list/detail responses.

### No-audit outcomes

- Hidden indistinguishable **404** probes
- Validation failures and **413**
- Stale **409** concurrency conflicts
- Idempotent archive/restore no-ops
- Identity-boundary **401**/**403**

Successful mutation and Shared Audit append commit in the same database transaction.

---

## FR-11 — Migration policy

Approved additive order:

1. `20260903050237_InitialInternalFoundation` (implemented; do not modify)
2. `20260908212048_AddSharedAuditFoundation` (implemented; do not modify)
3. `20260908212823_AddEmployeeProfiles` (implemented; do not modify)
4. `20260909194410_AddCalendarEntries` (implemented; do not modify)
5. `20260910165614_AddMeetingDetails` (implemented; do not modify)
6. `20260918202831_AddVendorDirectory` (implemented; do not modify)
7. `20260920005925_AddTaskManagement` (implemented; do not modify)
8. `20260920151313_AddFilesRepository` (implemented; do not modify migrations 1–7) — `stored_file_objects`, `repository_files`, `repository_file_versions`, `repository_file_access_audit_events`

Inventory: **8 / 8 / 1 / 1 / 1**. Migrations 1–7 and their designers remain byte-for-byte unchanged.

---

## Owner decision inventory

| ID | Topic |
|---|---|
| FR-1 | Four-project FilesRepository module; File Storage ownership of `stored_file_objects`; central Persistence boundaries |
| FR-2 | Company-wide active-employee view/upload/download; uploader/CEO manage; archive inclusion rules; disclosure |
| FR-3 | Route group, endpoints, pagination, multipart/JSON contracts, status codes |
| FR-4 | Versioning, UUID concurrency, archive/restore idempotency |
| FR-5 | Storage providers, keys, streaming, compensation |
| FR-6 | 100 MiB ceiling and explicit allow-list |
| FR-7 | Scan-status model and fail-closed production scanning |
| FR-8 | Four-table physical schema |
| FR-9 | Exact CHECK, PK, unique, index, and FK names |
| FR-10 | Shared Audit vs access-audit split and privacy |
| FR-11 | Eighth migration slot `AddFilesRepository`; migrations 1–7 frozen |

**This record is Accepted / owner-ratified. Authoritative documentation is ready. Backend is implemented. Automated validation is complete. Manual acceptance pending.**
