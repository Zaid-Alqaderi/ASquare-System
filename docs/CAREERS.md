# Features 2–3 — Careers and Career Applications

## Feature 2: career opportunity management

Administration and CEO may manage opportunities. Required capability: `CareerOpportunity.Manage`.

### Existing public model

`CareerOpportunity` already contains:

- `Id`, `DepartmentId`
- `Title`, globally unique kebab-case `Slug`
- `Summary`, `Description`
- `EngagementType`: `internship`, `full-time`, `part-time`, or `contract`
- `Status`: `Draft`, `Open`, `Closed`, or `Archived`
- `PublishedAt`, optional `Deadline`, `DisplayOrder`
- Ordered `OpportunitySkill` rows
- `CreatedAt`, `UpdatedAt`

Public list/detail endpoints return only published/open and deadline-valid opportunities according to the existing query behavior.

### Internal management operations

- List all opportunities, including Draft/Closed/Archived.
- Create Draft under an existing non-archived Department.
- Edit fields and replace the ordered skill list using optimistic concurrency.
- Open/publish a complete Draft.
- Close an Open opportunity without deleting applications.
- Reopen a Closed opportunity only when its deadline is future or null.
- Archive a non-Open opportunity.
- Never physically delete an opportunity with submission references.

### Validation defaults

- `title`: required, normalized, 1–160 characters.
- `slug`: required, lowercase kebab-case, 1–100 characters, globally unique.
- `summary`: required, maximum 500 characters.
- `description`: required normalized plain text; lock an application maximum before implementation rather than leaving the public write unbounded.
- `engagementType`: exact existing allowlist.
- `deadline`: UTC instant, future when opening.
- `displayOrder`: nonnegative.
- Skills: normalized nonempty strings, no duplicates after case-insensitive normalization, deterministic order.

Add `row_version bigint NOT NULL DEFAULT 0` and append-only opportunity audit events in an incremental migration before enabling concurrent authoring. The audit event records actor tenant/object IDs, operation, version before/after, timestamp, and correlation ID. Do not rewrite the existing migration.

## Feature 3: career application inbox

Head, Administration, and CEO may access the feature, subject to Department scope. Base capability: `CareerApplication.Read`.

### Existing submission fields

The public acceptance flow already captures:

- Opportunity and Department IDs
- Public reference code
- Applicant full name and normalized email
- Optional cover note
- Privacy consent timestamp and immutable policy version
- Submission security status and optional business status
- Submitted/created timestamps
- Exactly one CV metadata row and private quarantine storage key
- Idempotency/fingerprint data and status history foundation

### Visibility rules

- Only submission-level `Clean` records with non-null business status enter the business inbox.
- `PendingScan`, `SecurityRejected`, and `ScanFailed` records are not visible to ordinary business reviewers.
- Department scope is derived from trusted actor mappings, never a client-supplied unrestricted filter.
- Exact reference-code search is allowed. Name/email/free-text search and mass export are excluded from MVP.

### CV access

- Exactly one CV is required by the public endpoint.
- Allowed types: `.pdf` and `.docx`.
- Maximum size: 10,000,000 bytes.
- Only a Clean CV may be downloaded.
- Internal API rechecks scope and security state, streams with safe attachment disposition and `no-store`, and writes an audit event.
- Never return a Blob URL, SAS, account/container name, or storage key.

### Workflow

Preserve upstream D-18 career statuses and transitions:

```text
Submitted -> UnderReview -> Shortlisted -> Accepted
     |            |             |
     +----------> Rejected <-----+
```

- `Accepted` and `Rejected` are terminal at launch.
- Final accept/reject requires `CareerDecisionManager` in the exact Department scope.
- Reviewer transitions require `CareerReviewer` or matching Decision Manager.
- Rejection uses the D-18 reason-code allowlist.
- Every transition requires `expectedVersion` and `operationId`, atomically increments `workflow_version`, and appends history.

Feature visibility alone does not grant transition authority; see [RBAC.md](RBAC.md).

## Acceptance criteria

- Published opportunities appear through the unchanged public contract.
- Draft/Closed/Archived opportunities do not appear publicly.
- Slug/status/deadline and Department constraints are database-backed where practical.
- Scoped users can page/filter inbox records without cross-Department leakage.
- Non-Clean CVs cannot be listed as downloadable or streamed.
- Stale and duplicate transitions do not create partial or duplicate history.
- Overposting, stored-XSS/plain-text, IDOR, unsafe file access, enumeration, and resource-exhaustion negative tests pass as specified in [TESTING.md](TESTING.md).
