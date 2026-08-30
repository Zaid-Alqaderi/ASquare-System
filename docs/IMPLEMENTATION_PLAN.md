# Implementation Plan

Work packages are ordered. A coding agent may split a package into smaller PRs but must not skip its prerequisites.

Testing is implemented inside each work package. A package is incomplete until its row in [TESTING.md](TESTING.md) passes, relevant upstream regressions pass, [CODE_REVIEW_CHECKLIST.md](CODE_REVIEW_CHECKLIST.md) is completed, and the outcome is recorded in [WORK_LOG.md](WORK_LOG.md).

## WP0 — Establish canonical backend baseline

Outcome: this repository contains the canonical pinned public backend, not the obsolete `6d48745` scaffold.

- Import/move the upstream `backend/` source and required backend architecture records.
- Preserve public frontend compatibility and `PUBLIC_API_BASE_URL` contract.
- Confirm clean locked restore/build/test before adding internal features.
- Record source-transfer method and resulting commit.
- Run the full existing architecture, functional, integration, spool, submission, and public-content regression suites.

Gate: owner confirms source ownership/move strategy. No feature implementation before this is resolved.

## WP1 — Internal Host and test boundary

- Add `A.Square.InternalApi.Host` composition root.
- Register shared persistence/modules without registering internal controllers in Public Host.
- Add internal Problem Details, security headers, no-store convention, liveness/readiness, and Development OpenAPI.
- Add test-only authentication adapter and Internal Host functional test projects.
- Add architecture tests proving route/dependency separation.
- Add functional tests for Production fail-closed configuration, Problem Details, no-store/security headers, and absence of test auth.

Gate: exact production auth claims are not required yet, but production must fail closed without an adapter.

## WP2 — Actor and authorization abstractions

- Define provider-neutral current actor and staff-directory ports.
- Implement named capability/resource authorization handlers.
- Encode the approved business-role feature matrix.
- Leave D-18 production capability tuple mapping behind an external adapter.
- Add exhaustive RBAC and Department-scope tests.
- Include malformed/missing claim and cross-resource IDOR cases for every role.

Gate: no hardcoded live identity/group values.

## WP3 — Website content management

- Add Content Governance Application/Api use cases for typed read/draft/publish/unpublish/restore/catalog operations.
- Reuse D-20 revisions/events and expected-version concurrency.
- Add internal DTOs, OpenAPI, audit, functional and PostgreSQL tests.
- Add stored-XSS/plain-text, overposting, stale-write, immutable-history, and public draft-leakage negative tests.

Gate: public read contracts and immutable history remain unchanged.

## WP4 — Career opportunity management

- Add row version and append-only audit migration.
- Implement internal list/create/update/open/close/archive commands.
- Validate Department, slug, engagement type, deadline, fields, and skills.
- Add public regression tests proving only valid Open opportunities appear.
- Add validation, overposting, concurrency, transaction rollback, and audit immutability tests.

## WP5 — Service management

- Implement create-root/draft/publish/unpublish/archive/restore operations over existing D-20 Service revisions.
- Implement typed per-Department Service catalog reorder/publish.
- Preserve public list/Department detail contracts and cache behavior.
- Add Service/catalog constraint, concurrent publish, archived/reference, and public-order regression tests.

## WP6 — Submission inbox read surface

- Implement Clean-only, Department-scoped career/service list and detail queries.
- Implement exact reference-code search and approved filters.
- Implement mediated Clean file download plus access audit.
- Add privacy/no-store and cross-scope tests.
- Add IDOR/enumeration, non-Clean download, response-redaction, file-header, audit, and bounded-query tests.

Gate: this package alone does not satisfy the D-13 production-enablement minimum.

## WP7 — Submission workflow and audit

- Add the mandatory D-18 incremental workflow/history migration.
- Implement exact transition matrices, reasons/notes, expected versions, operation idempotency, and actor tuple persistence.
- Add concurrency, rollback, and authorization tests.
- Cover every allowed and denied D-18 transition, reason/note rule, duplicate operation, and wrong-scope actor.

Gate: requires the authentication owner’s production capability/scope mapping before production enablement.

## WP8 — Chat persistence and REST

- Add Chat four-layer module and migration.
- Bootstrap General, Administration, and Department conversations idempotently.
- Implement membership synchronization port, direct get-or-create, conversation list, history, send, edit/delete, and read cursor.
- Add idempotency, ordering, scope, and concurrency tests.
- Add room uniqueness, membership synchronization, ownership/edit-window, flood-bound, stored-XSS/plain-text, and restart-persistence tests.

## WP9 — Chat realtime delivery

- Add authenticated SignalR hub and post-commit event publisher.
- Authorize group joins and membership changes.
- Implement reconnect/history recovery behavior and functional tests.
- Confirm single-instance deployment or add an approved scale-out provider.
- Test unauthorized group joins, membership revocation, authentication expiry, post-commit event ordering, and missed/duplicate event recovery.

## WP10 — Landing-page cutover and production gates

- In `ASquare-Main-Website`, replace careers mock submission and service-request mailto with the existing public POST contracts.
- Consume `GET /api/v1/submission-settings` and fail closed.
- Complete privacy version, Turnstile, scan processing, provider, internal inbox, retention, and deployment gates.
- Enable Career Applications and Service Requests independently only after evidence is complete.
- Run frontend unit/type/lint/build checks, backend full regression suites, adversarial form tests, and production runtime-header/readiness verification.

## Final verification gate

After WP10, run one release-candidate verification pass covering:

- Locked restore, Release build, full backend tests, package vulnerability scan, and migration checks.
- Public website typecheck, tests, lint, formatting, and production build.
- Staging end-to-end journeys for every role and feature.
- Cross-Department/IDOR, CSRF/CORS according to the chosen auth mechanism, upload abuse, PII/cache/log redaction, SignalR revocation/reconnect, and fail-closed dependency tests.
- Runtime security headers/CSP, readiness, independent public submission switches, and recovery/retention evidence.

No production enablement occurs from unit tests alone.

## Parallelization guidance

After WP0–WP2:

- WP3, WP4, and WP8 persistence can proceed independently if migrations are coordinated through one owner.
- WP5 depends on D-20 Service knowledge but not Careers.
- WP6/WP7 share Submissions code and should have one owner or tightly sequenced PRs.
- WP9 follows WP8.
- WP10 follows WP6/WP7 and external production readiness.

Only one agent should own the EF migration stream at a time to avoid divergent snapshots.
