# Shared Submission Contract

This document covers behavior shared by Career Applications and Service Requests. Existing upstream D-12, D-13, D-15, D-16, D-17, D-18, and D-19 remain authoritative.

Apply the upload, IDOR, replay, logging, caching, and audit requirements in [SECURE_CODING.md](SECURE_CODING.md) and the abuse cases in [THREAT_MODEL.md](THREAT_MODEL.md).

## Security state versus business state

These are separate state machines.

Security states:

```text
PendingScan
Clean
SecurityRejected
ScanFailed
```

Business status is null until the submission becomes Clean. Business reviewers must not access non-Clean records or override scanner results.

## Existing public intake

Public POST routes already implement fail-closed readiness, independent feature switches, streaming multipart parsing, Turnstile, rate/concurrency limits, exact field allowlists, idempotency, local transient spool bookkeeping, bounded file inspection, private Blob quarantine staging, PostgreSQL persistence, and acceptance outbox rows.

Do not replace or bypass this pipeline from the internal system.

## File policy

| Submission | Allowed files | Limits |
| --- | --- | --- |
| Career Application | Exactly one `.pdf` or `.docx` CV | 10,000,000 bytes |
| Service Request | Optional `.pdf`, `.docx`, `.pptx`, `.xlsx`, `.png`, `.jpg`, `.jpeg` | Up to 5; 20,000,000 bytes each; 50,000,000 bytes total |

The existing inspectors verify extension/content-type agreement, signatures, bounded PDF envelope rules, bounded OOXML ZIP/XML structure, bounded image dimensions/frames/pixels, safe filenames, and SHA-256. These checks are not an antivirus or “Clean” verdict.

## Minimum internal inbox

Before either public submission switch may be enabled, the applicable internal system must provide:

- Paginated Department-scoped list and detail.
- Filters by type, Department, status, opportunity/service, and date range.
- Exact reference-code search.
- Clean-file metadata and mediated download.
- Current status and workflow version.
- Complete append-only history.
- Authorized single-record transitions.
- Immutable actor identity and exact Department-scope evidence.
- Audit for successful Clean-file downloads and privileged actions.

A list-only inbox is not sufficient for production enablement under D-13/D-18.

## Required incremental workflow schema

Do not edit `AddSubmissionFoundation`. Add an incremental migration:

- `workflow_version bigint NOT NULL DEFAULT 0` on both aggregates.
- Target D-18 actor, reason, operation, and version fields on both concrete status-history tables.
- Unique operation ID per aggregate/history owner.
- Database constraints for actor representation and version progression where practical.

See [DATA_MODEL.md](DATA_MODEL.md).

## List behavior

- Default sort: newest submitted first, then stable ID.
- Stable cursor or page/pageSize pagination; use one convention consistently across internal endpoints.
- Default page size 25; maximum 100.
- Department filter cannot broaden actor scope.
- Invalid filter values return `400` rather than being ignored.
- Cross-scope records must not affect returned counts.

## Detail behavior

Return only fields needed for review:

- Public reference code, selection information, normalized submitted fields, timestamps.
- Security/business status, workflow version, history.
- File metadata with an internal download route only when Clean and authorized.
- No storage key, Blob URI/SAS, raw fingerprint, applicant/client IP, or infrastructure detail.

All responses use `Cache-Control: no-store`.

## Transition behavior

1. Validate actor capability and exact Department scope.
2. Recheck `Clean` security state and current business status.
3. Require `expectedVersion` and UUIDv4 `operationId`.
4. Validate allowed transition, reason code, and note.
5. Atomically update status/version and append concrete history.
6. Persist server-selected authorizing role/scope tuple and actor identity.
7. Return new status and `versionAfter`.

Stale versions return `409`. Replaying a completed `operationId` must be idempotent or return a stable conflict without another history row.

## Production gates

Do not enable public submissions until all applicable upstream gates are proven, including authentication, RBAC mapping, privacy publication/version, Defender/scan processing, internal inbox, transition audit, cleanup/retention workers, provider readiness, and deployment evidence.
