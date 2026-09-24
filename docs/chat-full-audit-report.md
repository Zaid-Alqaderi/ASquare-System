# Chat full audit report

Date: 2026-09-20. Branch `feature/authentication-system` (nothing pushed). Evidence tags: **VERIFIED** (ran it),
**READ** (code only), **UNVERIFIED** (could not check, with the reason).

## 1. Executive verdict

- **State:** Chat works end to end on the real Host with real PostgreSQL, Identity token validation and SignalR on all three transports, including attachments scanned inline: **264 automated tests pass, 0 failed, 0 skipped**, and a 178-cell authorization grid finds no bypass.
- **Can the frontend start:** **GO WITH CAVEATS.** The contract is documented (`chat-frontend-handoff.md`) and stable enough to build against; the caveats are the browser login flow (not exercised) and that shapes may still change (every change is logged in `chat-client-contract-changes.md`).
- **Can it be enabled in production today:** no. Blockers: production ClamAV deployment, the production identity accessor (still the temporary Human JWT), and deployment decisions (D0 host, D1 replicas).
- **Found and fixed this run:** two real production bugs (B1 shared `DbContext` in middleware, B2 hub identity on long polling) and two latent ones (B8 false throttling, B9 attachment cleanup starvation).

## 2. Environment

| Could run | Could not run |
|---|---|
| .NET 10 build; all test assemblies; PostgreSQL 17 via Docker Desktop (started during the session); `dotnet ef` snapshot check and SQL scripts; the real Host in-process with Chat enabled; a real SignalR client on WebSockets, SSE and Long Polling; a **real ClamAV daemon** (`clamav/clamav:stable`, amd64 under emulation on Apple Silicon) against the scanner client | A browser or frontend (none exists); the real login/MFA screens; ClamAV inside the Host (the Host test used a protocol-accurate fake clamd); Cloudflare Access; multiple instances; load |

`dotnet test` reports "Zero tests ran" (xUnit v3 / Microsoft.Testing.Platform). Tests were run by executing each
test assembly directly.

## 3. Results

| Assembly | Start of the audit (no Docker) | After Docker | Final |
|---|---|---|---|
| Architecture | 10/11 | 11/11 | **11/11** |
| FileStorage | 14/14 | 14/14 | **14/14** |
| Functional (real Host) | 8/72 | 78/78 | **89/89** |
| PostgreSQL integration | 0/80 | 94/95 | **150/150** (includes the real-clamd test) |
| **Total** | 32 passed, 144 unexecuted | 197/198 | **264 passed, 0 failed, 0 skipped** |

Build: 0 warnings, 0 errors. EF snapshot matches the model. 17 migrations in one stream, applied to real PostgreSQL by the
fixture on every run; the two newest roll back and re-apply cleanly (VERIFIED).

## 4. Capability map

| Feature / endpoint | Works? | Evidence | Limits |
|---|---|---|---|
| List / create direct / create group / archive / unarchive | Yes | VERIFIED: integration + E2E + grid | Direct is find-or-create and reused; group needs ≥ 2 members |
| Membership: add / remove / role / transfer / leave | Yes | VERIFIED: integration, concurrency, grid | Owner must transfer before leaving; direct immutable |
| Messages: send / list / edit / delete | Yes | VERIFIED | Edit/delete: author, 15 min, `expectedVersion`; idempotent on `clientMessageId` |
| Read cursor + unread counts | Yes | VERIFIED (monotonic under concurrency, E2E) | |
| Replay (catch-up) | Yes | VERIFIED (E2E, per transport) | Visibility-filtered |
| Hub `/hubs/chat` | Yes | VERIFIED on WebSockets, SSE, Long Polling | Single instance; closed when the 15-min token expires |
| Attachments upload / attach / download | Yes | VERIFIED on the real Host with a fake clamd; scanner client VERIFIED against real ClamAV | 25 MB default; 13 allowed types |
| Inline scanning, fail closed | Yes | VERIFIED (clean, EICAR, scanner down, timeout, error) | |
| Staff directory | Yes | VERIFIED (auth), READ (search) | |
| Email notifications | Off by default | VERIFIED (flag) | In-app only |

