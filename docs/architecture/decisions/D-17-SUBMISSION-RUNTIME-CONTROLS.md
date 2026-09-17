---
title: "D-17 — Submission runtime controls and staging-finalized tuning"
status: "Locked architecture — control types locked; numerical thresholds staging-finalized; WP13 implements public-acceptance adapters fail-closed"
id: D-17
date: 2026-08-17
checkpoint: 12A
---

# D-17: Submission runtime controls and staging-finalized tuning

## Status

Locked architecture for Checkpoint 12A. Bot defense, `X-ASQ-Turnstile-Token` transport, acceptance **order**, rate-limiting **shape**, multipart envelope **method**, idempotency interaction with Siteverify, timeout/retry **classes**, and telemetry **rules** are locked. Exact windows, permits, caps, timeouts, retry counts, and alert thresholds are **staging-finalized numerical tuning**.

**WP13 additive implementation status:** public-acceptance runtime adapters (Siteverify client, in-process limiters, streaming multipart, quarantine Blob staging) are implemented with production enablement switches remaining **false**. The protected Website inbox/workflow API, additive D-18 migrations, and Internal proxy are implemented. Scan-result processing, receipt/email workers, isolated structural/policy validation, frontend forms, and production evidence remain gated. Adapters do not mean providers are live.

