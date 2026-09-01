---
title: "D-22 — Website management and submission integration contract"
version: "1"
status: "Implemented on 2026-09-02; production gates remain disabled"
---

# D-22: Website management and submission integration contract

The Website Backend is the system of record for public content, career
opportunities, services, submissions, workflow state, files, and audit history.
The Internal Backend consumes Website-owned data through authenticated HTTPS
integration APIs and must not copy Website entities, migrations, storage keys, or
database connections.

## Existing management routes

The Internal Backend uses the Website routes already implemented under:

- `/api/internal-integration/v1/content/...`
- `/api/internal-integration/v1/career-opportunities/...`
- `/api/internal-integration/v1/departments/...`

Calls use the existing workload JWT, actor-context headers, correlation ID, and
fail-closed mutation switch. Website authorization remains authoritative.

## Submission routes

The Website exposes protected inbox and workflow operations under:

- `/api/internal-integration/v1/submissions/career-applications`
- `/api/internal-integration/v1/submissions/service-requests`

Each resource supports bounded filtered list, detail-with-history, clean-file
streaming, and `/transitions` commands. File responses never expose Blob URLs or
storage keys and are marked `no-store`.

Submission reads require CEO or Administration Committee membership. Submission
transitions require CEO. Commands carry `toStatus`, optional `reasonCode` and
`reasonNote`, `expectedVersion`, and UUIDv4 `operationId`. Website validates the
D-18 transition matrix and reason allowlists, performs an atomic aggregate/history
update, returns the prior result for duplicate operations, and returns `409` for
stale versions.

## Persistence and launch gates

Submission workflow fields are added only through additive code-first EF
migrations. History is append-only and operation IDs are unique per aggregate.
Inbox queries expose only `Clean` submissions with a non-null business status.
Clean-file access remains fail-closed until the private clean container and scan
pipeline are configured. Entra, Blob/Defender, email, and mutation switches are
deployment gates and are not enabled by this decision.
