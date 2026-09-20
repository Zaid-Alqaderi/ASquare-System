# Chat full audit report

Date: 2026-09-20. Branch `feature/authentication-system`. Committed baseline `d9305dd`; the archive,
group-size, leave, end-to-end and doc work described here is **uncommitted**.

## 1. Executive verdict

- **State:** the Chat feature works end to end on WebSockets against real PostgreSQL and the real Host: 203 automated tests pass, including a full Human-JWT → SignalR → persist → deliver → read flow.
- **Can it be enabled today:** in Development, yes. In production, **no**.
- **Blockers:** (1) no real attachment scanner exists (D3), so attachments cannot start outside Development; (2) the production identity accessor is still the temporary Human-JWT one; (3) hub identity fails over long polling (B2); (4) deployment questions are unanswered (D0 which host is live, D1 replica count, outbox ownership).
- **Not blockers but open:** no frontend in this repo to verify the client contract; no load or multi-instance testing.

## 2. Environment

| Could run | Could not run |
|---|---|
| .NET 10 SDK build; all four test assemblies; PostgreSQL 17 via Docker Desktop (started during this session); `dotnet ef` snapshot check and SQL script; the real Host in-process with Chat enabled and a real SignalR WebSockets client | A standalone Host process with a browser or frontend; a real scanner (none exists); Cloudflare Access; multi-instance or load; the frontend (not in this repository) |

`dotnet test` reports "Zero tests ran" for this solution (xUnit v3 / Microsoft.Testing.Platform).
Tests were run by executing each test assembly directly.

## 3. Results

| | Architecture | FileStorage | Functional | PostgreSQL integration | Total |
|---|---|---|---|---|---|
| Baseline (start of this session, no Docker) | 10/11 | 14/14 | 8/72 | 0/80 | 32 passed, 144 unexecuted |
| Baseline with Docker | 11/11 | 14/14 | 78/78 | 94/95 | 197/198 |
| Final | 11/11 | 14/14 | 79/79 | 99/99 | **203/203** |

Build: 0 warnings, 0 errors. EF snapshot matches the model (`has-pending-model-changes`: none).
Migrations: 16 in one stream, applied to real PostgreSQL 17 by the test fixture on every run.

## 4. Capability map

| Feature / endpoint | Works? | Evidence | Limits |
|---|---|---|---|
| `GET conversations` (`includeArchived`) | Yes | `Conversation_list_uses_constant_query_count...`, E2E | Five bounded queries regardless of count |
| `POST direct-conversations` | Yes, find-or-create, reopens and unarchives for caller | `Reopening_a_direct_conversation_reuses_it...`, E2E | |
| `POST group-conversations` | Yes; needs creator plus ≥1 other | `Group_creation_requires_at_least_one_other_member`, E2E | Existing one-member groups are not migrated |
| `PUT archive` / `unarchive` | Yes, per member, idempotent, not a lock | `Archive_is_per_member_idempotent_and_not_a_lock`, E2E | |
| `GET/POST messages`, `PUT/DELETE message` | Yes | integration suite, E2E (send/list) | Edit/delete window enforced |
| `GET events` (catch-up) | Yes | `Realtime_and_catch_up_respect_join_visibility_and_removal`, E2E | Membership events are invalidation signals |
| `POST members`, `PUT role`, `DELETE member`, `POST ownership` | Yes | `Group_owner_and_administrator_rules...`, concurrency tests | Direct conversations immutable |
| `POST leave` | Yes | `Member_can_leave_a_group...`, `Leave_is_rejected_for...`, `Concurrent_leaves...`, E2E | Owner must transfer; ≥2 members remain |
| `PUT read` | Yes, monotonic | `Concurrent_read_cursor_updates_never_regress`, E2E | |
| Attachments upload / download | Works with a test scanner at service level | `Attachments_require_clean_storage_objects...`, scanner/reconciliation tests | **Not exercised through the real Host** (E2E ran with attachments unusable); no real scanner |
| Staff directory | Yes, requires resolved Chat actor | `Staff_directory_requires_resolved_chat_actor` | |
| Hub `/hubs/chat` | Yes over **WebSockets** | E2E | **Fails over long polling (B2)** |
| Notifications (email) | Direct message, member add/remove | `Direct_message_creates_pending_notification...` | Group messages, @mentions not notified |

