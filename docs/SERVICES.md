# Features 4–5 — Services and Service Requests

## Feature 4: service management

Administration and CEO may manage Services. Required capability: `Service.Manage`.

### Existing model

A Service belongs to one Department and already has:

- Stable `Id` and `DepartmentId`
- Per-Department unique lowercase kebab-case `Slug`
- Typed append-only Service revisions
- Active draft and paired published revision/event pointers
- Archive state and `row_version`
- Department-owned published Service catalog ordering

The public API exposes services through `GET /api/v1/services` and embedded Department detail services.

### Internal operations

- List all services for a Department, including draft/unpublished/archived roots.
- Create a stable root plus first immutable draft revision.
- Save a new immutable draft revision.
- Publish/unpublish/archive using expected-version concurrency.
- Restore a historical revision by creating a new draft.
- Reorder through a new Service catalog revision.
- Never move a Service to another Department in MVP; create a new root if the business later approves that behavior.
- Never physically delete a Service referenced by a request or publication history.

### Validation

- Department must exist and not be archived.
- Slug is 1–100 characters, lowercase kebab-case, unique within Department.
- Title/description use existing D-20 limits and plain-text rules.
- A published Service must have a complete revision and be present in the published catalog to appear in public ordered results.
- Public route keys and canonical Department slugs remain unchanged.

## Feature 5: service request inbox

Head, Administration, and CEO may access the feature, subject to Department scope. Base capability: `ServiceRequest.Read`.

### Existing request model

The public acceptance flow already captures:

- Department ID and optional Service ID
- Public reference code
- Requester name, normalized email, optional organization
- Request title, detailed description, optional preferred timeline
- Privacy consent timestamp and version
- Submission security state and optional business status
- Zero to five attachment metadata rows
- Idempotency/fingerprint data and status history foundation

A Department-only request is valid and persists a null Service ID. Internal DTOs must represent this without inventing an “Other” Service database row.

### Visibility and attachments

- Only submission-level `Clean` requests with non-null business status enter the business inbox.
- Department scope is mandatory.
- Exact reference-code search is allowed; name/email/free-text search and mass export are excluded.
- Allowed attachment extensions: `.pdf`, `.docx`, `.pptx`, `.xlsx`, `.png`, `.jpg`, `.jpeg`.
- Maximum: five attachments, 20,000,000 bytes each, 50,000,000 bytes total.
- Every download rechecks Clean status and scope, is streamed through the Internal API, uses `no-store`, and is audited.

### Workflow

Preserve upstream D-18 service-request behavior:

```text
Submitted -> InReview -> Accepted -> Closed
              |   ^
              v   |
        NeedsInformation

Submitted/InReview/NeedsInformation -> Rejected
```

- Persisted `Assigned` remains reserved and unreachable at launch.
- `Rejected` and `Closed` are terminal.
- Only `Accepted -> Closed` is a closure path.
- Reviewer and Decision Manager capabilities are Department-scoped.
- Required reason codes/notes follow D-18.
- `expectedVersion` and `operationId` are mandatory for transitions.

## Acceptance criteria

- Publishing a Service updates existing public Service/Department read contracts without draft leakage.
- A Department-only request renders correctly in the inbox.
- Cross-Department list/detail/download attempts fail closed.
- Non-Clean attachments never become downloadable.
- Attachment count, individual size, total size, extension/content agreement, and structural boundaries remain enforced by existing public intake.
- Status and history updates are atomic and concurrency-safe.
- Cross-scope IDOR, overposting, malicious-file boundary, non-Clean download, draft leakage, and unbounded-query negative tests pass as specified in [TESTING.md](TESTING.md).
