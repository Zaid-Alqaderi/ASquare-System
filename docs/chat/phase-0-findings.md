# Chat Phase 0 findings

Inspection date: 2026-09-18. Branch: `chat/phase-0-inspection`. Canonical SoT: `src/Modules/Chat` + `src/A.Square.InternalSystem.Host`. Parallel/legacy: `backend/` (not blended into decisions except as evidence of divergence).

Status words: `VERIFIED` / `UNKNOWN` / `BLOCKED` / `NOT IMPLEMENTED` (plus notes). Compiling alone is never verification of runtime deploy facts.

---

## Checklist (20 rows)

| # | Item | Finding | Evidence (file:line) | Status |
|---|---|---|---|---|
| 1 | Deployment config / replica count | No Dockerfile, compose, k8s, Helm, Bicep, or IIS/nginx manifests for Internal System Chat in this repo. CI only builds foundation solution. Replica count cannot be proven from repo → planning default D1 = 1. | Glob of Docker/k8s empty under `ASquare-System`; `.github/workflows/internal-foundation.yml:3-18,37-45`; no Redis under `src/` (contrast `backend/.../SignalRBackplane.cs`) | **UNKNOWN** (deploy); default **1** applied |
| 2 | `Chat:Persistence:Enabled` + attachment options | Committed `appsettings.json` has no Chat section. Example sets persistence **false**, empty `RootPath`, MaxBytes 25 MiB. Host wires Chat DI gated on flag. | `appsettings.json:1-12`; `appsettings.Example.json:13-23`; `ChatInfrastructureServiceCollectionExtensions.cs:17-67`; `Program.cs:20` | **VERIFIED** (committed defaults fail-closed); production values **UNKNOWN** |
| 3 | ClamAV / scanner references | No ClamAV/clamd in repo. Chat has `IChatAttachmentScanResultSink` only; production caller absent (tests invoke sink). Submission architecture locks Defender for Blob, not Chat local files. | Repo grep zero ClamAV; `ChatContracts.cs:106-116`; `ChatFeatureIntegrationTests.cs:151`; D-16 docs | **NOT IMPLEMENTED** scanner worker; ClamAV deploy **BLOCKED/UNKNOWN** |
| 4 | Attachment storage path / volumes / backup | Config key `Chat:Attachments:RootPath` must be absolute; files under `{root}/{storedFileObjectId:N}.bin`. `/storage/` gitignored. No volume mount, backup job, or free-space monitor in repo. | `ChatAttachmentStorage.cs:25-28,84-148,334-338`; `.gitignore` `/storage/`; no compose mounts | **VERIFIED** code contract; durability **UNKNOWN** |
| 5 | Reverse proxy: WebSocket, idle timeout, `access_token` in access logs | No Internal System nginx/IIS/Ingress config in this repo. Public-site nginx (Main-Website) logs full `$request` (query string) and is not Chat's proxy. Canonical host has no `UseHttpLogging`. | No Internal nginx in repo; Main-Website nginx logs `$request` (external); `Program.cs` has no HttpLogging | **UNKNOWN** for Chat edge; risk noted for Phase 1.3 |
| 6 | Rate-limiting infrastructure + host wiring | Policies, middleware, and options exist in Chat.Api. Controllers carry `[EnableRateLimiting]`. Canonical `Program.cs` does **not** call `AddChatRateLimiting`, `UseRateLimiter`, or `UseChatOperationalLimits`. Backend host does wire them. | `ChatRateLimiting.cs:12-125,140-221`; `ChatController.cs:14,113,241`; `StaffDirectoryController.cs:13`; `Program.cs:42-54` (auth only); backend `Program.cs:49,100-101` | **VERIFIED** gap on canonical host |
| 7 | `tid`/`oid` → EmployeeId; claims transformation | JWT reads `tid`/`oid` → `ExternalRequestIdentity` → `employee_identity_links` → active Employee. **No** `IClaimsTransformation` / `OnTokenValidated` / issued `employee_id` claim. Rate limit + `ChatUserIdProvider` still read `employee_id`. | `EntraAuthentication.cs:38-52,66-84`; `DatabaseCurrentEmployeeContextResolver.cs:22-30`; `MainChatActorResolver.cs:22-35`; `ChatUserIdProvider.cs:11-14`; `ChatRateLimiting.cs:130-136`; grep zero claims transformation | **VERIFIED** resolution path; **VERIFIED** missing claim for SignalR/rate keys |
| 8 | JWT bearer + `JwtBearerEvents` | Bearer configured with `MapInboundClaims=false`, issuer/audience/lifetime validation. **No** `JwtBearerEvents.OnMessageReceived` for query `access_token`. Fail-closed `InternalUnavailable` scheme if Entra incomplete. | `EntraAuthentication.cs:22-54,57-63`; grep zero `OnMessageReceived` / `JwtBearerEvents` under `src/` | **VERIFIED** setup; query-token hub auth **NOT IMPLEMENTED** |
| 9 | Test infrastructure | Three root test projects: Architecture, Functional (`WebApplicationFactory` + Testcontainers PG), PostgreSQL integration (shared fixture, migrate per DB). No test auth fake on canonical host (Entra or unavailable). Chat integration builds DI in-process with `Chat:Persistence:Enabled=true`. | `tests/A.Square.InternalSystem.*`; `InternalSystemWebApplicationFactory.cs:8-40`; `PostgreSqlFixture.cs`; `HostFoundationTests.cs`; `ChatFeatureIntegrationTests.cs:211-232` | **VERIFIED** |
| 10 | SignalR test client feasibility | Canonical `Directory.Packages.props` has **no** `Microsoft.AspNetCore.SignalR.Client`. Backend functional tests already use it + LongPolling. Feasible by adding central package + employee-linked test auth + enabled persistence/migrated DB. | `Directory.Packages.props:1-24`; `backend/.../SignalRChatBehaviorTests.cs`; `backend/Directory.Packages.props` has client package | **VERIFIED** feasible; **NOT IMPLEMENTED** on canonical tests |
| 11 | Notification / email / outbound messaging | Architecture docs describe `IEmailSender` and `notification_outbox`. **No** C# implementations in `src/` or `backend/src`. Chat has SignalR publisher only. | Grep; `docs/architecture/OPERATIONS_AND_TESTING.md`; `ChatContracts.cs` `IChatEventPublisher` | **BLOCKED** for email delivery (no module); SignalR **VERIFIED** |
| 12 | Client consuming Chat / hub | Canonical Next.js portal under `frontend/`: REST client + raw WebSocket calling `JoinConversation`. Legacy backend wwwroot app. Fixture API mocks REST. Main-Website has no Chat usage. | `frontend/src/services/internal-api.ts:215-231`; `ManagementPages.tsx:269-275`; `backend/.../wwwroot/internal/app.js`; Main-Website SYSTEM_DESIGN out-of-scope note | **VERIFIED** client in-repo |
| 13 | Metrics / tracing / logging / health | Health: `/health/live`, `/health/ready` (EF). Chat uses `ILogger` for fan-out/reconcile/deadline. No OpenTelemetry/metrics wiring in `src/`. | `Program.cs:45-52`; `InternalPersistenceExtensions.cs:44-47`; `SignalRChatEventPublisher.cs:27-29`; docs SYSTEM_DESIGN OpenTelemetry target | **VERIFIED** minimal; OTel **NOT IMPLEMENTED** |
| 14 | `sequence` in messages vs events | **Messages:** monotonic per-conversation sequence allocated as `latest+1` under Serializable send (`EfChatRepository.cs:369-376`), unique index `(conversation_id, sequence)`. **Events:** message create/update/delete reuse **message** sequence; `read.updated` stores the **read cursor**; `conversation.membershipChanged` stores **sequence = 0**. Event sequence is **not** a shared gapless counter with messages. | `EfChatRepository.cs:406,750,814,860,996-1000`; `ChatEntityModelContributor.cs:161,187`; check constraint event types L178 | **VERIFIED** — Phase 3 must not invent a second counter without approval; membership events at 0 break naive `events?afterSequence=` if treated as message sequences |
| 15 | Membership visibility fields | `visible_from_sequence` + `last_read_sequence` on members. Gates message history (`Sequence >= VisibleFromSequence`), unread counts, and rejoin starts at `latest+1`. | `ChatEntities.cs:53-55`; `EfChatRepository.cs:71-75,471-472,531-542,955-975`; check constraint `ChatEntityModelContributor.cs:103-105` | **VERIFIED** |
| 16 | Group-size / owner rules | Domain: title + distinct members only — **no** min size. Runtime: creator Owner, others Member; Owner-only role/transfer; cannot remove Owner without transfer; Direct immutable membership. Single-member groups allowed today. | `ChatConversation.cs:80-107`; `EfChatRepository.cs:240-288,519-645`; frontend `ManagementPages.tsx:277` | **VERIFIED** current; conflicts with D8 default |
| 17 | Callers of `JoinConversation` / `LeaveConversation` | Join used by canonical frontend ChatPage and legacy portal/tests. Leave: **no** frontend callers found. Delivery today is conversation-group based after join. | `ChatHub.cs:51-70`; `ManagementPages.tsx:275`; grep LeaveConversation empty under `frontend/` | **VERIFIED** — clients depend on join |
| 18 | Build / test / format commands | CI parity commands documented below. Baseline execution results recorded in “Baseline test report”. Docker required for Testcontainers. | `internal-foundation.yml:34-45`; `global.json` SDK 10.0.400 | See baseline section |
| 19 | EF migration head + pending model | Head: `20260913160311_AddChatAndFileStorageFoundation` after `20260903050237_InitialInternalFoundation`. Chat tables in `internal` schema. Pending-model command uses Persistence project + design-time factory (no startup project). | `Migrations/` files; `InternalModelConfigurationCatalog.cs:12-17`; `MIGRATION_STRATEGY.md` pattern; CI L45 | **VERIFIED** head; pending-check result in baseline |
| 20 | Audit findings still reproduce? | All major 18 Sep audit findings still match canonical `src/` code (see table below). Doc drift (tenant/object vs EmployeeId) still present in some docs. Migration stream **does** include Chat (older integration notes that said otherwise are stale). | Audit canvas + files cited in §Audit reproduction | **VERIFIED** still open except closed “AddSignalR before MapHub” |