**How to enable Chat, step by step**
1. `Chat:Persistence:Enabled=true` in host configuration (environment variable or appsettings; read at startup).
2. Apply the 17 migrations. `AddChatMemberArchive` aborts with a clear message if a pair has duplicate direct conversations.
3. Set a durable absolute `FileStorage:RootPath`.
4. Attachments (optional): `Chat:Attachments:MaxBytes` from 1 byte to 100 MB and `Chat:Attachments:Scanner:{Provider=ClamAv, Host, Port, TimeoutSeconds}`; run clamd with `docker compose -f docker-compose.clamav.yml up -d`. Outside Development/Testing the Host refuses to start without a valid scanner. `MaxBytes=0` disables attachments.
5. Grant `Chat.Use` to the relevant Identity roles; each employee needs an active Organization employee linked in `employee_identity_links`.
6. Run one Host instance.

## 5. Bug register

| ID | Severity | Area | File | Repro | Impact | Status | Evidence |
|---|---|---|---|---|---|---|---|
| B1 | **High** | Identity middleware | `ChatEmployeeIdentityMiddleware.cs` (constructor took the scoped `ICurrentEmployeeContextResolver`) | Two overlapping Chat requests | One `DbContext` captured for the app's lifetime: "A second operation was started on this context", 500s | **Fixed** `b08e5fe` | `HostScopeValidationTests` failed before ("Cannot resolve scoped service"), passes after |
| B2 | Medium | Hub identity | `ChatActorResolver.cs` read identity via `IHttpContextAccessor` | Connect over long polling | Actor null, connection closed with no error | **Fixed** `7cec6c1` | `Hub_connects_...on_every_transport`: LongPolling failed before, all three pass |
| B8 | Medium | Rate limiting | `ChatRateLimiting.cs:31` (`OperationPermitLimit = 2`, no queue) | Five parallel reads (a screen load) | 30 of 50 reads got 429 | **Fixed** `1ad0675` (8 concurrent + queue 16) | test failed first, passes after |
| B9 | Medium | Attachment cleanup | `ChatAttachmentReconciliation.cs` (deleted rows never left the candidate window) | More finished rows than the per-cycle window | Newer abandoned uploads' bytes never removed | **Fixed** `feb6a3a` (`storage_removed_at`) | repro test failed first |
| B3 | Medium | Archive | `EfChatRepository` | One member archives | Archived for everyone; blocked send/membership; duplicate direct conversation | **Fixed** `c161747` | tests + migration tests |
| B4 | Medium | Membership | `RemoveMemberAsync` only | Member wants to leave | No self-leave | **Fixed** `c161747` | leave tests |
| B10 | Medium | Attachments | scan worker + no real scanner | Upload a file | Stuck at `PendingScan` with no way to become usable | **Fixed** `feb6a3a` (inline ClamAV) | scanner and E2E tests |
| B11 | Low | Notifications | `EfChatRepository` email enqueue | Send a direct message | Emails contradicted the "in-app only" decision | **Fixed** (flag off by default) | `Chat_queues_no_email_unless...` |
| B5 | Low | Groups | `CreateGroupAsync` | Create with no other member | One-person group | **Fixed** `c161747` | test |
| B6 | Low | Tests | migration lists and count (four times) | Add a migration | Stale expectations | **Fixed** | this run |

Earlier phases (`d9305dd`, see `chat/phase-3-hardening.md`): reconciliation deleting bytes before the database commit,
the `chat:{conversationId}` fan-out leak, trusted client content type on upload, `ListForMemberAsync` N+1, unmapped
PostgreSQL `40001`/`40P01`.

## 6. Security findings and AuthZ grid

No new security vulnerability found. B1 and B2 were availability defects; neither exposed data.

**AuthZ grid (VERIFIED, `chat/authorization-grid-results.md`):** 178 cells over HTTP against the real Host, every
operation × {no auth, no `Chat.Use`, non-member, removed member, member, admin, owner}, plus archived-conversation
and direct-conversation variants, plus a hub test (connect refused without a token or `Chat.Use`; non-members and
removed members receive nothing live). **178 of 178 match the documented rules; 0 bypasses.** One ordering quirk:
`attach` returns 503 to anyone who is not the uploader, including non-members, because attachment resolution runs
before the membership check; it reveals nothing about resources.

