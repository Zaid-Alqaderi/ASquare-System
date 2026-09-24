# Chat run log

One entry per work phase: what changed, tests, deviations. Test counts are from running each test
assembly directly against real PostgreSQL 17 containers (`dotnet <project>.dll`), because
`dotnet test` reports "Zero tests ran" for this xUnit v3 / Microsoft.Testing.Platform solution.

## Phases 0–6 (committed as `d9305dd`)
Baseline, attachment pipeline on shared storage, SignalR per-user groups and catch-up,
correctness/authorization hardening, identity seam and config documented, decision docs, architecture
verification. Details: `phase-0-findings.md`, `phase-3-hardening.md`, `phase-4-identity-config.md`,
`phase-5-decision-docs.md`, `phase-6-verification.md`.
Deviation: plan §8 forbids adding email, but D6 sends Chat email through the existing
`NotificationOutbox`. Open question for the product owner.

## D8 group size + D10 self-leave (uncommitted)
`ChatConversationRules.MinimumActiveGroupMembers`, `LeaveAsync`, `POST .../leave`, new error
`ASQ-CHAT-GROUP-MINIMUM-MEMBERS`. Six new PostgreSQL tests; two existing tests changed (they removed
the only non-owner of a two-member group, which D8 now forbids).
Deviation: none. Result at the time: 95/95 PostgreSQL, 78/78 functional after fixing one stale
expected-migration list.

## Per-member archive, D4/D5 (uncommitted)
Migration `20260920131432_AddChatMemberArchive` (adds `chat_conversation_members.archived_at`,
backfills active members of legacy-archived conversations, aborts on duplicate direct pairs, rebuilds
the direct-pair unique index without the archive filter and renames it). Repository: archive is a
personal flag and never a lock; send unarchives every active member in the send transaction; reopening
a direct conversation reuses it and unarchives for the caller only. Old
`Stale_archive_returns_conversation_conflict` replaced by tests for per-member/idempotent/not-a-lock,
send-unarchives-everyone, and reopen-reuses. Two migration tests apply the migration to a real database
seeded with legacy data (backfill, and duplicate-pair abort).
Deviation: the legacy `chat_conversations.archived_at` column is kept unused (expand/contract, D4).
Result: EF snapshot matches model; 99/99 PostgreSQL.

## Host end-to-end verification (uncommitted)
`ChatHostEndToEndTests` drives the real Host with Chat enabled: Human JWT issued by Identity → `Chat.Use`
→ actor resolution → HTTP and a real SignalR WebSockets connection → direct conversation, send, live
delivery, replay, read cursor, per-member archive, reopen, group minimum, leave, no delivery after
leave. Added `Microsoft.AspNetCore.SignalR.Client` to the test project.
Found and fixed a production bug (B1: captive scoped `DbContext` in `ChatEmployeeIdentityMiddleware`).
Found and did not fix B2 (hub identity fails over long polling). Result: 79/79 functional.
Deviation: this brief's Phases 1, 3, 4 and 6 (attachments, SignalR, concurrency/authz/perf, identity/
config) were already delivered in `d9305dd`; they were re-verified by running the suite, not redone.

## Final run
Build: 0 warnings, 0 errors. Architecture 11/11, FileStorage 14/14, Functional 79/79,
PostgreSQL integration 99/99 (203 total).

## Frontend-readiness gate run (2026-09-20)

Split the earlier uncommitted work into five commits, then one commit per task.

| Task | Commit summary | Tests |
|---|---|---|
| B1 middleware | `HostScopeValidationTests` failed before the fix ("Cannot resolve scoped service ... from root provider") | pass after |
| Task 1: B2 | Hub identity now comes from the principal (same `ChatActorResolver` as HTTP). `Hub_connects_...on_every_transport`: LongPolling failed before the fix; all three pass after | 3 transports |
| Task 2: scanner | Inline ClamAV (`INSTREAM`), startup validation, compose file. Reconciliation starvation found and fixed (`storage_removed_at`, migration `AddChatAttachmentStorageRemoved`); repro test failed first | 13 scanner tests + 8 config cases + inline-scan tests; real clamd verified against a container |
| Task 3: attachments on the real Host | Upload, EICAR rejected, live delivery, download authorization, scanner-down fails closed | 1 E2E |
| Task 4: authorization grid | 178 cells over HTTP plus a hub test; no bypass | see `chat/authorization-grid-results.md` |
| Task 5: hardening | `OperationPermitLimit=2` falsely throttled screen loads (30 of 50 reads got 429); defaults now 8 + queue 16, proven by a test that failed first. Fault injection of `40001`/`40P01` on all 12 mutating operations. Startup failure tests. Migration rollback/reapply | 25 + 1 + 2 + 2 |
| Task 6 | `chat-frontend-handoff.md` | n/a |
| Decision applied | Chat email gated off by default (`Chat:Notifications:EmailEnabled`) per "in-app only" | 1 |

Deviations: the group-size and leave work share `EfChatRepository.cs` with the archive work and went in one commit;
`ChatAttachmentScanHostedService` and its polling options were removed (replaced by the inline flow); three
existing attachment tests were rewritten for the inline flow.

Final: build 0 warnings / 0 errors; EF snapshot matches the model; Architecture 11, FileStorage 14,
Functional 89, PostgreSQL integration 150 (includes the real-clamd test): 264 passed, 0 failed, 0 skipped.