---

## Audit finding reproduction (row 20 detail)

| Audit finding | Still true on `src/`? | Evidence |
|---|---|---|
| Rate limiting / body caps / deadlines unwired | **Yes** | `Program.cs` lacks registration; attributes present |
| Identity key reads nonexistent `employee_id` | **Yes** | `ChatUserIdProvider.cs:11-14`; Entra only tid/oid |
| WebSocket JWT `access_token` | **Yes** (missing) | No `OnMessageReceived` |
| Removed members stay in SignalR groups | **Yes** | Join-only membership check; group fan-out |
| Content-Type / download hardening gaps | **Yes** | `SafeContentType` accepts client type; download sets disposition attachment but not nosniff/CSP (`ChatController.cs:280-282`) |
| Hub/HTTP display-name mismatch | **Yes** | Hub requires DB name (`MainChatActorResolver.cs:33-35`); HTTP falls back (`ChatController.cs:287-290`) |
| 40001/40P01 unhandled | **Yes** | Only 23505 handled in send/direct |
| Concurrency exceptions unmapped for membership/archive | **Yes** | Only role change + edit/delete catch `DbUpdateConcurrencyException` |
| Attachment no concurrency token | **Yes** | No `RowVersion` on `ChatAttachmentEntity` |
| Reconciler deletes bytes before commit | **Yes** | `ChatAttachmentReconciliation.cs:52-66` |
| Global archive by any member | **Yes** | Conversation `ArchivedAt` |
| Single-member / weak group invariants | **Yes** | CreateGroup allows creator-only |
| Realtime message-only | **Yes** | Publish only on create/update/delete |
| No event catch-up endpoint | **Yes** | No `/events` route |
| Multi-instance SignalR | **Yes** (no backplane on src) | Depends on D1 |
| No scanner caller | **Yes** | Only tests |
| Stuck PendingScan | **Yes** (no timeout worker) | Uploads remain PendingScan |
| Storage durability unknown | **Yes** | Config-only |
| N+1 `ListForMemberAsync` | **Yes** | Per-conversation queries in loop |
| Swallowed publish failures / no metrics | **Yes** | Warning log only; no metrics |
| Use cases in `EfChatRepository` | **Yes** | Architecture |
| Infrastructure not an assembly | **Yes** | Compile-link into Persistence |
| Architecture tests missing Chat rules | Partially | Foundation architecture tests exist; Chat-specific handler rules not yet |

