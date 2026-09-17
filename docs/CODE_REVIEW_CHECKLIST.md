# Secure Code Review Checklist

Use this checklist for every implementation PR. Mark non-applicable items explicitly; do not silently skip them.

## Scope and architecture

- [ ] Change belongs to an approved work package and module.
- [ ] Public/Internal Host boundary is preserved.
- [ ] No unapproved cross-module reference or new package.
- [ ] Public routes/DTO/cache behavior remain compatible or have an approved versioned change.
- [ ] Documentation and OpenAPI are updated.

## Authentication and authorization

- [ ] Endpoint/hub requires the correct named capability.
- [ ] Resource-based Department/conversation/content authorization occurs after loading or inside the scoped query.
- [ ] Missing/unknown claims, groups, roles, and scopes fail closed.
- [ ] Client cannot choose actor, role, Department scope, sender, or audit identity.
- [ ] Test authentication cannot load in Production.
- [ ] Denied access does not leak cross-scope existence/counts.

## Input/output

- [ ] Dedicated request DTO; no EF entity binding or mass assignment.
- [ ] Runtime validation covers type, length, format, allowlist, duplicates, and unknown fields.
- [ ] Collection/page/message/file sizes and execution time are bounded.
- [ ] Cancellation reaches EF, Blob, SignalR/background work where applicable.
- [ ] Output is minimized and excludes storage keys, SAS, raw claims, fingerprints, secrets, and internal errors.
- [ ] Internal/PII/chat/file responses use `Cache-Control: no-store`.

## Injection and browser safety

- [ ] EF LINQ or parameterized SQL only; dynamic identifiers are exact allowlisted constants.
- [ ] Content/chat/notes remain normalized plain text.
- [ ] No new `dangerouslySetInnerHTML`, `innerHTML`, raw markdown HTML, `eval`, or unsafe dynamic code.
- [ ] URLs/redirects use scheme/origin/host allowlists.
- [ ] CORS is explicit and credential rules are safe.
- [ ] Cookie-authenticated mutations have antiforgery protection; bearer tokens are not placed in URLs/logs/browser storage without an approved design.

## State and persistence

- [ ] Expected version prevents lost updates.
- [ ] Retryable operation has an idempotency key and database uniqueness.
- [ ] State update plus history/audit is one transaction.
- [ ] External/realtime event is emitted only after commit.
- [ ] Migration is incremental; historical migrations are untouched.
- [ ] Database constraints/indexes enforce important invariants.
- [ ] Delete behavior preserves required history and retention.

## Files and submissions

- [ ] Existing streaming, size/count/type/signature/structural checks remain intact.
- [ ] Quarantine/PendingScan is never described as Clean.
- [ ] No human scanner override.
- [ ] Download rechecks capability, Department, aggregate, and Clean state.
- [ ] Download is mediated, audited, no-store/nosniff, and exposes no Blob/SAS detail.
- [ ] Cleanup/reconciliation and failure compensation are tested.

## Chat and SignalR

- [ ] Hub and methods/events require authentication as applicable.
- [ ] Group join checks current conversation membership; group membership is not treated as authorization.
- [ ] User identifier is globally unique and immutable.
- [ ] Revoked membership removes future REST and realtime access.
- [ ] Sender/time/sequence are server-derived.
- [ ] Message length, send rate, idempotency, ordering, reconnect recovery, and multi-instance assumptions are tested.
- [ ] Message bodies are absent from logs/telemetry.

## Secrets, errors, and operations

- [ ] No credential/token/key/live tenant/group/domain/production data in code, tests, docs, logs, screenshots, or diff.
- [ ] Problem Details is stable and does not expose exception/SQL/provider internals.
- [ ] Logs are structured, minimized, and correlated without sensitive bodies.
- [ ] Health/readiness fails closed for mandatory dependencies.
- [ ] Package locks and vulnerability scan are clean or explicitly reviewed.
- [ ] Production configuration has no insecure Development fallback.

## Tests and final diff

- [ ] Unit, architecture, functional, and PostgreSQL integration tests cover the behavior/risk.
- [ ] Negative tests cover unauthorized role, wrong Department, malformed input, stale version, duplicate operation, and unavailable dependency.
- [ ] Full required verification commands pass.
- [ ] Diff contains no generated build output, temporary database/spool files, debug bypasses, or unrelated changes.

## 2026-09-02 — Staff directory and Chat frontend handoff review

This is the scoped review for the staff-directory and Chat contract changes
above. Authentication implementation and provider integration are owned by the
separate authentication layer and were not changed here.

- [x] Change stays within the existing Chat module and Internal Host boundary; no schema migration or new package was added.
- [x] Staff lookup uses a dedicated query contract, active-row filtering, bounded paging, escaped case-insensitive search, and a minimized DTO containing only tenant ID, object ID, and display name.
- [x] Staff lookup and Chat routes use the existing `Chat.Use` capability; actor, role, membership, sender, timestamps, and sequences remain server-derived.
- [x] Chat conversation responses now include active participant display names, unread count, latest sequence, and a safe last-message/tombstone preview.
- [x] Existing no-store Problem Details, dependency fail-closed behavior, and Chat membership authorization remain in place.
- [x] Negative coverage includes unauthenticated `401`, invalid-actor `403`, missing conversation `404`, unavailable persistence/directory `503`, and bounded query validation.
- [x] PostgreSQL coverage exercises active staff search, Direct/Group member snapshots, unread counts, last-message projection, and read-cursor behavior.
- [x] Release build, focused functional tests, full Internal solution tests, and diff whitespace checks pass.
- [N/A] Authentication implementation, token/session transport, and provider claim mapping — owned by the separate authentication developer.
- [N/A] Website submission spool/provider verification — unrelated to this Chat contract slice; the known macOS spool limitation remains documented in the work log.
- [ ] Deployment, frontend wiring, and production provider/IAM evidence — external handoff work remaining after this backend slice.