**How to enable Chat, step by step**
1. Set `Chat:Persistence:Enabled=true`. It must be present in host configuration at startup (environment variable or appsettings); `Program.cs` reads it while registering services.
2. Apply the 16 migrations to the internal PostgreSQL database. `AddChatMemberArchive` aborts with a clear message if any pair has duplicate direct conversations.
3. Set a durable absolute `FileStorage:RootPath`.
4. For attachments: set `Chat:Attachments:MaxBytes` to a value from 1 byte to 100 MB **and** register an `IChatAttachmentScanner`. Outside Development the host refuses to start without one. No production scanner exists yet.
5. Grant the `Chat.Use` permission to the relevant Identity roles, and make sure each employee has an active Organization employee row linked through `employee_identity_links`.
6. Run a single host instance (no backplane).

## 5. Bug register

| ID | Severity | Area | File | Repro | Impact | Status | Evidence |
|---|---|---|---|---|---|---|---|
| B1 | **High** | Identity middleware | `ChatEmployeeIdentityMiddleware.cs` (constructor took the scoped `ICurrentEmployeeContextResolver`) | Two overlapping Chat requests, for example a SignalR poll and send | The middleware is created once, so one `DbContext` was shared by all requests: `InvalidOperationException: A second operation was started on this context`, 500 errors on concurrent use | **Fixed** (method injection, as `WorkerAuthenticationMiddleware` already does) | E2E test failed before, passes after |
| B2 | Medium | Hub identity | `ChatHub.OnConnectedAsync` / `ChatActorResolver` via `IHttpContextAccessor` | Connect the hub with the long-polling transport | Actor resolves to null, the server aborts the connection, the client sees a clean close with no error. WebSockets works | **Open** | Instrumented run: "actor null" on long polling; passes on WebSockets. Cause not proven; likely the request's `HttpContext` is gone when the identity accessor reads it |
| B3 | Medium | Archive | `EfChatRepository` archive code | One member archives | Archived for every member; archived conversation blocked send and membership changes; a second direct conversation could appear for the pair | **Fixed** (per-member, migration) | tests above |
| B4 | Medium | Membership | `RemoveMemberAsync` only | Plain member wants to leave | Could not leave | **Fixed** | leave tests |
| B5 | Low | Groups | `CreateGroupAsync` | Create a group with no other member | One-person group | **Fixed** | tests above |
| B6 | Low | Tests | architecture migration count, persistence migration list, three times | Add a migration | Stale expectations fail the suite | **Fixed** | this run |
| B7 | Info | Test harness | `Program.cs` reads `Chat:Persistence:Enabled` eagerly | `ConfigureAppConfiguration` in a test | Value not seen; Chat stays "unavailable" (503) | Documented; tests use `UseSetting` | E2E |

Earlier-phase items (fixed in `d9305dd`, see `phase-3-hardening.md` and `phase-6-verification.md`):
no scanner caller (attachments stuck at `PendingScan`), reconciliation deleting bytes before the
database commit, `chat:{conversationId}` fan-out leak, trusted client content type on upload,
`ListForMemberAsync` N+1, unmapped PostgreSQL `40001`/`40P01`.

## 6. Security findings and AuthZ matrix results

No new security vulnerability was found beyond B1 (availability) and B2 (availability of one transport).
Hub tokens in the query string are redacted before logging (`ChatHubBearerRedactionMiddleware`).

**AuthZ matrix, honestly stated.** The plan asked for every operation × {no auth, no `Chat.Use`,
non-member, removed member, member, admin, owner} over HTTP and the hub. That full grid was **not**
built. What is verified:

| Case | Verified where |
|---|---|
| No token → 401 | E2E (conversations list) |
| Token without `Chat.Use` → 403 | E2E (conversations list) |
| Non-member / removed member → 404, no delivery | `Private_conversations_hide_messages...`, `Realtime_audience_excludes_removed_members...`, E2E (left member) |
| Owner / administrator / member rules | `Group_owner_and_administrator_rules...`, leave tests |
| Knowing a conversation ID grants no delivery | `Knowing_conversation_id_grants_no_realtime_delivery` |