---

## Baseline test report

### Environment

| Item | Value |
|---|---|
| Repo | `/Users/asstorer/Desktop/ASquare/ASquare-System` |
| Branch | `chat/phase-0-inspection` |
| HEAD (at Phase 0 start) | `0c67d5e42293e37004743da8fbd645c5c8221925` (`0c67d5e Merge remote-tracking branch 'origin/ghaith' into ghaith`) |
| SDK | `10.0.400` (`dotnet --version`) |
| Docker | Client present; daemon access required for Testcontainers (baseline run records success/failure) |
| Pre-existing dirty tree (not from Phase 0) | Modified `.gitignore`; deleted Submissions + WebsiteIntegration sources; untracked `src/Modules/Chat/identity.txt` |

### Commands (CI parity)

```bash
dotnet tool restore
dotnet restore A.Square.InternalSystem.slnx --locked-mode
dotnet build A.Square.InternalSystem.slnx --configuration Release --no-restore
dotnet test A.Square.InternalSystem.slnx --configuration Release --no-build
dotnet format A.Square.InternalSystem.slnx --verify-no-changes --no-restore
dotnet ef migrations has-pending-model-changes \
  --project src/Infrastructure/A.Square.InternalSystem.Persistence/A.Square.InternalSystem.Persistence.csproj \
  --no-build --configuration Release
```

