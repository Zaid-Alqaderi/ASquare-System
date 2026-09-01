# Shared Submission Contract

This document covers behavior shared by Career Applications and Service
Requests. The Website Backend owns intake, storage, scanning state, canonical
business status, and public submission contracts. The Internal Backend owns the
employee-facing façade and authorization orchestration while proxying the
protected Website inbox, transition, and mediated-file routes.

## Security state versus business state

Security state is separate from business status:

```text
PendingScan -> Clean | SecurityRejected | ScanFailed
```

Business status remains null until the Website Backend marks a submission Clean.
Non-Clean records are never visible to the business inbox and cannot be
downloaded or transitioned by an internal user.

## Public intake boundary

Keep the existing fail-closed public pipeline: Turnstile, rate/concurrency
limits, exact field allowlists, idempotency, bounded multipart/PDF inspection,
private quarantine staging, PostgreSQL persistence, and acceptance outbox rows.
The Internal Backend must not bypass those controls or write the Website
Backend database directly. Production switches remain disabled until the
Website Backend's scan, notification, and launch gates are verified.

## Internal read authority (Website integration contract implemented)

The intended authority is CEO and Administration Committee members only. The
Website integration contract is implemented and Internal submission routes fail
closed whenever Website authentication, storage, or clean-file readiness is
unavailable; no submission data is copied locally.

## CEO-only mutation authority (Website workflow contract implemented)

Only the CEO may change status, approve/reject/progress, assign, or add an
internal note. The Internal Backend forwards these commands to the Website's
canonical versioned workflow contract and must not invent a second state machine.

The upstream D-18 reviewer/decision-manager model remains preserved in its
historical decision file for provenance, but it is superseded for this project
by the user-provided CEO-only rule. Do not implement D-18 role tuples on new
internal routes.

## File policy

| Submission | Allowed files | Limits |
| --- | --- | --- |
| Career Application | Exactly one `.pdf` or `.docx` CV | 10,000,000 bytes |
| Service Request | Optional `.pdf`, `.docx`, `.pptx`, `.xlsx`, `.png`, `.jpg`, `.jpeg` | Five files, 20,000,000 bytes each, 50,000,000 total |

The Internal Backend mediates Clean-file
downloads with `Cache-Control: no-store`, `X-Content-Type-Options: nosniff`, and
safe attachment disposition. It will never return a Blob URL, SAS token, storage
key, applicant email, or raw upload header.

## Failure and privacy rules

- Return `401`, `403`, `404`, `409`, or `503` according to the shared Internal API contract; do not leak cross-scope existence.
- Never log message bodies, CV/attachment bytes, storage keys, or unnecessary PII.
- Preserve immutable history and retention controls owned by the Website Backend.
- If the Website public integration or authentication readiness is unavailable,
  fail closed and leave public enablement unchanged.
