# Chat Phase 6 — Architecture check & final verification

## 6.1 Architecture verification

| Check | Result | Evidence |
|---|---|---|
| Layering `API → Application → Domain` | **VERIFIED** | `Chat.Api` references only `Chat.Application` and `Chat.Domain`; `Chat.Application` only `Chat.Domain`; `Chat.Domain` only `Domain.Abstractions` (csproj references) |
| Persistence behind application abstractions | **VERIFIED** | No `DbContext` / EF usage in `Chat.Api` or `Chat.Application`. The controller talks to `IChatRepository` |
| Persistence(+Configuration) → EF | **VERIFIED** | `Chat.Persistence` + `Chat.Persistence.Configuration`; `ChatEntityModelContributor` is asserted in the approved contributor list by `FoundationArchitectureTests` |
| Chat does not bypass Identity | **VERIFIED** | Zero references to `InternalSystem.Identity` anywhere under `src/Modules/Chat`. Identity arrives through Host (`IExternalRequestIdentityAccessor` → `ICurrentEmployeeContextResolver` → `IChatActorResolver`), see Phase 4 |
| Chat does not duplicate Organization employee data | **VERIFIED, with one note** | Chat references `Organization.Domain` only for the `Employee` foreign key and staff directory. It stores `DisplayNameSnapshot` / `SenderDisplayNameSnapshot` (`ChatEntities.cs:43,75`), which are historical snapshots for message attribution, not a second source of truth. No email, title or department columns |
| Host is the composition root | **VERIFIED** | Host references `Chat.Persistence`; hub mapped and identity accessor registered in `Program.cs` |
| API thin, Hub transport-only | **VERIFIED** | `ChatHub` (73 lines) resolves the actor, joins `user:{employeeId}`, and aborts on token expiry. No business rules. Fan-out audience is resolved in `SignalRChatEventPublisher` from the repository |
| Architecture tests | **PASS** after one fix, see below | 11/11 |

Divergence from Identity/Organization, already recorded as structure debt in Phase 5 §5.4:
Chat has no `Chat.Infrastructure` project; its source is compiled into `Chat.Persistence`.

## 6.2 Test run

Environment: no Docker daemon available, so every test that starts a PostgreSQL Testcontainer
could not run. `dotnet test` also reports "Zero tests ran" for this solution, because it uses the
xUnit v3 / Microsoft.Testing.Platform runner. Results below come from running each test assembly
directly (`dotnet tests/<project>/bin/Debug/net10.0/<project>.dll`).

| Command / assembly | Total | Passed | Failed | Notes |
|---|---|---|---|---|
| `dotnet build A.Square.InternalSystem.slnx` | n/a | build OK | 0 warnings, 0 errors | |
| ArchitectureTests | 11 | 11 | 0 | Was 10/11 before the fix below |
| FileStorageTests | 14 | 14 | 0 | |
| FunctionalTests | 72 | 8 | 64 | All 64 failures are `DockerUnavailableException` in the fixture constructor |
| PostgreSqlIntegrationTests | 80 | 0 | 80 | All 80 failures are `DockerUnavailableException` |

**144 tests did not execute their assertions.** They are unverified, not passing. That includes
every Chat integration test (authorization, concurrency, attachments, catch-up, notifications) and
all Identity/Organization/persistence/migration tests in those assemblies.

### One fix made

`FoundationArchitectureTests.cs:113` expected 14 migrations; there are 15. HEAD has 11, Chat added
4 (`AddChatAndFileStorageFoundation`, `AddChatAttachmentConcurrencyToken`,
`AddChatEventReplayPosition`, `ExpandNotificationOutboxAggregateTypes`), and the last one landed
after the count was last bumped. Changed 14 → 15. No production code or migration changed.

## 6.3 End-to-end flows

Not executed (needs Docker). Static coverage by existing tests:

| Flow | Covering tests | Gap |
|---|---|---|
| Direct conversation → send → persist message + event → realtime → read → cursor | `Realtime_and_catch_up_respect_join_visibility_and_removal`, `Concurrent_read_cursor_updates_never_regress`, `Publisher_delivers_to_active_user_groups_and_revokes_removed_member`, `OnConnected_joins_only_authoritative_user_group` | **No test opens a real SignalR connection.** The hub and publisher are tested with fakes. Login → `Chat.Use` → live socket is unverified end to end |
| Upload → PendingScan → Scanner → Clean → attach → download | `Attachments_require_clean_storage_objects_and_remain_private_to_active_members`, `Rejected_scanner_verdict_never_becomes_clean_...`, `Attachment_upload_rejects_spoofed_active_content_...`, `Download_http_response_forces_attachment_headers_...` | The scanner is a test double. No real scanner exists (D3) |
| Add member → access → remove → loses access, no future messages | `Group_owner_and_administrator_rules_preserve_membership_history_...`, `Realtime_audience_excludes_removed_members_...`, `Removed_member_receives_no_notification_for_subsequent_group_messages` | None found |

---

## Final report