Optional (not primary baseline; branch/commit gated): `scripts/verify-six-features.sh`.

### Results

| Command | Exit | Result |
|---|---|---|
| `dotnet tool restore` | 0 | `dotnet-ef` 10.0.11 available |
| `dotnet restore ... --locked-mode` | 0 | All projects restored |
| `dotnet build ... Release --no-restore` | **1** | **FAILED** — 3 errors in `BusinessFeatures/WebsitePublicReadController.cs` (`CS0234`/`CS0246`: missing `WebsiteIntegration`). Chat Domain/Application/Api/Persistence and Persistence assembly **did** build. Pre-existing: working tree already had `WebsiteIntegration` sources deleted before Phase 0. |
| `dotnet test` ArchitectureTests | **2** | 11 total: **8 succeeded, 3 failed**. Failures all: `Production assembly was not built: .../Host.dll` — cascade of the Host build failure above, not Chat-logic failures. |
| `dotnet test` PostgreSqlIntegrationTests | **0** | **31 succeeded, 0 failed** (includes Chat feature + foundation persistence tests; Docker OK) |
| Full solution `dotnet test` | **not run** | Blocked by Host/BusinessFeatures build break |
| `dotnet format ... --verify-no-changes` | **2** | Pre-existing WHITESPACE/CHARSET on Chat migration Down(), IMPORTS ordering on several Chat/Host files, plus same WebsiteIntegration CS0246 errors while analyzing FunctionalTests |
| `dotnet ef migrations has-pending-model-changes` | **0** | `No changes have been made to the model since the last migration.` Head remains `20260913160311_AddChatAndFileStorageFoundation` |
| Docker daemon | OK | Confirmed on host terminal (`DOCKER_OK`) |

**Architecture failures (names):**
1. `Exactly_one_context_and_snapshot_with_one_serial_migration_stream_exist_in_all_production_assemblies`
2. `Identity_link_request_contract_has_only_approved_production_consumers`
3. `Employee_has_no_job_title_and_production_sources_declare_no_password_or_secret_fields`

All three fail only because `A.Square.InternalSystem.Host.dll` is missing after the WebsiteIntegration delete.

**Baseline verdict:** Chat PostgreSQL suite is green. Solution-level CI parity is **red for pre-existing reasons unrelated to Phase 0 docs**. Restore WebsiteIntegration (or remove the broken consumers) before Phase 1 expects a green full build.

Logs: `/tmp/chat-phase0-restore.log`, `/tmp/chat-phase0-build.log`, `/tmp/chat-phase0-arch-tests.log`, `/tmp/chat-phase0-pg-tests.log`, `/tmp/chat-phase0-format.log`, `/tmp/chat-phase0-ef.log`.

---

## BLOCKED / UNKNOWN — exact human questions

1. **D0:** Is production Chat served by `src/A.Square.InternalSystem.Host` or `backend/A.Square.InternalApi.Host`?
2. **D1:** What is the production replica count for that host?
3. **D2:** Will launch enable `Chat:Persistence:Enabled=true` with a durable absolute attachment root?
4. **D3:** Confirm ClamAV (host/port/sidecar) for Chat, or choose another scanner?
5. **D5:** Auto-unarchive a member when they receive a new message after archiving?
6. **D6:** Who owns mention email delivery, and what port should Chat call?
7. **D8:** Enforce creator + ≥1 other and refuse removals that leave fewer than 2 active members?
8. **D9:** After per-user SignalR delivery, deprecate `JoinConversation` as no-op for one release while updating `frontend/` in the same window?
9. **Proxy (row 5):** What edge terminates TLS/WebSockets for `/hubs/chat`, idle timeout, body size limit, and does access log include query strings (`access_token` risk)?
10. **Storage (row 4):** Is `RootPath` on a persistent volume with backup and free-space monitoring?

---

## Phase 0 deliverable note

Only documentation under `docs/chat/` is intentionally changed in this phase. Pre-existing dirty files listed above are **out of scope** and must not be attributed to Phase 0.
