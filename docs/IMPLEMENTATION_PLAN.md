# Implementation Plan

Work packages are ordered. A coding agent may split a package into smaller PRs but must not skip its prerequisites.

## WP0R — Separate the two backends (owner-approved correction)

This corrective package supersedes the shared-code/shared-PostgreSQL assumptions
used by the original WP0-WP5 implementation.

- Remove all `A.Square.PublicApi.*` project references and
  `PublicWebsiteDbContext` usage from the Internal Host and internal modules.
- Add typed HTTPS clients for the committed Website public GET/POST contract.
- Keep the authenticated Website management contract behind its separate,
  approved boundary; do not add or modify Website routes from this repository.
- Establish a separate Internal Backend DbContext/migration stream before WP8.
- Do not implement or modify Website Backend routes in this repository.
- Add architecture, contract, failure-mapping, and cross-host integration tests.

Status: the Internal side is implemented against the committed Website public
API. The Website working branch now supplies protected content, career, and
service management routes under `/api/internal-integration/v1`; WP3–WP5 now use
typed Internal proxy/client wiring. Submission inbox/workflow routes are also
published under the protected Website integration contract. Production identity
and staging evidence remain launch gates.

Testing is implemented inside each work package. A package is incomplete until its row in [TESTING.md](TESTING.md) passes, relevant upstream regressions pass, [CODE_REVIEW_CHECKLIST.md](CODE_REVIEW_CHECKLIST.md) is completed, and the outcome is recorded in [WORK_LOG.md](WORK_LOG.md).

## WP0 — Record the external Website baseline

Outcome: this repository records the pinned Website API as an external contract
and contains only the independent Internal backend, not a copy of the obsolete
`6d48745` scaffold or the Website backend.

- Inspect the upstream Website routes and DTOs in `ASquare-Main-Website`.
- Preserve the Website public API and `PUBLIC_API_BASE_URL` contract without
  adding Website projects or migrations here.
- Confirm independent locked restore/build/test for both repositories.
- Record the source snapshot and external ownership boundary.

Gate: owner confirms source ownership and API contract. Internal work must not
proceed against a copied Website backend.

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
- Leave production Entra claim and Administration Committee/staff
  synchronization behind an external adapter.
- Add exhaustive RBAC and Department-scope tests.
- Include malformed/missing claim and cross-resource IDOR cases for every role.

Gate: no hardcoded live identity/group values.

## WP3 — Website content management (Complete)

- Keep Internal content read projection on the Website public GET API. Route
  draft, publish, restore, and catalog commands to the protected Website
  management API; do not create local content persistence.
- Reuse D-20 revisions/events and expected-version concurrency.
- Add internal DTOs, OpenAPI, audit, functional and PostgreSQL tests.
- Add stored-XSS/plain-text, overposting, stale-write, immutable-history, and public draft-leakage negative tests.

Gate: public read contracts and immutable history remain unchanged.

## WP4 — Career opportunity management (Complete)

- Call the versioned Website management contract for authoring. Do not add a
  local audit or data copy.
- Implement internal list/create/update/open/close/archive commands.
- Validate Department, slug, engagement type, deadline, fields, and skills.
- Add public regression tests proving only valid Open opportunities appear.
- Add validation, overposting, concurrency, transaction rollback, and audit immutability tests.

## WP5 — Service management (Complete)

- Route service and catalog mutations through the versioned Website management
  contract. The Internal client must not recreate Website persistence.
- Implement typed per-Department Service catalog reorder/publish.
- Preserve public list/Department detail contracts and cache behavior.
- Add Service/catalog constraint, concurrent publish, archived/reference, and public-order regression tests.

## WP6 — Submission inbox read surface (Complete)

- Implement Clean-only career/service list and detail queries for CEO and the
  Administration Committee read projection. Heads and ordinary employees are
  denied.
- Implement exact reference-code search and approved filters.
- Implement mediated Clean file download plus access audit.
- Add privacy/no-store and cross-scope tests.
- Add boundary tests that prove inbox/file operations stay fail-closed when the
  Website dependency or clean-file provider is unavailable; do not copy submission data.

Gate: this package alone does not satisfy the D-13 production-enablement minimum.

## WP7 — Submission workflow and audit (Complete)

- Consume the protected Website integration contract for submission reads and
  CEO-only transitions; do not duplicate the upstream D-18 reviewer/decision-
  manager matrix in new Internal routes.
- Implement expected versions, operation idempotency, CEO actor/audit
  persistence, optional note, and explicit notification selection.
- Add concurrency, rollback, and authorization tests.
- Cover every CEO-only allowed/denied transition, optional note/notification
  rule, duplicate operation, and forged/wrong-scope actor.

Gate: requires the authentication owner’s production capability/scope mapping and
provider evidence before production enablement. The Website additive
`AddSubmissionWorkflowManagement`, `AddSubmissionWorkflowActorDisplayName`, and
`AddSubmissionWorkflowAuditChecks` migrations supply aggregate concurrency and
concrete D-18 audit persistence for the protected API.

## WP8 — Chat persistence and REST

- Add Chat four-layer module and migration.
- Implement Internal PostgreSQL chat persistence before exposing routes.
- Implement explicit membership synchronization, direct get-or-create, custom
  Group creation/owner/admin membership, conversation list, history, send,
  edit/delete, attachment mediation, and read cursor.
- Add idempotency, ordering, scope, and concurrency tests.
- Add room uniqueness, membership synchronization, ownership/edit-window, flood-bound, stored-XSS/plain-text, and restart-persistence tests.

Current repository state: the separate Internal PostgreSQL DbContext and
`AddChat`, `AddChatRelationships`, and `AddChatAttachmentStaging` migrations
exist, and REST routes use the EF repository when
`ConnectionStrings:InternalDatabase` is configured. Participant lookup and live
external providers remain explicit fail-closed boundaries until configured.

## WP9 — Chat realtime delivery (implemented; provider configuration gate remains)

- Add the post-commit SignalR event publisher for Direct and Group
  conversations. The authenticated `/hubs/chat` boundary and membership gate
  are implemented; the publisher broadcasts only after a successful database
  commit and the portal recovers through REST history.
- Authorize group joins and membership changes.
- Implement reconnect/history recovery behavior and functional tests.
- Redis SignalR scale-out wiring is implemented behind `SignalR:Provider` and
  `SignalR:ConnectionString`; set `SignalR:Required=true` to fail startup closed
  when a multi-instance deployment has no provider.
- Test unauthorized group joins, membership revocation, authentication expiry, post-commit event ordering, and missed/duplicate event recovery.

## WP10 — Landing-page cutover and production gates (implementation complete; launch gate remains)

- In `ASquare-Main-Website`, replace careers mock submission and service-request mailto with the existing public POST contracts. **Implemented:** route-handler proxies, policy-version lookup, Turnstile widget, idempotency keys, and accepted receipts/reference codes.
- Consume `GET /api/v1/submission-settings` and fail closed.
- Complete privacy version, Turnstile, scan processing, provider, retention, and deployment gates. The Website/Internal inbox contract is implemented. **Remaining:** live provider/identity evidence, scan processing, and production switches.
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
