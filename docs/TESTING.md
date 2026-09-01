# Testing and Verification

Testing is part of each implementation work package. No work package is complete with deferred tests. Security tests prove the preventative requirements in [SECURE_CODING.md](SECURE_CODING.md) and abuse cases in [THREAT_MODEL.md](THREAT_MODEL.md).

## Test layers

### Domain/Application unit tests

Cover pure rules:

- Career opportunity validation/status transitions.
- CEO-only career/service transitions, optional notes/notifications, versions, and operation IDs; historical D-18 tuples remain provenance only.
- Content draft/publish command validation.
- Chat membership rules, direct-pair canonicalization, message normalization, edit/delete window, and read-cursor monotonicity.

### Architecture tests

Enforce:

- Domain/Application/Infrastructure/Api dependency direction.
- Public Host cannot reference internal Api/Auth/Chat surfaces.
- Chat has no dependency on Submissions/Careers/Content implementation projects.
- API projects do not reference Infrastructure.
- No unapproved cross-module edge.
- No internal controller is registered in the Public Host.

### Functional tests

Use `WebApplicationFactory` for each Host:

- Problem Details and no-store behavior.
- Authentication absent/invalid/valid cases through a test-only handler.
- Business role and capability policy matrix.
- Route registration/negative route evidence between Public and Internal Hosts.
- OpenAPI contract and request validation.
- File response headers without real production Blob credentials.
- SignalR connection, group authorization, and event shape where practical.

### PostgreSQL integration tests

Use `Testcontainers.PostgreSql` for:

- Fresh migration from empty database.
- Incremental upgrade from the pinned WP13/WP14 migration baseline.
- Constraints, indexes, unique room rules, direct-pair uniqueness, sender membership FK, and message idempotency.
- Concurrent expected-version updates.
- Atomic status/history and publish/event transactions.
- D-20 immutability and exact `ASQ01` SQLSTATE.
- Department-scope query isolation and counts.
- Message ordering/unread behavior under concurrent sends.

### Security-negative tests

Every affected endpoint or hub must include adversarial cases for:

- Unauthenticated, malformed identity, missing scope, wrong role, wrong Department, and non-member conversation access.
- Forged actor/role/Department/sender/status/version/audit fields and unexpected JSON/form fields.
- Sequential/random resource-ID enumeration without cross-scope existence/count leaks.
- Oversized/empty/control-character/markup inputs, invalid allowlist values, duplicate query/form fields, and maximum page/count boundaries.
- Stale versions, repeated operation/message/idempotency IDs, transaction failure, cancellation, and dependency timeout.
- Non-Clean/mismatched file state, forged attachment ID, unsafe filename/MIME, and mediated-download headers/audit.
- Unsafe cache headers, exception leakage, log redaction, and accidental Public Host route registration.
- SignalR unauthorized group join, revoked membership, spoofed user ID, reconnect after expiry, duplicate send, and missed-event history recovery.

Where the frontend is changed, add checks for runtime DTO validation, safe JSX rendering, no raw HTML sinks, safe URL/redirect handling, server-only configuration, and CSP/runtime response headers.

### Existing regression suites

Preserve all existing public tests, including submission spool durability, ambiguous PostgreSQL commits, size/cancellation behavior, PDF intake boundary, readiness matrices, public content mapping, and cache contracts.

## Required behavior matrix

| Area | Minimum evidence |
| --- | --- |
| RBAC | Every feature against Employee, Head, Global Administrator, CEO, plus committee/non-committee submission variants |
| Resource scope | Same role in allowed and disallowed Departments |
| Content | Draft isolation, publish, stale version, history immutability |
| Careers | Draft/open/close/archive, slug/deadline/skill validation |
| Applications | Clean-only list/detail/download, transition concurrency/idempotency |
| Services | Draft/publish/catalog order, Department-only requests |
| Attachments | Clean-only, headers, audit, no Blob detail leakage |
| Chat | All room types, membership sync, unauthorized access, duplicate direct/send, ordering, reconnect recovery |
| Host boundary | Internal routes absent from Public Host and vice versa |
| Browser security | Runtime guards, plain-text rendering, safe URLs, no client secrets/raw HTML sinks, CSP verified at runtime/edge |
| Abuse resistance | Body/page/message/file bounds, cancellation/deadlines, limiter behavior, safe failure under saturation |

## Per-work-package minimum test deliverables

| Work package | Tests required before completion |
| --- | --- |
| WP0 | Locked restore/build/full upstream regression suite; fresh and existing baseline evidence |
| WP1 | Host route separation, Production fail-closed config, Problem Details/no-store/security headers, test-auth exclusion |
| WP2 | Complete business-role matrix plus allowed/wrong Department/resource tests and malformed claim cases |
| WP3 | Draft isolation, publish transaction, stale version, typed validation, stored-XSS/plain-text, `ASQ01` immutability, public regression |
| WP4 | Opportunity validation/status/concurrency/audit, CEO/Head Department authorization, plus public Draft/Closed/Archived exclusion and overposting tests |
| WP5 | Service root/revision/catalog constraints, CEO/Head Department authorization, stale publish, public order/contract regression, archived/reference behavior |
| WP6 | Clean-only scoped list/detail/download, IDOR/enumeration, no-store/nosniff/disposition, access audit, Blob detail redaction |
| WP7 | CEO-only allowed/denied transitions, optional-note/notification rules, stale/duplicate operation, atomic rollback, history immutability |
| WP8 | Direct-pair uniqueness, Group owner/admin membership, send idempotency, ordering, unread cursor, edit/delete ownership/window, attachment scope, restart persistence |
| WP9 | Hub auth/group scope, revocation, expiry/reconnect, post-commit event, duplicate/missed event recovery, scale-out assumption |
| WP10 | Frontend API mapping, runtime validation, form failure/retry/idempotency, CSP/URL/config safety, end-to-end production gate evidence |

## Commands after backend import

From repository root, adjust only if the imported runbook uses a different root:

```bash
dotnet tool restore
dotnet restore backend/A.Square.InternalApi.slnx --locked-mode
dotnet build backend/A.Square.InternalApi.slnx --configuration Release --no-restore
dotnet test backend/A.Square.InternalApi.slnx --configuration Release --no-build
dotnet list backend/A.Square.InternalApi.slnx package --vulnerable --include-transitive --no-restore
dotnet restore backend/A.Square.InternalApi.slnx --locked-mode
dotnet build backend/A.Square.InternalApi.slnx --configuration Release --no-restore
dotnet test backend/A.Square.InternalApi.slnx --configuration Release --no-build
dotnet list backend/A.Square.InternalApi.slnx package --vulnerable --include-transitive --no-restore
```

Run targeted projects during development, but run the full solution before completion.

For landing-page integration after API-contract changes:

```bash
npm ci
npm run typecheck
npm test
npm run lint
npm run format:check
npm run build
```

Run these in `ASquare-Main-Website`, not this repository, unless the frontend is later moved.

## Diff review

Before handoff:

- Review every migration and generated snapshot.
- Check lockfile/package changes are intentional.
- Verify no build output, temporary spool/database files, credentials, debug routes, test-auth production wiring, or unrelated edits are present.
- Compare OpenAPI and public DTOs for accidental breaking changes.
- Confirm documentation matches the implemented behavior.
- Complete [CODE_REVIEW_CHECKLIST.md](CODE_REVIEW_CHECKLIST.md) and report every intentionally deferred item.
