# Security, Privacy, and File Handling

This document states system controls. [SECURE_CODING.md](SECURE_CODING.md) explains common implementation failures and safe patterns; [THREAT_MODEL.md](THREAT_MODEL.md) maps threats to required evidence; [CODE_REVIEW_CHECKLIST.md](CODE_REVIEW_CHECKLIST.md) is mandatory for implementation review.

## Boundary rules

- Public and Internal Hosts are separate trust boundaries.
- The public API never gains employee auth/admin/chat routes.
- The internal browser never connects directly to PostgreSQL or Blob Storage.
- URL knowledge is not authorization.
- Internal routes fail closed when trusted actor or required scope data is missing.

## Authentication integration

- Production scheme, claims, tenant IDs, and group IDs are external inputs.
- Do not hardcode or infer them.
- Raw token parsing stays in the Internal Host adapter.
- Application code receives normalized trusted actor/capability data.
- Test auth handlers are test-only and must be impossible to activate in Production.

## PII handling

Career applications, service requests, files, and chat may contain sensitive data.

- Return only fields needed for the authorized operation.
- Use `Cache-Control: no-store` on internal/PII responses.
- Never log names, emails, file bytes, file storage keys, chat bodies, access tokens, or full request payloads.
- Structured telemetry uses record IDs, reference codes where approved, status, result, elapsed time, correlation ID, and non-sensitive error category.
- Prevent cross-Department existence/count leaks.
- CSV/mass export and broad name/email search are excluded from MVP.

## Uploads and quarantine

- Preserve the existing streaming intake; do not buffer whole multipart requests in memory.
- Preserve exact existing type/count/size limits from [SUBMISSIONS.md](SUBMISSIONS.md).
- Original filename and declared MIME type are untrusted.
- Server sanitizes display filename, detects content type, computes SHA-256, and assigns opaque storage keys.
- Blob containers remain private; use managed identity and least privilege.
- Structural inspection is not antivirus scanning.
- `PendingScan` does not mean Clean.
- Only scanner-derived submission-level `Clean` permits business visibility/download.
- No human role may override a scanner result.

## Mediated downloads

Every download:

1. Authenticates the actor.
2. Authorizes capability and exact Department scope.
3. Rechecks aggregate and file Clean state.
4. Streams from private Blob storage without exposing location/credentials.
5. Uses no-store, nosniff, and safe attachment disposition.
6. Appends an access audit record.

Submission download permission follows the CEO/Administration Committee read
projection and Clean-state checks; historical D-18 auditor roles are not used
on new Internal routes.

## Submission privacy and retention

Preserve upstream D-15. Important locked clocks include:

- Non-terminal Career Application: delete no later than 12 months after submission unless legally held; alert at 30 days without terminal progress.
- Rejected Career Application: 6 months.
- Accepted Career Application submission copy: delete within 90 days after transfer to employment process.
- Non-terminal Service Request: earlier of 12 months after last persisted business transition or 24 months after submission.
- Closed/rejected/unconverted Service Request: 12 months.
- Converted Service attachment bytes: delete within 90 days after transfer.
- Verified withdrawal not transferred/converted: active deletion within 30 days unless legal hold.
- Orphan staged file: active deletion by 24 hours.
- Malicious bytes: active deletion by day 23 and absolute removal including recovery by day 30; legal hold cannot extend bytes.

Do not implement cleanup from this summary alone. Use the full imported D-15 record and tests.

## Content security

- Internal content accepts typed normalized fields, not arbitrary HTML/JavaScript.
- D-20 immutable revisions/events/catalog history cannot be updated/deleted.
- Stable route keys/slugs and URL allowlists remain database-enforced.
- Publishing records immutable actor identity and correlation data.

## Chat security

- Require `Chat.Use` and current membership for every REST/hub operation.
- Message sender identity and timestamps are server-derived.
- Message bodies never enter logs or SignalR group names.
- SignalR group names use opaque conversation IDs.
- Limit message size and send rate per actor/conversation.
- Revalidate membership when joining and on commands.
- Clients recover from reconnect through authorized history APIs.
- Chat attachments are allowed only through the shared private File Repository;
  no external users or direct browser-to-storage access is permitted.

## HTTP protections

Preserve existing forwarded-header trust and security headers. Internal Host additionally requires:

- HTTPS/HSTS outside Development.
- Explicit trusted proxies only.
- Strict origin policy for the approved internal portal; no wildcard credentialed CORS.
- Request size limits, cancellation, deadlines, and Problem Details without exception leakage.
- OpenAPI only in approved environments or behind authenticated internal access.

## Secrets and infrastructure

- Use managed identity where supported.
- Configuration providers/environment variables supply non-secret identifiers and connection configuration.
- Never commit credentials, SAS tokens, tenant IDs, live group IDs, production domains, connection strings, or production data.
- Production public-submission switches remain false until all required readiness evidence exists.
