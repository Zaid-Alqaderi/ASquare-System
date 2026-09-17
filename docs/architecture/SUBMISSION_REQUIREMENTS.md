---
title: "Submission Requirements"
version: "12A"
status: "Target architecture locked — Checkpoint 12A production policies and selected providers locked; live verification and staging-finalized numbers remain"
scope: "Career applications, service requests, private files, notifications, and later public frontend integration"
authority: "Authoritative for submission target requirements; cross-reference only elsewhere"
---

# Submission Requirements

Authoritative target architecture for opportunity-specific career applications, structured service requests, private file handling, transactional notifications, and later frontend integration.

> **Current baseline:** Public-read content endpoints are shipped. Service slugs (**D-14**) are implemented on catalog/detail contracts. The Website owns the Submissions four-layer module and foundation persistence tables via `AddSubmissionFoundation`. **WP13** implements public submission acceptance routes with fail-closed production enablement. The Website protected inbox/workflow contract and Internal typed proxy are implemented; scan-result processing, receipt/email workers, storage-account live evidence, portal UI, and frontend forms remain **target or gated**. Service is optional on service requests.
>
> **This document:** Locked target architecture. Checkpoint 10A locked module/lifecycle/idempotency/limits. Checkpoint 12A locks privacy (**D-15**), selected providers/identity/network (**D-16**), runtime-control types (**D-17**), and launch workflow (**D-18**). Remaining items are live verification and staging-finalized numbers, not architecture incompleteness.
>
> **Internal boundary:** [`INTERNAL_SUBMISSION_SYSTEM.md`](INTERNAL_SUBMISSION_SYSTEM.md).

## 1. Document roles

| Layer | Meaning |
| ----- | ------- |
| Current implemented baseline | Public-read API, Service slugs, Website Submissions foundation, protected Website inbox/workflow contract, and Internal proxy |
| Locked target architecture | Owner-approved behavior to implement in later slices, including Checkpoint 12A policies and selected providers |
| Future implementation work | Scan-result processing, receipt/email workers, live storage-account evidence, portal UI, and frontend forms |
| Non-waivable production prerequisite | Control that cannot be removed or waived before applicable enablement |
| Live tenant/domain/provider verification gate | Selected architecture awaiting production evidence (domain, tenant, licenses, region, DNS) |
| Staging-finalized numerical tuning | Control type locked; exact numbers recorded from staging |
| Deferred feature requiring a future owner decision | Explicitly out of launch (phone, budget, assignment, reopen, correction, portal deletion) |

Do not describe workers, portal UI, live storage-account evidence, or frontend forms as implemented. The protected Website inbox/workflow contract and Internal proxy are implemented. Public acceptance routes remain fail-closed with production enablement switches false.

## 2. Current implemented baseline

Implemented today:

- `GET /api/v1/site`
- `GET /api/v1/departments`, `GET /api/v1/departments/{slug}` (embedded services include `slug`)
- `GET /api/v1/services` (includes service `slug`)
- `GET /api/v1/portfolio`
- `GET /api/v1/career-opportunities`, `GET /api/v1/career-opportunities/{slug}`
- Health endpoints and Host security-header/proxy-trust hardening
- Service slug schema via `AddServiceSlugs` (per-department unique `(department_id, slug)`, kebab CHECK, `ak_services_id_department_id`)
- Submissions four-layer module (`Modules/Submissions/{Domain,Application,Infrastructure,Api}`) with approved Infrastructure edges to Careers.Domain and Departments.Domain
- Submissions foundation tables via `AddSubmissionFoundation`: `career_applications`, `cv_files`, `service_requests`, `service_request_attachments`, `career_application_status_history`, `service_request_status_history`, `notification_outbox`

### Implemented but disabled in WP13

Public production enablement switches remain **false**. The following backend paths exist and are fail-closed until **D-18** launch verification:

- `GET /api/v1/submission-settings`
- Career Application and Service Request public acceptance (`POST /api/v1/career-opportunities/{slug}/applications`, `POST /api/v1/service-requests`)
- streaming multipart intake
- quarantine staging
- persistence of accepted Career Applications and Service Requests
- idempotency
- acceptance history/outbox rows
- bounded quarantine/spool reconcilers
- provider adapters and readiness logic (Turnstile Siteverify, Azure Blob quarantine adapter, in-process limiters)

Image intake inspection uses a dedicated ImageSharp configuration under the Six Labors Split License 1.0. A Square currently satisfies the under-USD-1-million annual-gross-revenue criterion; that threshold must be reassessed as revenue grows. Do not treat the package as an unconditional Apache-2.0 grant.