Not verified per operation: no-auth and no-`Chat.Use` for every route other than the list; hub connect
for a token without `Chat.Use`.

## 7. Status table

| Area | Before | After | Evidence | Blocker | Notes |
|---|---|---|---|---|---|
| Conversations | Works; direct reopen created duplicates | Works; one direct conversation per pair | tests, unique index | N | |
| Membership (leave, group min) | No leave; one-person groups | Leave and minimum enforced | tests | N | |
| Messages | Works | Works | suite | N | |
| Read state | Works | Works | cursor tests, E2E | N | |
| Archive | Global | Per member | migration + tests | N | legacy column kept |
| Attachments | Stuck at `PendingScan` | Works with test scanner | service tests | **Y** | not through real Host |
| Scanning | None | Port + dev fail-closed | tests | **Y** | D3 |
| SignalR | Leak, no catch-up | Per-user groups + catch-up | E2E | **Y** (B2) | WebSockets only |
| Realtime/recovery | None | Event replay by position | tests | N | |
| Authorization | Partial | Covered in parts | §6 | N | full grid missing |
| Authentication | Temporary Human JWT | Same; seam documented | Phase 4 | **Y** | Cloudflare accessor is another owner's work |
| Notifications | None | Direct + membership email | tests | N | outbox ownership open |
| Persistence/migrations | 11 | 16, verified on real Postgres | tests, snapshot | N | |
| Concurrency | Partial | 409 mapping, conflict tests | tests | N | |
| Performance | N+1 | 5 bounded queries | interceptor test | N | no load test |
| Config/ops | Half-working possible | Fail-fast | Phase 4 | N | |
| Architecture | n/a | Layering verified, tests pass | Phase 6 | N | structure debt noted |
| Tests | 32 pass / 144 unexecuted | 203/203 | §3 | N | |

## 8. Intentionally incomplete

Real scanner (D3), @mentions, reactions, typing, presence, search, push, Redis backplane, drop of the
legacy `chat_conversations.archived_at` column, frontend, full AuthZ grid, group-message
notifications. Reasons are in `decisions.md` and `phase-5-decision-docs.md`.

## 9. Unverified, and how to verify

| Item | What to do |
|---|---|
| Attachments through the real Host | Register a scanner, set `Chat:Attachments:MaxBytes`, extend `ChatHostEndToEndTests` with upload → scan → attach → download |
| Long polling and SSE transports | Fix B2, then run the E2E test with `HttpTransportType.LongPolling` |
| Migration on real production data | Run `AddChatMemberArchive` against a copy of production. It was tested only on synthetic legacy rows |
| Full AuthZ grid | Add a theory over every route × principal type |
| Frontend contract | Give the client team `client-contract-changes.md` |
| Multi-instance, load | Out of scope until D1 is answered |
| Production identity accessor | Depends on the Cloudflare Access owner |

## 10. Roadmap and decisions

| Item | Size | Depends on |
|---|---|---|
| Fix B2 (resolve hub identity from the connection's principal, not `IHttpContextAccessor`) | S | Decision below |
| Real scanner adapter | M | D3 answer |
| AuthZ grid tests | M | none |
| Contract migration dropping `chat_conversations.archived_at` | S | production backfill confirmed |
| Production identity accessor | M | other contributor |
| Attachments E2E | S | scanner |

**Decisions needed from you**
1. D3: scanner product and host/port.
2. D0 and D1: which host is production, and how many replicas.
3. B2: may the hub resolve identity from the authenticated principal? It changes the identity seam Phase 4 documented ("HTTP and SignalR share one accessor").
4. Who owns `NotificationOutbox`, and does plan §8 ("no email") forbid the D6 Chat email?
5. Q4: could real Chat data exist with duplicate direct-pair conversations? (`AddChatMemberArchive` aborts if so.)
6. Commit strategy for the uncommitted work.