Other verified security controls: hub tokens redacted from the query string before logging; attachments are private
to current members, download headers hardened; fail-closed scanning; startup refuses unsafe scanner configuration.

## 7. Status table

| Area | Before | After | Evidence | Production blocker | Notes |
|---|---|---|---|---|---|
| Conversations | Duplicate directs after archive | One direct per pair; archive per member | VERIFIED | N | |
| Membership (leave, group min) | No leave; 1-person groups | Both enforced | VERIFIED | N | |
| Messages | Works | Works | VERIFIED | N | |
| Read state | Works | Works | VERIFIED | N | |
| Archive | Global | Per member, not a lock | VERIFIED | N | legacy column kept |
| Attachments | Stuck `PendingScan` | Inline scan, `Clean` or fail | VERIFIED (fake clamd in Host) | **Y** | needs production clamd |
| Scanning | None | ClamAV inline, fail closed | VERIFIED (real clamd vs client) | **Y** | production deployment |
| SignalR | Leak; long polling broken | Per-user groups; 3 transports | VERIFIED | N | single instance |
| Realtime / recovery | None | Replay by position | VERIFIED | N | |
| Authorization | Partial | Full grid, no bypass | VERIFIED | N | |
| Authentication | Temporary Human JWT | Same; seam documented | READ | **Y** | production accessor is another owner's work |
| Notifications | Email to employees | In-app only (email off) | VERIFIED | N | outbox ownership only matters if enabled |
| Persistence / migrations | 11 | 17, rollback + reapply verified | VERIFIED | N | |
| Concurrency | Partial | 40001/40P01/23505/concurrency mapped for all mutating ops | VERIFIED (fault injection, 25 cases) | N | |
| Performance | N+1 | 5 bounded queries; no false throttling | VERIFIED | N | no load test |
| Config / ops | Half-working possible | Fail-fast on storage root and scanner | VERIFIED | N | |
| Architecture | n/a | Layering verified, tests pass | VERIFIED (arch tests), READ | N | `Chat.Infrastructure` folder compiled into `Chat.Persistence` (monitor only) |
| Tests | 32 pass / 144 unexecuted | 264/264 | VERIFIED | N | |

## 8. Intentionally incomplete

Typing, presence, reactions, search, push and email notifications, @mentions, Redis backplane (single instance),
dropping the legacy `chat_conversations.archived_at` column (later contract migration), the Cloudflare identity
accessor (another owner), the frontend.

## 9. Unverified, and how to verify

| Item | Why not checked | What to do |
|---|---|---|
| Browser cookie login through the real login/MFA screens | No frontend; tests mint the same JWT through Identity's issuer | Log in through the real flow, then call Chat with the cookie |
| ClamAV inside the Host | The Host test used a protocol-accurate fake | Start `docker-compose.clamav.yml`, set the scanner config, upload the EICAR file via the API |
| Production clamd (signature updates, sizing) | Infrastructure outside the repo | Deploy and monitor |
| `AddChatMemberArchive` on production data | Tested on synthetic legacy rows only | Run against a copy of production first |
| Multi-instance and load | Out of scope (single instance) | Load test; add a backplane only if replicas > 1 |
| Production identity accessor | Not built | Depends on the Cloudflare Access owner |
| Frontend contract | No frontend | Give the team `chat-frontend-handoff.md` and fix gaps they find |

## 10. Roadmap and decisions

| Item | Size | Depends on |
|---|---|---|
| Deploy clamd and run the Host attachment E2E against it | S | production infra |
| Production identity accessor | M | Cloudflare Access owner |
| Contract migration dropping `chat_conversations.archived_at` | S | backfill confirmed on production data |
| Load test and, if needed, SignalR backplane | M | D1 replica count |
| Optional features (typing, presence, reactions, search) | L | product |

**Decisions still needed:** D0 (which host is production), D1 (replica count), who owns `NotificationOutbox` if email
is ever enabled, whether to enable email for direct messages later, and when to drop the legacy archive column.