WP13 temp-spool bookkeeping is an instance-local SQLite ledger, not a filesystem walk and not an append-only index file. The spool root is `wp13-spool-v2` under the configured spool path and holds `spool.db`, the fixed-size `spool-locks` registry, and a `data/` directory of opaque spool directories. Each tracked spool owns one lock slot; that slot is fenced by a per-slot operating-system byte-range lock (`LockFileEx` on Windows, open file description locks on Linux) so slot ownership survives abnormal process exit, and ledger writes run under `BEGIN IMMEDIATE` so a second host process cannot interleave slot allocation or capacity accounting. Capacity ceilings (`MaxTrackedSpools`, `MaxTrackedFiles`, `MaxTrackedEntries`, `MaxReservedBytes`, `SqliteMaxPageCount`) and the free-space floor are enforced in the database and fail readiness closed rather than accepting uploads. Existing ledger identity is validated against a canonical `sqlite_schema` manifest before any mutation; pre-existing empty `spool.db` files are rejected unchanged rather than adopted. Linux OFD lock support is probed at bootstrap and unsupported or errno-classified infrastructure failures fail readiness closed. Quarantine reconciliation ambiguous outcomes abandon Blob leases, dispose the non-owning EF context/wrapper without rolling back the externally owned Npgsql transaction (UseTransaction / `transactionOwned: false`), convert the owned database transport to the cleanup supervisor without awaiting stalled transaction disposal, and issue zero Blob `ReleaseAsync` calls on that path. SQLite `max_page_count` is connection-local (not durable across reopen); it is applied and verified only after durable identity/schema/fingerprint checks succeed, and the configured ceiling remains part of the ledger fingerprint. Reconciliation reads bounded cleanup candidates from the ledger (`MaxCleanupRowsPerCycle`, `MaxFileEntriesPerSpoolPerCycle`) under a claim token with bounded retry backoff, then observes at most `MaxDirectoriesPerCycle` untracked entries under `data/`. An unknown or unregistered data-root entry is preserved, public readiness fails closed, and operator action is required; unknown entries are never adopted or deleted automatically. That preservation is distinct from known ledger-backed abandoned spool cleanup, which may delete only tracked rows after the abandonment cutoff, a current claim, and a successful final CAS. Finite Blob leases are released under an independent total cleanup budget with no long Azure retry; if release cannot finish in time the lease is abandoned to expire.

Ledger packages: `Microsoft.Data.Sqlite` (MIT), `SQLitePCLRaw` (Apache-2.0), and the bundled SQLite engine (public domain). No PDF parsing package is introduced; PdfPig/UglyToad remain absent (**D-19**).

### Still unimplemented or unverified

- live Azure resources and deployment evidence
- Defender/scanner
- scan-result processing
- clean promotion
- email worker/delivery
- general retention/DSR tooling
- frontend forms
- Production enablement

Explicitly **not** implemented:

- Blob scan-result processing, receipt/email workers, and portal UI (**D-16**/**D-18** selected; API contract and Internal proxy implemented)
- Frontend wiring of `/careers/[slug]/apply` or `/start-project` to a live API

**WP13 implemented (backend; production enablement switches remain false):**

- `GET /api/v1/submission-settings`
- `POST /api/v1/service-requests`
- `POST /api/v1/career-opportunities/{slug}/applications`
- Fail-closed readiness, Turnstile, limiters, streaming multipart, Blob quarantine staging, idempotency, acceptance outbox rows
- Aged quarantine-orphan reconciliation and local temp-spool reconciliation (provider-neutral; no cleanup ledger migration)

## 3. Shared scalar field normalization

These rules apply equally to **Career Application** and **Service Request** scalar text inputs. Field-specific bounds remain in §4 and §5. Cross-reference this section from every field table.

1. All scalar text inputs use their documented field-specific bounds.
2. Outer whitespace is trimmed.
3. Optional values that become blank after trimming normalize to `null`.
4. Required values that become blank after trimming are rejected.
5. Plain-text fields reject markup where markup is not explicitly supported.
6. Control characters are rejected except normalized line breaks in approved multiline fields (cover note; detailed description; and any later approved multiline fields).
7. Multiline line endings normalize consistently before persistence and fingerprinting.
8. Inputs are never silently truncated.
9. The exact normalized values persisted by the server are also used by the canonical idempotency fingerprint (§8).
10. Frontend validation is advisory; API validation is authoritative.
11. Email, phone, slugs, filenames, and multiline fields may have additional field-specific normalization rules beyond this shared baseline.

Approved multiline fields today: cover note (career); detailed description (service request).

## 4. Public career applications

### 4.1 Business rules

- Applications must be tied to a real, published, currently open opportunity at server acceptance time.
- No spontaneous or general career applications.
- No public applicant accounts.
- Opportunity closure after page load returns a safe conflict and must not accept an application or retain a CV.

### 4.2 Fields and bounds

| Field | Requirement | Bound |
| ----- | ----------- | ----- |
| Opportunity | Required via route slug | Canonical kebab-case slug |
| Full name | Required | 2–100 trimmed characters |
| Email | Required | Maximum 254 |
| Privacy/processing consent | Required | Unchecked checkbox; link to `/privacy`; not marketing consent. Persist `true`, UTC `privacy_consent_at`, and `privacy_policy_version`. Exact Career copy (**D-15**): *I have read the Privacy Notice and consent to A Square collecting and processing the information and CV I submit to evaluate my application for this opportunity and contact me about it.* |
| Exactly one CV | Required | See §6 |
| Phone | Omitted at launch | Column may exist; field disabled/absent until a future owner decision (**D-17**) |
| Cover note | Optional | Maximum 2,000 |

Do **not** collect LinkedIn, portfolio URL, salary, address, date of birth, national ID, photo, or other applicant data unless separately approved later.

Shared scalar normalization for these fields: §3.

### 4.3 Public API route

```text
POST /api/v1/career-opportunities/{slug}/applications
```

- Content type: `multipart/form-data`
- Required headers (both; transport contract §8.1):
  - `Idempotency-Key`
  - `X-ASQ-Turnstile-Token` (exactly one value, maximum 2,048 characters, header-only; a multipart field does not satisfy the requirement; never logged)
- Retries use the same UUIDv4 `Idempotency-Key` and a fresh `X-ASQ-Turnstile-Token` value
- The earlier deferred `POST /api/v1/career-applications` target is **retired**
- Success: `201 Created` with only `referenceCode`, `submittedAt`, and a safe receipt message (§7.2)
- No public `Location` or lookup URL

## 5. Public service requests

### 5.1 Fields and bounds

| Field | Requirement | Bound |
| ----- | ----------- | ----- |
| Requester name | Required | 2–100 trimmed characters |
| Email | Required | Maximum 254 |
| Department | Required; published department by slug | Canonical kebab-case |
| Request title | Required | 5–160 trimmed characters |
| Detailed description | Required | 20–4,000 |
| Privacy/processing consent | Required | Unchecked checkbox; link to `/privacy`; not marketing consent. Persist `true`, UTC `privacy_consent_at`, and `privacy_policy_version`. Exact Service Request copy (**D-15**): *I have read the Privacy Notice and consent to A Square collecting and processing the information and files I submit to evaluate and respond to my service request and contact me about it.* |
| Organization | Optional | Maximum 150 |
| Phone | Omitted at launch | Column may exist; field disabled/absent until a future owner decision (**D-17**) |
| Specific Service | Optional; published service by slug within department | Per-department kebab-case slug (**D-14**) |
| Preferred timeline | Optional | Maximum 200 |
| Budget range | Omitted at launch | Column may exist; field disabled/absent until an owner-approved allowlist (**D-17**). Do not accept ungoverned free text. Locked max length (100) remains the defensive bound if later enabled. |
| Attachments | Optional | §6 |

Do not add fields beyond this set. Phone-format and budget-range allowlists are **deferred features requiring a future owner decision** (**D-17**). Shared scalar normalization: §3.

### 5.2 Public API route

```text
POST /api/v1/service-requests
```

- Content type: `multipart/form-data`
- Required headers (both; transport contract §8.1):
  - `Idempotency-Key`
  - `X-ASQ-Turnstile-Token` (exactly one value, maximum 2,048 characters, header-only; a multipart field does not satisfy the requirement; never logged)
- Retries use the same UUIDv4 `Idempotency-Key` and a fresh `X-ASQ-Turnstile-Token` value
- Public identity: `departmentSlug` plus optional `serviceSlug` (never internal IDs or mutable titles)
- Unpublished, unknown, alias, case-variant, or mismatched Department/Service selection returns a safe conflict
- Database enforces `(service_id, department_id)` composite pairing when a Service is selected (**D-14** / [`DATA_MODEL.md`](DATA_MODEL.md))

### 5.3 Zero-attachment service requests

When no attachments are supplied:

- No malware scan is required
- Durable acceptance creates security state `Clean` and `business_status = Submitted` in the same transaction
- The transaction may create both submitter-receipt and staff-review outbox events
- API still returns the same `201 Created` response shape

## 6. Exact file limits and validation

### 6.1 Decimal MB constants (locked)

Display as `10 MB`, `20 MB`, and `50 MB`. Enforce these exact byte constants everywhere (settings, API, streaming, schema, tests). Do **not** call these MiB.

| Limit | Display | Exact bytes |
| ----- | ------- | ----------- |
| Career CV maximum | 10 MB | `10,000,000` |
| Service attachment per file | 20 MB | `20,000,000` |
| Service request total attachments | 50 MB | `50,000,000` |
| Service attachment count | five files | `5` |

- The `50,000,000` aggregate counts file-content bytes only
- Multipart framing and scalar-field overhead are excluded from that total
- A future HTTP request-body limit must allow bounded multipart overhead above file-content limits while remaining strictly bounded
- Exact transport-overhead allowance is an implementation/configuration calculation derived from the multipart contract; do not invent it here

### 6.2 Allowed and prohibited formats

Career CV: PDF, DOCX.

Service attachments: PDF, DOCX, PPTX, XLSX, PNG, JPG/JPEG.

Prohibited: arbitrary ZIP archives, executables, scripts, HTML, SVG, macro-enabled Office formats.

### 6.3 OOXML validation (DOCX, PPTX, XLSX)

Before a file can become Clean, require all of:

1. Allowed extension matches the expected document family
2. ZIP container signature is present
3. Package opens as a structurally valid OOXML package
4. `[Content_Types].xml` exists and is valid
5. Required package relationships and expected root document/workbook/presentation parts exist
6. Declared content types match the allowed non-macro-enabled format
7. Macro-enabled parts/content types are rejected
8. Encrypted/password-protected packages are rejected unless a later separately approved policy supports them
9. Malformed, truncated, nested-abuse, decompression-bomb, excessive-entry, or unsafe-path packages are rejected
10. Exact compressed upload size is enforced
11. Bounded inspection prevents uncontrolled decompression/resource consumption
12. SHA-256 is calculated
13. Malware scanning returns Clean

An arbitrary ZIP renamed to `.docx`, `.pptx`, or `.xlsx` must never pass. Library/provider selection remains deferred; behavior is normative.

### 6.4 PDF, PNG, and JPEG validation

Require coherent validation including:

- Extension consistency with the declared family
- Detected signature/type
- Exact size within limits
- SHA-256 checksum
- Safe structural parsing where appropriate
- Malware result Clean before reviewer access

**PDF intake (WP13, D-19)** is minimal and bounded. Intake performs only: allowed `.pdf` extension; exact per-file and aggregate streaming byte limits; an exact byte-zero header of `%PDF-1.0` through `%PDF-1.7` or `%PDF-2.0` followed by `LF` or `CRLF` (BOM and bare `CR` rejected); a bounded tail window of at most 65,536 bytes whose final `%%EOF` is followed only by permitted PDF whitespace; asynchronous incremental SHA-256 in the streaming/spool path; a server-assigned `application/pdf`; cancellation and inspection-deadline enforcement; private quarantine staging; and durable `PendingScan`.

Intake must **not** parse or claim xref tables or streams, trailers, `/Prev`, `/XRefStm`, catalogs, page trees, object streams, rendering or script/action safety, absence of encryption, absence of malware, or general structural validity. Obviously malformed envelope input (bad or missing header, missing or non-terminal `%%EOF`, disallowed trailing bytes, size overrun, cancellation) is rejected before durable acceptance. An envelope-valid encrypted PDF is accepted into `PendingScan` with no safety claim; encryption determination belongs to the later validator below.

Clean is a separate, later authority and requires **both** Microsoft Defender for Storage malware approval and a resource-isolated post-upload structural/policy validator (**D-16**, **D-19**). That validator runs in its own worker/process, never as a custom parser inside the public API. Both remain **target but not yet implemented**.

### 6.5 Untrusted client metadata

Browser-provided filenames and Content-Type values are untrusted. Files are streamed and hashed; do not retain entire files in application memory. Application inspection therefore uses bounded windows and bounded buffers over seekable spool streams; it must not allocate or copy a complete uploaded file. Generated opaque storage keys only. PostgreSQL stores metadata; private Azure Blob stores bytes in `submission-quarantine` then, after Clean, `submission-clean` (**D-16**). Anonymous Blob access is disabled. Shared Key is disabled. Managed identity authorizes application storage access. Topology is locked; the storage account itself is **target but not yet implemented**.

## 7. Durable acceptance, scanning, and notifications

### 7.1 Before durable acceptance (request-processing phase)

`Received` describes in-flight request processing only. It is **not** a durable database status.

Normative order (**D-17**; common prefix, then route-specific processing):

Common prefix for both public POSTs:

1. Validate HTTP method, media type, declared multipart envelope/boundary, `Idempotency-Key` syntax, and `X-ASQ-Turnstile-Token` syntax.
2. Acquire global, endpoint, and upload-concurrency permits.
3. Call Siteverify and validate success, hostname, action, token age, and duplicate/expiry outcome.

**Career Application** after Siteverify (opportunity slug is in the URL):

4. Perform safe opportunity and idempotency reads.
5. Reject an unavailable/non-applicable opportunity without reading the multipart body when the locked conflict contract applies.
6. Stream the bounded multipart body to secure transient spool storage.
7. Normalize fields, inspect the CV, calculate checksum and canonical fingerprint, and resolve idempotent replay/conflict.
8. Stage the validated CV in Blob quarantine.
9. Atomically commit the Career Application, CV metadata, required current-model history, and receipt outbox row.
10. Return `201` or the safe idempotent replay receipt.

**Service Request** after Siteverify (`departmentSlug` and optional `serviceSlug` are multipart scalars):

4. A safe idempotency lookup may occur; replay/conflict cannot be decided before the canonical fingerprint exists.
5. Stream the bounded multipart body to secure transient spool storage. Requester-controlled part order is supported; do not require scalar-first parts.
6. Normalize `departmentSlug`, optional `serviceSlug`, and all other fields.
7. Perform safe Department and optional Service reads and enforce consistency. Service remains optional; omitted/whitespace `serviceSlug` persists `ServiceId = NULL`.
8. Reject an invalid/stale/mismatched selection before Blob staging or database writes.
9. Inspect files, calculate checksums and the canonical fingerprint, then resolve idempotent replay/conflict.
10. Stage validated attachments in Blob quarantine. Zero-attachment requests never call Blob.
11. Atomically commit the Service Request, attachment metadata, required current-model history, and acceptance outbox rows.
12. Return `201` or the safe idempotent replay receipt.

Rules:

- No multipart body section may be consumed or staged before successful Siteverify.
- No Blob operation before successful Siteverify.
- No database write before successful Siteverify.
- Safe database selection/idempotency reads occur only after Siteverify.
- Career selection may be read before its body because the slug is in the URL.
- Service selection is read after bounded multipart streaming because its slugs are body fields; it is still validated before Blob staging or database writes.
- Rate/concurrency acquisition happens after syntax/envelope validation and before Siteverify.
- A replay still requires a fresh valid Turnstile token and complete fingerprint verification.
- If the request fails before database commit, attempt compensating deletion of staged objects.
- Scheduled orphan reconciliation handles failed cleanup or process termination.
- All rejected or completed requests clean transient spool files.

No flow may commit a storage key without requiring the corresponding durable private object.

### 7.2 Durable database acceptance and HTTP response

After all required staged uploads succeed, one PostgreSQL transaction creates:

- `CareerApplication` or `ServiceRequest`
- File metadata rows (when files exist)
- Security state `PendingScan` when files exist (or `Clean` for zero-attachment service requests — §5.3)
- `business_status = null` when files still require scanning
- Idempotency key and server-computed canonical fingerprint
- Unique reference code (§9)
- Submitter receipt-email outbox record
- Required initial audit/security metadata

After commit, return:

```text
201 Created
```

Body contains only:

- `referenceCode`
- `submittedAt`
- Safe receipt message stating the submission was received and remains subject to automated security checks

Do **not**:

- Provide a public `Location` or lookup URL
- Claim reviewers can already access the submission
- Expose internal IDs, storage keys, private URLs, checksums, scan details, reviewer details, or status history

### 7.3 Submitter confirmation email (locked timing)

- Branded submitter email is a **receipt confirmation**
- Queued in the durable-acceptance transaction
- May be delivered while scanning remains pending
- Wording: received and subject to security checks
- Contains no attachments, private URLs, sensitive request description, checksum, or internal status
- Provider failure does not roll back or duplicate the accepted submission
- Outbox retries independently

Provider, sender address, authentication mechanism, and DNS configuration are locked as architecture in **D-16** (ACS Email, `donotreply@notify.<company-domain>`, SPF/DKIM/DMARC). Exact company domain, Reply-To mailbox, and verified DNS state remain **live verification gates**. Outbox retry numbers are **D-17** staging-finalized.

### 7.4 Scan aggregation (files present)

```text
PendingScan
    ├── all required files Clean → Clean
    ├── any file Malicious       → SecurityRejected
    └── terminal scan failure    → ScanFailed
```

- Submission becomes `Clean` only when every required file is Clean
- One malicious attachment rejects the complete submission from reviewer access
- `ScanFailed` is not equivalent to Clean
- Retryable scanner/provider failures may remain `PendingScan` until the documented retry policy is exhausted
- Persisted `PendingScan` that exceeds the staging-approved maximum scan age **must** become `ScanFailed` (**D-15**; exact age is **D-17** staging-finalized; transition is non-waivable)
- Scanner callbacks/events and reconciliation workers must be idempotent
- Duplicate scan results must not duplicate state transitions or notifications
- No reviewer download or business review before submission-level Clean

### 7.5 Business-status initialization (locked)

- `business_status` is **nullable** before submission-level Clean
- When all files become Clean, set `business_status = Submitted`
- That transition and the staff-review notification outbox event occur in **one** PostgreSQL transaction
- `SecurityRejected` and `ScanFailed` keep `business_status = null`
- Security state and business state remain distinct

Career business workflow after `Submitted` (launch transitions **D-18**):

```text
Submitted → UnderReview → Shortlisted → Accepted/Rejected
```

`Submitted → Rejected` and `UnderReview → Rejected` are also allowed for `CareerDecisionManager`. `Accepted` and `Rejected` are terminal. No reopen.

Service-request business workflow after `Submitted` (launch transitions **D-18**):

```text
Submitted → InReview ⇄ NeedsInformation
Submitted → Rejected          (terminal)
InReview → Accepted | Rejected
NeedsInformation → Rejected   (terminal)
Accepted → Closed             (only closure path; Rejected is not closable)
```

`Assigned` remains a reserved persisted CHECK value and is **unreachable at launch**. Assignment is a **deferred feature**. `Rejected` is terminal. Only `Accepted → Closed`.

Additional transitions, reopen, terminal expansion, assignment, administrative correction, and portal deletion remain deferred (**D-18**).

### 7.6 Staff-notification timing (locked)

- No staff-review notification while scanning is pending
- Staff-review notification is created only when submission-level Clean and `business_status = Submitted` are established
- Staff email includes only safe reference information and an authenticated internal-system link
- Never contains an attachment or Blob URL
- Provider failure is retried through the outbox

### 7.7 Status history ownership

Separate append-only tables (no polymorphic owner):

- `career_application_status_history`
- `service_request_status_history`

Each row: own PK; concrete FK to owning aggregate; previous business status (nullable for initial transition); new business status; UTC timestamp; correlation/trace metadata where appropriate.

Foundation columns `reviewer_subject` and `reviewer_display_snapshot` exist via `AddSubmissionFoundation` (**already implemented foundation**) and are **not** sufficient for launch. The additive Website migrations `AddSubmissionWorkflowManagement`, `AddSubmissionWorkflowActorDisplayName`, and `AddSubmissionWorkflowAuditChecks` add the **D-18** target actor, reason, `operation_id`, version, and aggregate `workflow_version` fields. Never rewrite `AddSubmissionFoundation`.

Launch audit authority is Entra tenant ID, object ID, authorizing application role, scope-group ID, and Department ID (**D-16**, **D-18**). Display name/email are snapshots only. Concurrency uses `expectedVersion` / `workflow_version`, not HTTP ETag.

Rules:

- No polymorphic aggregate type/ID pair
- No unenforced owner reference
- Append-only; no cascade that silently destroys required audit history
- Security-scan state is distinct from reviewer business history
- Initial transition to `Submitted` is system-authored after Clean
- Later reviewer transitions identify the authenticated actor through the D-18 target columns
- Exact role permissions, reason codes, mapping tuple, and reopen/terminal rules: [`D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md). Assignment, reopen, administrative correction, and portal deletion are deferred.

## 8. Idempotency contract

### 8.1 Transport

Required headers on both public submission POST routes:

```text
Idempotency-Key: <UUIDv4>
X-ASQ-Turnstile-Token: <single value, max 2048 characters>
```

`Idempotency-Key`:

- Canonical UUID textual form
- Parsed and stored as PostgreSQL `uuid`
- Missing, malformed, nil, or non-v4 values → validation failure (`ASQ-VALIDATION`)
- Not authentication; do not log unnecessarily

`X-ASQ-Turnstile-Token` (**D-17**):

- Exactly one header value; maximum 2,048 characters
- Missing, empty, duplicated, malformed, or oversized → `ASQ-VALIDATION`
- A multipart form field does **not** satisfy the requirement
- Never log the value; redact in proxy, application, and telemetry configuration
- Production validates expected hostname and action (`career-application` or `service-request`)
- Retries reuse the same `Idempotency-Key` with a fresh `X-ASQ-Turnstile-Token` value

### 8.2 Server-owned fingerprint

The server computes the fingerprint. The browser does not submit or calculate it.

Fingerprint = SHA-256 over a versioned canonical representation of the validated, normalized request that will be persisted.

**Career application includes:** fingerprint schema/version; canonical opportunity route slug; normalized full name; normalized email; normalized optional cover note or null; consent value and privacy-policy version; CV normalized display filename; server-detected media type; exact size in bytes; CV SHA-256 checksum. Launch fingerprints do **not** include phone (**D-17** omitted field).

**Service request includes:** fingerprint schema/version; canonical Department slug; canonical optional Service slug or null; normalized requester name; normalized email; normalized organization or null; normalized title; normalized description; normalized timeline or null; consent value and privacy-policy version; every attachment’s normalized display filename, server-detected media type, exact size, and SHA-256 checksum. Launch fingerprints do **not** include phone or budget range (**D-17** omitted fields).

Optional blank values normalize to null after validation per §3. Normalize line endings consistently per §3.

Attachment multipart order is not business-significant. Treat attachments as a multiset and fingerprint a deterministic sort of:

```text
checksum + size + detected type + normalized filename
```

Preserve duplicate occurrences so two identical files remain distinguishable as a count of two.

### 8.3 Replay behavior

- Same key + same fingerprint → return originally stored `201` representation; create no new submission, file row, staged object, receipt email, or staff notification
- Same key + different fingerprint → `409 Conflict` / `ASQ-IDEMPOTENCY-CONFLICT`
- Database unique constraint is authoritative (**per submission aggregate table** — `career_applications.idempotency_key` and `service_requests.idempotency_key` are separately unique; there is no cross-type global idempotency registry in this design)
- Concurrent same-key requests are serialized by uniqueness/transaction behavior
- Losing concurrent request waits for winning outcome where feasible, then compares stored fingerprint
- If timeout/failure prevents safe determination → `503 ASQ-DEPENDENCY-UNAVAILABLE`; never guess success
- Redundant staged objects from a losing attempt are compensating-deleted or orphan-reconciled

### 8.4 Retention

The idempotency key and fingerprint remain with the submission record for the complete retention lifetime of that record. There is **no** separate shorter idempotency-expiration window. Submission retention durations, malicious-byte absolute 30-day ceiling, and 30-day non-terminal/inactivity alerts are locked in **D-15**.

Career Applications: if still non-terminal 30 calendar days after `submittedAt`, alert `CareerDecisionManager`. That alert does not change status or reset the 12-month deletion clock. An optional later pre-expiry alert is not the required 30-day control.

Service Requests: alert `ServiceRequestDecisionManager` after 30 calendar days without a persisted business-status transition, measuring the first period from `submittedAt`. A persisted business-status transition resets only this inactivity-alert clock. The deletion deadline remains the earlier of 12 months after the last persisted business-status transition or 24 months after `submittedAt`. The alert does not change that deadline.

## 9. Reference codes

Format:

```text
ASQ-XXXX-XXXX-XXXX-XXXX
```

- `X` uses unambiguous Crockford Base32
- Sixteen encoded characters = 80 bits of cryptographically secure randomness
- Hyphens are presentation separators
- CSPRNG generation; PostgreSQL uniqueness authoritative **per submission aggregate table** (`career_applications.reference_code` and `service_requests.reference_code` are separately unique; future internal lookup must include submission type or otherwise address the two tables); bounded safe collision retries
- Never embed dates, Department, opportunity, sequence, database ID, email, or status
- Case-insensitive comparison after canonical uppercase normalization where needed internally
- Confirmation only — never authentication, public lookup, or file access
- Safe in submitter receipt and minimal staff notification

## 10. Module ownership

```text
Modules/Submissions/
├── Domain
├── Application
├── Infrastructure
└── Api
```

Two separate aggregates: `CareerApplication` and `ServiceRequest`. No universal polymorphic domain aggregate.

Owns or coordinates: applications; service requests; CV/attachment metadata; reference codes; idempotency/fingerprints; security/scan state; business status history tables; notification outbox; public commands; internal inbox queries and status commands.

Approved future edges only:

```text
Submissions.Infrastructure → Careers.Domain
Submissions.Infrastructure → Departments.Domain
```

SharedKernel remains deferred. Decision: [`decisions/D-12-SUBMISSIONS.md`](decisions/D-12-SUBMISSIONS.md).

## 11. Service identity (implemented)

- Canonical lowercase kebab-case `slug` is **implemented** via `AddServiceSlugs`; never rewrite `AddServices`
- **Uniqueness scoped per Department:** unique `(department_id, slug)` — **implemented**
- Public Services list and Department Detail embedded services expose `slug` — **implemented**
- All eighteen seeded Services have deterministic reviewed slugs; deterministic legacy fallback is **implemented**
- Kebab-case CHECK, `ak_services_id_department_id`, and composite FK `service_requests(service_id, department_id) → services(id, department_id)` are **implemented**
- Service requests use `departmentSlug` + optional `serviceSlug` on the **WP13** public POST (`POST /api/v1/service-requests`); slug implementation is **not** a remaining production gate
- No flat `/services/{slug}` public route is approved

Decision: [`decisions/D-14-SERVICE-SLUG.md`](decisions/D-14-SERVICE-SLUG.md).

## 12. Submission-settings target contract

```text
GET /api/v1/submission-settings
```

**WP13 implemented** (fail-closed; production enablement switches remain false). No client input. `Cache-Control: no-store`.

Conceptual response shape (property names are normative for the contract):

```json
{
  "privacyPolicyVersion": "owner-approved-version",
  "careerApplications": {
    "enabled": false,
    "allowedCvExtensions": [".pdf", ".docx"],
    "maxCvBytes": 10000000,
    "exactlyOneCvRequired": true
  },
  "serviceRequests": {
    "enabled": false,
    "allowedAttachmentExtensions": [
      ".pdf",
      ".docx",
      ".pptx",
      ".xlsx",
      ".png",
      ".jpg",
      ".jpeg"
    ],
    "maxAttachmentCount": 5,
    "maxAttachmentBytes": 20000000,
    "maxTotalAttachmentBytes": 50000000
  }
}
```

Rules:

- `privacyPolicyVersion` uses `privacy-YYYY-MM-DD-vN` (**D-15**). The schema example `"owner-approved-version"` is not a production version; the first published value is a **live verification gate**.
- Independent enablement flags
- Exact byte limits and safe public extensions only
- Phone and budget-range are omitted from the launch settings DTO (**D-17**)
- No scanner, email, storage, identity, internal URL, retention, rate-limit, or infrastructure detail
- Valid configured system → `200`
- Missing/invalid mandatory production configuration fails closed: both submissions disabled, and where a valid settings representation cannot be produced → `503 ASQ-DEPENDENCY-UNAVAILABLE`
- Frontend must treat settings failure as both features unavailable
- Frontend validation is advisory; POST endpoints remain authoritative

## 13. Frontend integration target (later)

```text
/careers
/careers/[slug]
/careers/[slug]/apply
/start-project
```

When wired later: read real opportunities; opportunity-bound apply form with **D-15** Career consent copy and `X-ASQ-Turnstile-Token`; structured service-request form with **D-15** Service Request consent copy and `X-ASQ-Turnstile-Token`; omit phone and budget at launch (**D-17**); Department/Service CTAs may preselect; `/contact` for verified general guidance; remove general-application and `mailto:` apply flows; do not transfer fake Careers/Portfolio data into PostgreSQL; honest empty states; preserve approved appearance/animation/responsiveness/navigation/styling. No frontend work in this checkpoint.

## 14. Non-waivable production prerequisites

These controls are **non-waivable** before enabling the applicable public submission feature. They cannot be bypassed by a generic residual-risk or risk-acceptance statement.

Tunable parameters may be adjusted through a documented change process, but the underlying control cannot be removed (for example: rate thresholds may be tuned, rate limiting may not be absent; scan retry counts may be tuned, malware scanning may not be absent for attachments; email retry intervals may be tuned, durable outbox delivery may not be absent; network rules may evolve, internal authentication/authorization may not be absent).

Non-waivable before applicable enablement:

1. Approved privacy/consent wording, immutable version, and a `/privacy` notice that satisfies **D-15** §2 (publishing any page is not sufficient)
2. Approved retention/deletion policy, including non-terminal clocks, withdrawal, and Blob recovery mechanics
3. Private storage with anonymous access disabled
4. Managed application authorization to storage
5. Server-side file validation
6. Working malware scanning for features accepting attachments
7. Verified all-files-Clean aggregation
8. Clean-gated reviewer access
9. Minimum authenticated internal inbox
10. Enforced RBAC and Department scope via mapped `(groupObjectId, applicationRole, departmentId)` tuples
11. Status history, actor-audit target fields, `workflow_version` / `expectedVersion` / `operation_id`
12. Transactional outbox
13. Configured confirmation-email delivery path
14. Endpoint/request/body/file limits
15. Validated rate limiting and abuse protection
16. Idempotency and reference-code uniqueness
17. Logging without sensitive data
18. Monitoring and failure alerting
19. Backup/recovery, orphan cleanup, deletion-ledger restore, and owner-approved RPO/RTO
20. Separate public/internal deployment boundary
21. Recorded provider cost/suitability approval (**D-16**)

Career Applications and Service Requests have **separate** production enablement switches. The minimum secure inbox contract exists; public submissions remain disabled until the remaining provider, identity, privacy, storage, and operational gates are evidenced ([`INTERNAL_SUBMISSION_SYSTEM.md`](INTERNAL_SUBMISSION_SYSTEM.md), **D-13**, **D-18**). Residual-risk waivers of these controls are not permitted.

Architecture for items 1–2 is **D-15**. Storage/scanner/email/identity/network/cost for items 3–4, 6, 9–10, 13, 20, and 21 is **D-16**. Rate limiting, `X-ASQ-Turnstile-Token`, body limits, and telemetry for items 14–15 and 17–18 is **D-17**. Inbox transitions, RBAC tuples, audit fields, and concurrency for items 8–11 are **D-18**.

## 15. Remaining production gates

The target architecture above is **locked**. Checkpoint 12A recorded **D-15** through **D-18**. The items below are live verification, staging-finalized numbers, or deferred features — not architecture incompleteness. Do not describe selected providers as undecided.

### 15.1 Live privacy publication gates (**D-15**)

Architecture (consent copy, version format, retention table, DSR process, backup windows, incident roles, transfer gate) is locked. Remaining:

| Gate | Classification | Evidence needed | Production effect |
| ---- | -------------- | --------------- | ----------------- |
| First published `privacy-YYYY-MM-DD-vN` whose `/privacy` notice satisfies **D-15** §2 | Live verification | Owner-published immutable notice covering controller, data categories, purposes, basis, retention, processors, transfers, security summary, rights, required/optional fields, no automated decisions, DPO contact when Art. 11 applies, and the 7-day recovery-copy window | Submissions stay disabled until the complete notice exists. Publishing any `/privacy` page is not sufficient |
| DPO evidence if PDPL Art. (11) applies | Live legal determination | Legal confirmation; qualified registered/accredited DPO; registry/accreditation; Council approval where applicable; independence/resources/reporting; published contact; production-readiness record. Transferring databases outside Jordan can trigger this gate | Submissions stay disabled until the gate is recorded when Art. 11 applies |
| Azure region / cross-border transfer record | Live verification | Adequacy/safeguards/DPIA as required by PDPL Art. (15) | Submissions stay disabled until the transfer gate is recorded when data would leave Jordan |
| Owner-approved RPO/RTO | Live verification | Staging restore measurements in **D-15** §8 | Submissions stay disabled until owner approval |
| DSR runbook exercise and restore drill | Target implementation + ops evidence | Isolated restore + deletion-ledger replay | Required before enablement |

### 15.2 Live provider / tenant / DNS / network verification (**D-16**)

Selected products are locked: Azure Blob topology, Defender for Storage on-upload scanning, ACS Email, Entra ID P1 or Microsoft 365 Business Premium. Remaining:

| Gate | Classification | Evidence needed | Production effect |
| ---- | -------------- | --------------- | ----------------- |
| Company root domain, `notify.<company-domain>`, Reply-To mailbox | Live verification | Ownership; do not invent values | Mail path stays disabled |
| ACS domain + SPF + DKIM + DKIM2 verification | Live verification | Azure portal verified state | Mail path stays disabled |
| Production DMARC at least `p=quarantine; pct=100` | Live verification | DNS record | Production mail enablement |
| Entra tenant, licenses, admin capability | Live verification | P1 or Business Premium for every portal user | All public submissions stay disabled |
| Private endpoints, private DNS, identities, Event Grid topic | Live verification | Staging connectivity proof | Attachment/mail/inbox enablement blocked |
| Defender monthly cap GB/month | Staging-finalized number | Cap configured; 75%/100% alerts | Attachment features fail closed at cap |
| Provider cost/suitability approval | Live verification | Low/base/peak estimates including logging/monitoring ingestion volume and retention duration; owner, evidence date, assumptions, monthly envelope; Azure cost alerts | All public submissions stay disabled |

### 15.3 Staging-finalized numerical tuning (**D-17**)

Control types are locked (Turnstile Managed + Siteverify; chained rate limiters; streamed multipart; timeout/retry classes; Azure Monitor/OTel). Remaining numbers:

| Gate | Classification | Evidence needed |
| ---- | -------------- | --------------- |
| Rate windows, permits, upload concurrency | Staging-finalized | Abuse tests |
| Multipart envelope/overhead and header/field bounds | Staging-finalized | Calculation + tests |
| Timeouts/retries (headers, upload, Siteverify, Blob, scan age, outbox, delivery, DB, internal stream) | Staging-finalized | Provider SLAs + staging |
| Maximum `PendingScan` age before auto-`ScanFailed` | Staging-finalized | **D-15** transition is locked |
| Alert thresholds and scale trigger for distributed limiting | Staging-finalized | Noise vs coverage |
| Conditional Access session length | Staging-finalized | **D-16** |

Phone-format policy and budget-range allowlist are **deferred features requiring a future owner decision**. Launch contracts omit both fields.

### 15.4 Deferred internal-workflow features (**D-18**)

Launch roles, transition matrix, reason codes, inbox, mapping tuple, and audit/concurrency schema are locked. Remaining deferred (not launch):

| Feature | Classification |
| ------- | -------------- |
| Assignment (`Assigned` reserved/unreachable) | Deferred future owner decision |
| Reopen / backward transitions | Deferred |
| Administrative correction / editing submitted data | Deferred |
| Portal deletion / CSV export / bulk actions | Deferred (DSR deletion is the **D-15** runbook) |
| Name/email/free-text search, analytics, automatic status-update email | Deferred |

Do not expose any transition outside the **D-18** launch matrix. Deletion remains prohibited as an ordinary reviewer action.

## 16. Normative cross-references

| Topic | Authority |
| ----- | --------- |
| Submission field/route/lifecycle/idempotency/limits | This document |
| Consent, retention, DSR, incidents, backups | [`decisions/D-15-PRIVACY-RETENTION.md`](decisions/D-15-PRIVACY-RETENTION.md) |
| Storage topology, scanner, email, identity, network | [`decisions/D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`](decisions/D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md) |
| Runtime controls and staging-finalized numbers | [`decisions/D-17-SUBMISSION-RUNTIME-CONTROLS.md`](decisions/D-17-SUBMISSION-RUNTIME-CONTROLS.md) |
| Internal roles, transitions, inbox, audit | [`decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`](decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md) |
| Internal portal/API trust boundary | [`INTERNAL_SUBMISSION_SYSTEM.md`](INTERNAL_SUBMISSION_SYSTEM.md) |
| Module edges | [`decisions/D-12-SUBMISSIONS.md`](decisions/D-12-SUBMISSIONS.md) |
| Public vs internal deployments | [`decisions/D-13-INTERNAL-BOUNDARY.md`](decisions/D-13-INTERNAL-BOUNDARY.md) |
| Service slug + composite FK | [`decisions/D-14-SERVICE-SLUG.md`](decisions/D-14-SERVICE-SLUG.md) |
| Public API transport details | [`API_CONTRACT.md`](API_CONTRACT.md) target sections |
| Target tables | [`DATA_MODEL.md`](DATA_MODEL.md) target sections |
| Historical D-01–D-11 statuses | [`SYSTEM_DESIGN.md`](SYSTEM_DESIGN.md) |
