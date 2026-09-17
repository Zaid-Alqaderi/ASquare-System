# Threat Model

## Purpose

Identify what must be protected, who may attack it, where trust changes, and which controls/tests must exist before production.

## Protected assets

- Applicant identity, CVs, cover notes, and application decisions.
- Service requester identity, descriptions, organization details, and attachments.
- Draft/unpublished website content and immutable publication history.
- Internal chat messages and membership graph.
- Employee identity, roles, Department mappings, and audit records.
- PostgreSQL data, Blob quarantine, managed identities, configuration, and availability.

## Threat actors

- Anonymous internet attacker targeting public submission routes.
- Malicious submitter uploading hostile or resource-exhausting files.
- Authenticated Employee attempting access outside chat or assigned scope.
- Authenticated Head attempting another Department's career/service data.
- Global Administrator attempting career/service or submission mutation.
- Privileged insider abusing committee read access or CEO workflow authority.
- Compromised employee browser/session.
- Attacker with a leaked URL, message ID, Blob key, or stale SignalR connection.
- Accidental developer/operator misconfiguration or insecure deployment.

## Trust boundaries and entry points

| Boundary/entry | Main threats | Required controls |
| --- | --- | --- |
| Public browser → Next.js | XSS, unsafe redirects, secret exposure, stale/malformed API data | JSX escaping, runtime DTO guards, CSP, server-only secrets, URL allowlists |
| Public browser/Next.js → Public API | spam, abuse, oversized multipart, replay, malformed selections | Turnstile, rate/concurrency limits, exact validation, idempotency, deadlines |
| Public API → spool/Blob/PostgreSQL | path traversal, bombs, orphan data, ambiguous commit | Opaque names, bounded inspection, private quarantine, ledger/reconciliation, transaction/idempotency |
| Internal portal → Internal API | stolen session, CSRF/CORS, IDOR, overposting | external auth, explicit origin/CSRF decision, resource authorization, command DTOs |
| Internal API → PostgreSQL/Blob | injection, excessive privilege, PII leakage | parameterization, managed identity, least privilege, mediated downloads, audit |
| Internal client → SignalR | unauthorized group join, stale access, spoofed sender, flood | authenticated hub, resource checks, explicit removal, server identity, limits |
| Background worker/provider callback | forged event, duplicate/out-of-order result | provider authentication, allowlists, idempotency, state transition validation, audit |
| Logs/telemetry/backups | secondary PII/secret leakage, excessive retention | redaction/minimization, access controls, D-15 retention and restore process |

## High-priority abuse cases

| ID | Abuse case | Prevention evidence |
| --- | --- | --- |
| TM-01 | Change an ID to read another Department's application | Scoped query and resource-authorization integration tests |
| TM-02 | Forge `departmentId`, role, sender, status, or actor fields | Dedicated DTOs; server-derived protected fields; overposting tests |
| TM-03 | Upload a renamed executable/ZIP bomb/malformed document | Existing bounded inspectors, quarantine, scanner state, size/cancellation tests |
| TM-04 | Reuse a Blob/SAS link after access removal | No Blob/SAS exposure; mediated authorization per download; audit |
| TM-05 | Publish stored script through CMS/chat/notes | Plain-text contract, React escaping, URL validation, no raw HTML sinks |
| TM-06 | Overwrite another editor's draft or duplicate a decision | Expected versions, operation IDs, unique constraints, concurrency tests |
| TM-07 | Join a guessed SignalR group or keep access after removal | Opaque IDs, membership authorization, explicit disconnect/removal, REST recheck |
| TM-08 | Cause action from a malicious origin | Exact CORS plus antiforgery/origin controls according to auth mechanism |
| TM-09 | Exhaust API/database with history/search/uploads/chat flood | Bounds, indexes, keyset paging, rate/concurrency limits, deadlines/load tests |
| TM-10 | Hide abuse by modifying audit/history | Append-only tables/triggers/grants, RESTRICT FKs, immutable actor data |
| TM-11 | Leak secrets/PII through logs, errors, client bundle, or cache | Redaction, Problem Details, server-only config, no-store, security tests |
| TM-12 | Enable public submissions before scanner/inbox/privacy readiness | Independent fail-closed switches and production readiness tests/evidence |

## Security assumptions that must be verified

- Authentication tokens are correctly issued, validated, expired, and revoked by the external auth implementation.
- Staff role/Department synchronization is complete enough to remove access promptly.
- Internal portal origin and auth mechanism are known before final CORS/CSRF wiring.
- Blob and PostgreSQL data planes are private/least privilege in production.
- Defender/provider callbacks are authenticated and idempotent.
- Chat instance count and SignalR scale-out shape are known.
- Backups, logs, audit exports, and soft-deleted Blob versions follow approved retention.

If an assumption is not verified, the relevant production capability remains disabled or fails closed.

## Review cadence

Update this threat model whenever a new route, role, file type, third-party provider, deployment boundary, chat feature, public form, export/search feature, or retention rule is introduced.
