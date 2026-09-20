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