Historical **D-09** retains its exact status (“IT/management approval and telemetry tuning”). D-09’s provisional `5 MiB` résumé figure remains superseded for the submission target by the locked decimal constants in [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §6. D-09 rate/cache defaults are this record’s staging-finalized class.

## Context

Anonymous multipart POSTs are untrusted. Rate limiting, bot verification, and body limits are **non-waivable production prerequisites**. Provider choice for bot control was open; this record selects Cloudflare Turnstile without requiring a Cloudflare CDN/DNS migration.

## Decision

### 1. Bot defense (locked product)

Select **Cloudflare Turnstile**, Managed mode. Initial launch plan: **Turnstile Free**. Enterprise Turnstile, WAF, Bot Management, and ephemeral IDs remain **deferred**. [Widget modes](https://developers.cloudflare.com/turnstile/concepts/widget/). [Get started](https://developers.cloudflare.com/turnstile/get-started/). [Server-side validation](https://developers.cloudflare.com/turnstile/get-started/server-side-validation/). [Plans](https://developers.cloudflare.com/turnstile/plans/).

- Separate development, staging, and production widgets and secrets.
- Protect both public submission forms.
- No Cloudflare CDN/DNS migration is required.
- Do not enable pre-clearance cookies, Enterprise ephemeral IDs, WAF, or Bot Management initially.
- Server-side Siteverify is **mandatory** before any multipart body section is consumed or staged and before any Blob or database write. The widget alone is not protection. Tokens are single-use and valid for 300 seconds.
- Validate `success`, hostname, expected action, token age, and duplicate/expiry (`timeout-or-duplicate`).
- Actions:
  - `career-application`
  - `service-request`
- No PII, reference code, or filename in `cdata`.
- Omit optional visitor IP (`remoteip`) initially, consistent with **D-15** (no IP as consent evidence by default).
- Secret stored in Key Vault and accessed by managed identity.
- Failure or unavailability **fails closed** (no staging, no rows, no outbox).

#### `X-ASQ-Turnstile-Token` transport (locked)

```text
X-ASQ-Turnstile-Token
```

- Required on `POST /api/v1/service-requests` and `POST /api/v1/career-opportunities/{slug}/applications`.
- Exactly one header value.
- Maximum 2,048 characters.
- Missing, empty, duplicated, malformed, or oversized value is rejected (`ASQ-VALIDATION`).
- A multipart form field does **not** satisfy the requirement.
- Never log the header name’s value. Redact it in proxy, application, and telemetry configuration.
- Allow it only from approved first-party origins in CORS (CORS itself remains a later implementation slice).
- Production validates expected hostname and action.

Idempotent retries: the same public UUIDv4 `Idempotency-Key` is reused with a **fresh** `X-ASQ-Turnstile-Token` value. Siteverify `idempotency_key` may be used to retry Siteverify itself safely; it is not the submission idempotency key.

### 2. Normative acceptance order (locked)

Apply a **common security prefix** on both public submission POSTs, then **route-specific** processing. Synchronize [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §7–§8, [`API_CONTRACT.md`](../API_CONTRACT.md), [`BACKEND_ARCHITECTURE.md`](../BACKEND_ARCHITECTURE.md), and [`FEATURE_FLOWS.md`](../FEATURE_FLOWS.md).

Common prefix:

1. Validate HTTP method, media type, declared multipart envelope/boundary, `Idempotency-Key` syntax, and `X-ASQ-Turnstile-Token` syntax.
2. Acquire global, endpoint, and upload-concurrency permits.
3. Call Siteverify and validate success, hostname, action, token age, and duplicate/expiry outcome.

#### 2.1 WP13 route-specific processing (owner-approved additive clarification)

The former universal step that required Department/Service reads before streaming the Service Request body is **incorrect**: `departmentSlug` and optional `serviceSlug` are multipart scalar fields. This subsection is additive; it does not rewrite Checkpoint 12A historical status.

**Career Application** (opportunity slug is in the URL) after Siteverify:

4. Perform safe opportunity and idempotency reads.
5. Reject an unavailable/non-applicable opportunity without reading the multipart body when the locked conflict contract applies.
6. Stream the bounded multipart body to secure transient spool storage.
7. Normalize fields, inspect the CV, calculate checksum and canonical fingerprint, and resolve idempotent replay/conflict.
8. Stage the validated CV in Blob quarantine.
9. Atomically commit the Career Application, CV metadata, required current-model history, and receipt outbox row.
10. Return the documented `201` or valid idempotent replay.

A replay still requires a fresh valid Turnstile token and complete fingerprint verification.

**Service Request** (`departmentSlug` and optional `serviceSlug` are multipart scalars) after Siteverify:

4. A safe idempotency lookup may occur because the key is already known; replay/conflict cannot be decided before the canonical request fingerprint exists.
5. Stream the bounded multipart body to secure transient spool storage and collect scalar/file metadata. Requester-controlled part order is supported; a file part before a scalar part remains bounded and securely spooled. Do not require scalar-first multipart order.
6. Normalize `departmentSlug`, optional `serviceSlug`, and all other fields.
7. Perform safe Department and optional Service reads and enforce consistency. Service remains optional; omitted/whitespace `serviceSlug` is a department-scoped request (`ServiceId = NULL`).
8. Reject an invalid/stale/mismatched selection before Blob staging or database writes.
9. Inspect files, calculate checksums and the canonical fingerprint, then resolve idempotent replay/conflict.
10. Stage validated attachments in Blob quarantine. Zero-attachment requests never call Blob.
11. Atomically commit the Service Request, attachment metadata, required current-model history, and acceptance outbox rows.
12. Return the documented `201` or valid idempotent replay.

Rules:

- No multipart body section may be consumed or staged before successful Siteverify.
- No Blob operation before successful Siteverify.
- No database **write** before successful Siteverify.
- Safe database selection/idempotency **reads** occur only after Siteverify.
- Career selection **may** be read before its body because the slug is in the URL.
- Service selection **must not** be required before the body provides the slug; it is still validated before Blob staging or database writes.
- Rate/concurrency acquisition happens after syntax/envelope validation and before Siteverify.
- Retries use the same public UUIDv4 `Idempotency-Key` and a fresh `X-ASQ-Turnstile-Token` value.
- All rejected or completed requests clean transient spool files.

**Spool and cleanup-session capacity (locked control types; numbers staging-finalized).** The temp spool is an instance-local SQLite ledger with per-slot operating-system lock fencing (**D-19**; [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §2). The control types that **must exist** are: tracked-spool/file/entry ceilings, a reserved-bytes ceiling, a database page ceiling, a volume free-space floor that fails readiness closed, bounded cleanup claim timeout and retry backoff, and separate owned-session quotas for acceptance and reconciliation with a never-allocated safety margin so cleanup cannot exhaust the database connection ceiling. Exact ceilings, quotas, margins, timeouts, and reservation waits are **staging-finalized numerical tuning**.

### 3. Rate limiting (locked shape; numbers staging-finalized)

- Chained global abuse limiter.
- Separate Career and Service endpoint policies.
- Concurrency limiter for multipart uploads.
- No request queue for submission uploads.
- Partition using a privacy-minimized derivation of the trusted client network (from forwarded headers **only** when the proxy is in the configured allowlist) plus route. Do **not** partition using email, name, idempotency key, or user-agent.
- Do **not** persist raw IP on submission rows.
- Return `429`, `ASQ-RATE-LIMITED`, and `Retry-After`.
- Rejected attempts create no blobs, rows, or outbox.
- Trust forwarded headers only from configured Azure/Nginx proxies (existing Host policy).
- A single instance may use local counters. Scaling past one instance requires distributed ingress or shared authoritative limiting.
- Do **not** claim application rate limiting is complete DDoS protection.

Exact windows and permit counts are recorded from staging abuse tests before production enablement.

### 4. Multipart and body envelopes (locked method; envelope bytes staging-finalized)

Preserve exact file-content limits:

| Limit | Bytes / count |
| ----- | ------------- |
| Career CV | `10,000,000` |
| Service attachment per file | `20,000,000` |
| Service attachments | 5 |
| Service aggregate content | `50,000,000` |

Rules:

- Route-specific proxy/Kestrel envelopes above those content limits. The overhead allowance is an implementation/configuration **calculation** from the multipart contract; do not invent it in this record. Staging records the tested envelope.
- Reject oversized **declared** requests before reading.
- Independently count streamed bytes; never trust `Content-Length` alone.
- Stream with bounded multipart sections; never buffer complete uploads.
- Bound field count, header count, boundary length, field bytes, filename bytes, and overhead.
- Delete partial staged files after rejection, cancellation, disconnect, or timeout.
- `413` / `ASQ-FILE-TOO-LARGE` for envelope violations.
- Never trust client filename or Content-Type.

### 5. Idempotency (locked; already specified)

Unchanged from [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §8:

- Same UUIDv4 key plus a **fresh** `X-ASQ-Turnstile-Token` value on retry.
- Same UUIDv4 key plus same normalized fingerprint returns the original `201` receipt.
- Same key plus different fingerprint returns `409` / `ASQ-IDEMPOTENCY-CONFLICT`.
- No duplicate submissions, blobs, history, or outbox.
- Database uniqueness is authoritative. Concurrent same-key requests serialize on that uniqueness.

### 6. Timeout and retry classes (locked classes; numbers staging-finalized)

Timeout/retry classes **must exist** for:

- Request headers
- Uploads
- Turnstile Siteverify
- Blob write/delete
- Scan age (`PendingScan`); exceeded age auto-transitions to `ScanFailed` (**D-15**)
- Outbox dispatch
- Delivery-report reconciliation
- Database
- Internal file streaming

Rules:

- Propagate cancellation.
- Do **not** keep database transactions open during scan or email provider calls.
- Bounded exponential backoff with jitter.
- Respect `Retry-After`.
- Permanent failures are not blindly retried (hard bounce, malicious scan, validation failure).
- Exact numbers remain staging-finalized.

### 7. Observability (locked rules; thresholds staging-finalized)

- Azure Monitor / Application Insights with OpenTelemetry (`SYSTEM_DESIGN.md` §4.1).
- Metrics for: acceptance, low-cardinality rejection reasons, HTTP errors, Turnstile, uploads, compensation, `PendingScan` age, scan outcomes, quarantine/orphans, outbox, email delivery, provider-event anomalies, internal authorization, transitions, retention/deletion.
- Never log PII, free text, file contents, filenames, `X-ASQ-Turnstile-Token` values, cookies, secrets, storage keys, full bodies, or raw IPs in normal telemetry.
- Use opaque correlation IDs.
- Critical alerting must have a path **independent from ACS email** (so mail outages cannot hide operational alerts).

### 8. Optional launch fields (locked omission)

- **Phone** remains omitted/disabled on both public contracts until a later owner decision. Column `varchar(32)` may exist; the API and settings DTO must not accept or advertise the field at launch.
- **Budget range** remains omitted/disabled on Service Requests until a later owner-approved allowlist. Column `varchar(100)` may exist; do not accept ungoverned free text.

An unresolved phone or budget policy must never produce inconsistent client/server validation.

### 9. Staging evidence that must be recorded before enablement

Rate windows and permits; upload concurrency; multipart envelope/overhead; header/field bounds; all timeout/retry numbers; maximum `PendingScan` age; scan/outbox age alerts; Defender cap GB/month and 75%/100% alerts; spool capacity ceilings, free-space floor, and cleanup-session quotas/reservation waits; normal baselines; capacity and the scale trigger that requires distributed rate limiting; `X-ASQ-Turnstile-Token` age behaviour; CA session length (**D-16**). Turnstile Free operational suitability is part of the **D-16** cost/suitability gate.

## Classification

| Item | Classification |
| ---- | -------------- |
| Turnstile Managed + Siteverify, `X-ASQ-Turnstile-Token`, acceptance order, limiter topology, streaming multipart, fail-closed bot/rate/scan-cap, telemetry redaction, Turnstile Free as initial launch plan | Locked architecture requirement and non-waivable production prerequisite |
| Numeric windows, permits, envelopes, timeouts, retries, alert thresholds, Defender cap, maximum `PendingScan` age | Staging-finalized numerical tuning |
| Phone format policy, budget-range allowlist, Enterprise Turnstile / WAF / Bot Management / ephemeral IDs | Deferred feature requiring a future owner decision |
| WP13 public-acceptance adapters (Siteverify client, in-process limiters, streaming multipart, quarantine staging) with production switches false | Implemented; not production-enabled |
| Scan-result processing, receipt/email workers, isolated structural/policy validation, frontend forms, production evidence | Target/deployment gate |

## Related

- [`SUBMISSION_REQUIREMENTS.md`](../SUBMISSION_REQUIREMENTS.md) §6, §7, §8, §14–§15.3
- [`API_CONTRACT.md`](../API_CONTRACT.md) §9.3–§9.4
- [`SECURITY_RULES.md`](../SECURITY_RULES.md) §11.3–§11.5
- [`D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`](D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md)