### A. Already working
Identity chain (Human JWT → employee link → active employee → `ChatActor`), central persistence
catalog, hard-delete ban, soft-delete history for messages, members and attachments.

### B. Actually broken / risky
- Archive is conversation-global, not per-member (`EfChatRepository.cs:147-149`).
- No self-leave; single-member groups can be created.
- Stale architecture-test migration count (fixed above).

### C. Changed (across Phases 1–6)
Attachment pipeline and reconciliation, SignalR per-user groups and event catch-up, correctness and
authorization hardening, four migrations, notification outbox integration, and Phase 3–6 docs.
This phase: one test constant.

### D. Intentionally incomplete
Scanner adapter (D3), @mentions, per-member archive, self-leave, group-size rule, presence,
typing, reactions, search, push, Redis backplane.

### E. Current architecture
Layered as in 6.1. Structure debt: `Chat.Infrastructure` folder compiled into `Chat.Persistence`.

### F. Identity / Organization compatibility
Compatible. Temporary Human JWT accessor remains the only temporary piece; a Cloudflare accessor
plugs in at `IExternalRequestIdentityAccessor` with no downstream change.

### G. Security status
Chat disabled by default; fail-fast on missing storage root and missing scanner outside
Development; rate limits, download hardening, membership-scoped visibility and token-expiry
abort covered by tests that **could not be run here**.

### H. Persistence / migration status
15 migrations in one stream, one snapshot, one `InternalSystemDbContext`. Migrations were **not**
applied to a database in this session. `ck_notification_outbox_aggregate_type` was widened by
`20260919120000_...`; the notification outbox is Submissions-owned (open question, Phase 5 §5.1).

### I. SignalR status
Transport only, per-user groups, catch-up by position, single-instance.

### J. Attachment / scanning status
Pipeline works against a test scanner and a Development fail-closed scanner. **BLOCKED for
production** until a real `IChatAttachmentScanner` exists.

### K. Test results
See 6.2. Build passes; 33 tests pass; 144 could not run (Docker).

| Area | Status |
|---|---|
| Conversations | Works; archive semantics differ from D4 target |
| Membership | Works; no self-leave, no group-size rule |
| Messages | Works |
| Read state | Works (cursor concurrency test written, not run here) |
| Attachments | Works with test scanner only |
| Scanning | **Blocked** (D3) |
| SignalR | Works, single instance, no live-socket E2E test |
| Authorization | Covered by tests not run here |
| Authentication | Temporary Human JWT accessor; production accessor is out of scope |
| Notifications | Before: Chat not connected to the outbox. After: direct-message and member add/remove emails via the shared `NotificationOutbox`. Group messages, @mentions and edit/delete/read events are not notified. See caveat below |
| Persistence | Before: one Chat/FileStorage migration. After: four Chat-related migrations, one stream, one snapshot. Not applied to a database in this session |
| Concurrency | Stale-write and race regression tests exist (`Stale_conversation_mutations_return_conflict_...`, `Concurrent_member_add_...`, `Concurrent_read_cursor_updates_never_regress`, `Stale_archive_returns_conversation_conflict`). **Not run here (Docker)** |
| Tests | 33 passed, 144 not executed. Chat integration tests are among the unexecuted |
| Production readiness | **Not production ready.** Blockers: no real scanner (D3), 144 unexecuted tests, no live-socket E2E test, open decisions D0/D1/D8 and outbox ownership |

**Caveat on Notifications:** plan §8 says "Do NOT add email/push/typing/presence/reactions/search",
while Phase 5 says to reuse `NotificationOutbox` if cleanly supported. The outbox path sends email,
so this work sits on the boundary between those two rules. It reuses the existing outbox (no second
system), but if §8 was meant to exclude Chat email entirely, the D6 notification work should be
reverted or gated.

## Required before sign-off

1. Run `FunctionalTests` and `PostgreSqlIntegrationTests` on a machine with Docker.
2. Decide D0, D1, D3, D8 and the outbox-ownership question.
3. Optionally add one real SignalR connection test for the login → socket → send → receive flow.

---

## Update 2026-09-20: full run with Docker

Docker Desktop was started and every assembly was run directly against real PostgreSQL 17
containers (after the D8 group-size and D10 self-leave changes).

| Assembly | Total | Passed | Failed |
|---|---|---|---|
| ArchitectureTests | 11 | 11 | 0 |
| FileStorageTests | 14 | 14 | 0 |
| FunctionalTests | 78 | 78 | 0 |
| PostgreSqlIntegrationTests | 95 | 95 | 0 |

This supersedes the "144 tests not executed" result in 6.2 and the "not run" notes above:
the Chat authorization, concurrency, attachment, catch-up, notification and migration tests now
execute and pass, and the migrations apply cleanly.

One fix was needed: `FoundationPersistenceTests` had a stale expected-migration list that lacked
`20260919120000_ExpandNotificationOutboxAggregateTypes` (same cause as the architecture-test
count fixed earlier). No production code was changed.

Still true: no test opens a real SignalR connection, no real scanner exists (D3), and D0, D1 and
the outbox-ownership question remain open, so "not production ready" stands.
