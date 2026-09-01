# A.Square Internal System — Files Repository

## Document status

Approved Requirements Wave 4, including the file-visibility extension. This standalone document combines the Files Repository requirements, visibility rules, and logical data model.

## 1. Purpose

The Files Repository is a normal company-wide repository. Visibility is assigned per logical file; the repository is not divided into separate department repositories.

## 2. Core requirements

1. Every active employee may upload, view, and download files they are authorized to access.
2. Only the original uploader and CEO may rename, replace, archive, or restore a file.
3. Visibility never grants management authority.
4. Archived files are hidden from normal lists and remain available only through authorized archive filtering.
5. Deactivation immediately removes repository access while preserving history.
6. File bytes are stored in private Azure Blob Storage; PostgreSQL stores metadata, storage keys, uploader attribution, versions, and audit history.
7. Uploads enforce file-type and size restrictions and are scanned before availability.
8. Replacing a file creates a new version and preserves previous versions.
9. Upload, download, replacement, archive, and other sensitive actions are audited.

## 3. Visibility scopes

Each upload must select exactly one scope.

| Scope | View/download rule | Department association |
| --- | --- | --- |
| `Everyone` | All active employees. | Always `null`. |
| `Department` | Active employees belonging to the file's associated department. | Required and resolved from the uploader's current authoritative membership. |
| `AdministrationCommittee` | Active Administration Committee members and CEO. | Always `null`. |
| `CEOOnly` | CEO only. | Always `null`. |

The client cannot provide a department ID for `Department` visibility. The backend resolves the uploader's active department membership from the database.

## 4. Visibility authorization

The authorization chain is:

```text
Authenticated external subject
        ↓
Local employee identity link
        ↓
Active employee check
        ↓
Database-backed department, role, and committee membership
        ↓
File visibility authorization
        ↓
Optional department filter
        ↓
Authorized result
```

The following are never trusted from the client: employee ID, department ID, role, committee membership, or CEO status.

Department filtering is only a narrowing filter. The effective query is:

```text
AuthorizedFiles AND RequestedDepartmentFilter
```

An `Everyone` file with no persisted department association is not included when a department filter is requested.

## 5. File operations

### Upload

The multipart request contains:

| Field | Rule |
| --- | --- |
| `file` | Required file content. |
| `displayName` | Optional user-facing name. |
| `description` | Optional description. |
| `visibilityScope` | Required enum: `Everyone`, `Department`, `AdministrationCommittee`, or `CEOOnly`. |

For `Department`, the service persists the uploader's current department. For every other scope, the persisted department is `null`.

### Management

Uploader and CEO management rights remain unchanged. A committee member, department employee, or other viewer cannot modify a file merely because they can view it.

### Versioning

Visibility belongs to the logical repository file. Replacement creates a new immutable version while preserving the same visibility scope and department association. All versions inherit the file-level visibility policy.

### Archive behavior

Archived files remain subject to visibility authorization. Archive filtering must never reveal a file outside the requester's visibility scope.

## 6. API contract

| Method | Endpoint | Purpose |
| --- | --- | --- |
| `GET` | `/api/v1/files?includeArchived=false&departmentId={departmentId}` | List authorized files, optionally narrowed by department. |
| `GET` | `/api/v1/files/{repositoryFileId}?includeArchived=false` | Get authorized file metadata. |
| `GET` | `/api/v1/files/{repositoryFileId}/versions?includeArchived=false` | Get authorized immutable version history. |
| `POST` | `/api/v1/files` | Upload a file with required visibility scope. |
| `PATCH` | `/api/v1/files/{repositoryFileId}` | Rename or update description using row-version concurrency. |
| `POST` | `/api/v1/files/{repositoryFileId}/replace` | Create a replacement version. |
| `POST` | `/api/v1/files/{repositoryFileId}/archive` | Archive the logical file. |
| `POST` | `/api/v1/files/{repositoryFileId}/restore` | Restore the logical file. |
| `GET` | `/api/v1/files/{repositoryFileId}/download?versionId={versionId}` | Download an authorized clean version. |

File responses expose `visibilityScope` and `visibilityDepartmentId`. Unauthorized metadata and version requests do not expose restricted file existence.

## 7. Logical data model

### 7.1 `stored_file_objects`

Private Azure Blob metadata shared by Repository, Profiles, and Chat. PostgreSQL does not store file bytes.

| Column | Meaning and rule |
| --- | --- |
| `id` | Stored-object UUID. |
| `blob_container`, `blob_key` | Private storage coordinates; never public URLs. |
| `content_type`, `size_bytes` | Validated media type and size. |
| `sha256_hash` | Integrity and duplicate-detection hash. |
| `scan_status` | `Pending`, `Clean`, `Infected`, or `Failed`. |
| `scanned_at`, `created_at` | Scan completion and UTC upload timestamps. |

Only clean objects may be downloadable. Temporary access URLs are generated only after backend authorization and are not persisted.

### 7.2 `repository_files`

Logical company-wide file owned by its original uploader.

| Column | Meaning and rule |
| --- | --- |
| `id` | Repository-file UUID. |
| `display_name`, `description` | User-facing metadata. |
| `owner_employee_id` | Original uploader; unchanged by replacement. |
| `visibility_scope` | Persisted file visibility enum. |
| `visibility_department_id` | Nullable FK to `departments`; required only for `Department`. |
| `current_version_id` | Current immutable version. |
| `created_at`, `updated_at` | UTC record timestamps. |
| `archived_at`, `archived_by_employee_id` | Archive attribution. |
| `row_version` | Optimistic-concurrency token. |

The model enforces valid scope/department combinations and indexes department/archive and visibility/department/archive lookups.

### 7.3 `repository_file_versions`

Immutable version history. Each version references one stored Blob object and has a sequential number unique within its logical file.

| Column | Meaning and rule |
| --- | --- |
| `id` | Version UUID. |
| `repository_file_id` | Logical parent file. |
| `version_number` | Sequential number unique per file. |
| `stored_file_object_id` | Immutable Blob metadata object. |
| `original_file_name` | Original uploaded name. |
| `uploaded_by_employee_id`, `uploaded_at` | Version attribution and UTC timestamp. |

### 7.4 `repository_file_access_audit_events`

Append-only download/access audit without file bytes, URLs, or public Blob keys.

| Column | Meaning and rule |
| --- | --- |
| `id` | Audit UUID. |
| `repository_file_id`, `repository_file_version_id` | Requested logical file and version. |
| `actor_employee_id` | Requester. |
| `outcome` | `Succeeded`, `Denied`, `NotClean`, or `NotFound`. |
| `correlation_id`, `accessed_at` | Request identifier and UTC access time. |

## 8. Compatibility and migration

Visibility fields are nullable in the logical model only to represent pre-extension rows. A row with a null visibility scope fails closed for reads until an approved migration assigns an explicit scope.

No EF migration is included in this feature document or implementation stage.

