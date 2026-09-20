# Chat Phase 2 — Debug, Complete & Harden (Cursor Master Plan)

**Source of truth:** the completed Chat audit + Chat-vs-Identity/Organization comparison.
**Mode:** audit → implementation. Finish the existing Chat architecture. **Do not redesign it.**

---

## 0. How you (Cursor) must work

1. **Plan first.** Before touching code, inspect the current implementation and tests, then produce a written plan for every phase below (files to change, tests to add, risks). Stop and wait for approval of the plan.
2. **Then execute one phase at a time.** After each phase: run relevant tests, then STOP and output the **Phase Report** (template in §9). Do not start the next phase until told.
3. Inspect before changing. Run tests after each logical fix.
4. Do not commit.

## 1. Global rules

| Rule | Detail |
|---|---|
| No architecture rewrite | Keep `IChatRepository` / `EfChatRepository`. Do NOT add CQRS handlers to match Identity. |
| Keep boundaries | Domain / Application / Persistence(+Configuration) / Api. Host = composition root. |
| No cross-project moves | Only if required to fix a concrete architectural problem, and justify it. |
| Reuse, don't duplicate | Reuse Identity, Organization, and shared `/storage` infrastructure. |
| Tests | Do not weaken tests. Do not change behavior just to pass tests. Add regression tests for every bug fixed. |
| Scope | No unrelated changes outside Chat (except the shared-storage/Identity seams explicitly listed). |
| No speculation | No indexes, optimizations, retries, or features without evidence. No dead API surface left behind. |

## 2. Current state (from audit)

| Area | State |
|---|---|
| Core messaging, membership, roles, ownership, read cursors, idempotency | Working |
| Schema + migration (`AddChatAndFileStorageFoundation`) | Working |
| Rate limits, payload caps, download hardening | Working |
| Attachments | Code complete, but **no scanner caller** → stuck at `PendingScan` |
| `ChatAttachmentReconciliation` | Deletes file bytes **before** DB commit (crash window) |
| Concurrency | Only PG `23505` handled on send/direct. `40001`/`40P01` unmapped. Membership/archive lack `DbUpdateConcurrencyException` handling (role change has it). Attachment entity has no concurrency token. |
| SignalR | `user:{employeeId}` is authoritative. Publisher still sends to `chat:{conversationId}` (leak, compat). Deprecated `JoinConversation`/`LeaveConversation` no-ops remain. `AbortWhenExpiredAsync` is fire-and-forget. |
| Realtime coverage | Only `message.created/updated/deleted`. Membership + read events are DB-only. |
| Recovery | `chat_message_events` written, **no catch-up API** |
| `alsoIncludeEmployeeId` | Exists on audience, never used (always null) |
| Auth | `TemporaryHumanJwtExternalRequestIdentityAccessor` (temporary) |
| Config | `Chat:Persistence:Enabled=false`, empty `Chat:Attachments:RootPath` |
| Perf | `ListForMemberAsync` N+1 per conversation. `OperationPermitLimit` default = 2. |
| Scale-out | No SignalR backplane |
| Notifications | Chat not connected to `NotificationOutbox` |
| Upload | `SafeContentType` trusts client Content-Type (no sniffing) |

---

## Phase 0 — Baseline (no code changes)

Run Chat tests + relevant solution tests. Do not modify tests.

Output:

```text
Build:
Tests:
Failures:
Warnings:
Known runtime blockers:
```

---

## Phase 1 — Attachment pipeline (storage reuse → scanner → reconciliation → upload validation)

**Order matters: storage first, because reconciliation deletes bytes on that path.**

### 1.1 Reuse shared `/storage` (do not create a second storage system)

First trace how **Submissions** consumes shared storage:

```text
Submissions → Storage abstraction → implementation → file write → stored_file_objects metadata
```

Document: interfaces, implementation used, path generation, write/read/delete, metadata, storage roots config, error handling, cleanup, existing security guarantees.

Then review `ChatAttachmentStorage.cs`:

- Chat already uses shared `stored_file_objects` metadata. Determine exactly what is **duplicated** (likely the physical write/read/delete path, root, naming, path safety).
- Refactor it into a **Chat-specific adapter around the existing Storage infrastructure**.
- Do NOT invent: a new storage root system, file naming strategy, storage abstraction, second filesystem adapter, or duplicate path/security logic.

Stays inside Chat: attachment ownership, `PendingScan`/`Clean`/rejected states, message association, membership authorization, download authorization.

Target flow:

```text
Upload → Chat validates → shared Storage writes → stored_file_objects
→ chat_attachments = PendingScan → Scanner → Clean/Rejected
→ attach to message → authorized download → shared Storage reads
```

### 1.2 Scanner boundary

- Keep `IChatAttachmentScanResultSink` as the application boundary.
- Add a **replaceable scanner adapter/service** at the infrastructure boundary (no scanner code in the repository).
- Results flow only through the existing sink.
- Both gates must be set by the scanner path: chat `ScanState == Clean` **and** storage `ScanStatus == Clean`.
- Infected/unsafe/error results must never become `Clean`.
- If no real scanner (ClamAV etc.) yet: implement an isolated **dev/test scanner that fails closed** — enabled only in Development; outside Development, Chat must refuse to start/enable attachments without a real scanner config. Never silently mark uploads clean.
- Do NOT weaken the `PendingScan` gate.

### 1.3 Reconciliation race

Audit `ChatAttachmentReconciliation.cs`. Determine the exact failure window (bytes deleted before DB commit). Fix ordering/transaction behavior so a crash cannot leave DB and filesystem inconsistent. Prefer: commit DB state first, then delete bytes, with a retryable cleanup for leftovers. Add a regression test if practical.

### 1.4 Upload content validation

`SafeContentType` trusts the client. Add server-side validation consistent with the existing download allowlist (sniff/allowlist), following shared-storage conventions if they exist.

### 1.5 Attachment concurrency

Add a concurrency token to the attachment entity if scan-result application or reconciliation can race (needs migration — keep it minimal and verify snapshot consistency).

### Phase 1 verification

- Existing Submissions storage tests still pass.
- Chat attachment tests pass; add tests proving Chat goes through the shared storage boundary.
- Verify upload / download / delete / abandoned-attachment cleanup.
- `PendingScan` still blocks attaching to a message.
- Unauthorized users cannot download.
- Infected/rejected never reaches `Clean`.

---

## Phase 2 — SignalR correctness, realtime contract, catch-up

### 2.1 Remove the leak

- Remove publishing to `chat:{conversationId}` from `SignalRChatEventPublisher`.
- Remove deprecated `JoinConversation` / `LeaveConversation` if no caller remains (check client code/tests first).
- Fix or justify `AbortWhenExpiredAsync` fire-and-forget (exceptions must be observed/logged; expired tokens must not keep connections).
- Tests proving: removed member gets no future messages; new member only receives from correct visibility point; knowing a conversation ID grants nothing; only the per-user audience is authoritative.

### 2.2 Realtime delivery contract (document + test)

For each event decide and document in a short table: **recipients / removed member behavior / new member behavior / persisted? / best-effort? / client recovery path**.

Events: `message.created`, `message.updated`, `message.deleted`, `conversation.membershipChanged`, `read.updated`.

Do not auto-broadcast everything. Publisher may stay best-effort (durable row is source of truth).

### 2.3 `alsoIncludeEmployeeId`

Determine why it exists. If needed for a legitimate "notify removed member once" → wire it and test. If obsolete → remove cleanly. No dead API surface. (Decide together with 2.2 membership realtime.)

### 2.4 Minimal catch-up mechanism

Chat-specific only, not a generic event system. Smallest thing that lets a client recover after SignalR disconnect, refresh, mobile reconnect, temporary server failure. Prefer replaying durable `chat_message_events` (per-member, visibility-filtered, cursor-based) or authoritative state fetch. Implement only what the current client contract needs. Authorization must match live delivery (removed members get nothing new; visibility point respected).

---

## Phase 3 — Correctness & authorization hardening

### 3.1 Concurrency

Audit all ops for `DbUpdateConcurrencyException`, PG `40001`, `40P01`, `23505`: direct create, message idempotency, membership add/remove, role change, ownership transfer, archive/unarchive, read cursor.

- Classify each op: safe-to-retry vs return-conflict. Do not blindly retry.
- Map DB failures to the existing `ChatOperationResult` error model consistently.
- Add regression tests for each newly handled race.

### 3.2 Authorization matrix

For every operation verify the chain:

```text
authentication → Chat.Use → actor resolution → resource authorization → operation
```

Operations: conversation (create/list/archive/unarchive), membership (add/remove/role/transfer), messages (send/list/edit/delete/read cursor), attachments (upload/attach/download), SignalR connect.

Special attention: removed members, archived conversations, direct conversations, ownership transfer, attachment access, message access, hub connections. Add tests where gaps are found.

### 3.3 Query/performance

Confirm the `ListForMemberAsync` N+1 (with evidence), fix with projection/join preserving authorization semantics. Review indexes (membership, message sequence, direct-pair uniqueness, event lookup, attachment lookup) — **add none without query-pattern evidence**.

### 3.4 Operation limits

Find where `OperationPermitLimit = 2` applies and why. Check for false throttling and whether different ops need different limits. Do not just increase it. Change only with a test proving the intended behavior; otherwise leave it.

---

## Phase 4 — Identity integration & configuration

### 4.1 Identity

Inspect existing Identity/Access work. Determine the correct production identity boundary. Replace **only** the temporary Chat dependency on `TemporaryHumanJwtExternalRequestIdentityAccessor` if the final boundary exists. If it does not exist yet: **document the seam and stop — do not invent another auth system.**

Chat must keep resolving: `authenticated identity → Identity employee → Organization employee → ChatActor`. Verify HTTP and SignalR use the same authoritative identity. No second user/employee system.

### 4.2 Configuration

- Audit `appsettings.Example.json` + Host config for `Chat:Persistence:Enabled` and `Chat:Attachments:RootPath` (and scanner config from Phase 1).
- No hard-coded environment-specific paths.
- **Fail fast with a clear error** if Chat is enabled without required attachment/storage/scanner config. Enabling Chat must never produce a half-working setup.
- Chat may stay disabled by default.

---

## Phase 5 — Decision docs (NO code unless trivially required)

Produce a short `docs/chat-decisions.md` (or existing docs location) covering:

| Topic | Deliverable |
|---|---|
| Notifications | Inspect existing `NotificationOutbox`. If Chat integration is already cleanly supported, reuse it. Otherwise document the missing boundary. Do NOT create a second outbox. |
| SignalR scale-out | Single vs multi-instance. Do not add Redis/backplane speculatively. Document the limitation, or the minimal mechanism if multi-instance is required. |
| Product gaps | Classify each as `CURRENT PHASE` / `LATER` / `NOT REQUIRED`: per-user archive, self-leave, group-size invariants (single-member groups), reactions, typing, presence, search, push, email, expose `FindDirectAsync`, staff role taxonomy (`ChatStaffBusinessRole` currently unused). |
| Structure debt | Note the `Persistence` project compiling the `Infrastructure` folder (confusing naming) as monitor-only. Do NOT refactor now. |

---

## Phase 6 — Architecture check & final verification

### 6.1 Architecture verification

Compare Chat against `src/Modules/Identity` and `src/Modules/Organization`. Confirm:

```text
API → Application → Domain
Persistence(+Configuration) → EF / external adapters
```

- Chat does not bypass Identity; does not duplicate Organization employee data.
- Host remains composition root; central persistence catalog correct.
- API thin; SignalR is transport only; no business rules in the Hub; persistence behind application abstractions.
- Architecture tests still pass.

### 6.2 Final test run

Chat build, Chat tests, relevant Identity + Organization tests, persistence/migration tests, Host integration tests, full solution if practical.

### 6.3 End-to-end flows to verify

```text
Login → Chat.Use → create direct conversation → connect SignalR → send message
→ persist message + event → realtime delivery → read → read cursor persisted
```

```text
Upload → PendingScan → Scanner → Clean → attach to message → download
```

```text
Add member → persisted → member has access → remove member
→ loses access → receives no future messages
```

---

## 7. Phase order (strict)

```text
0 Baseline → 1 Attachments/storage → 2 SignalR + catch-up
→ 3 Correctness + authZ → 4 Identity + config → 5 Decision docs → 6 Verify
```

## 8. Do NOT do

- Rewrite Chat to handler/CQRS style
- Refactor the fat repository
- Build a generic event system
- Add email/push/typing/presence/reactions/search
- Add Redis/backplane without a multi-instance requirement
- Add indexes or retries without evidence
- Create a second storage, auth, or outbox system

## 9. Phase Report template (output after every phase, then STOP)

```text
Phase:
What was already working:
What was actually broken (with file/line evidence):
What changed (files):
Tests added/updated:
Test results (commands + pass/fail):
Deviations from plan + why:
Open risks / questions for review:
```

## 10. Final report (after Phase 6)

Sections: A. Already working · B. Actually broken · C. Changed · D. Intentionally incomplete · E. Current architecture · F. Identity/Organization compatibility · G. Security status · H. Persistence/migration status · I. SignalR status · J. Attachment/scanning status · K. Test results

| Area | Before | After | Notes |
|---|---|---|---|
| Conversations | | | |
| Membership | | | |
| Messages | | | |
| Read state | | | |
| Attachments | | | |
| Scanning | | | |
| SignalR | | | |
| Authorization | | | |
| Authentication | | | |
| Notifications | | | |
| Persistence | | | |
| Concurrency | | | |
| Tests | | | |
| Production readiness | | | |

Do not claim "production ready" unless the remaining risks justify it.

**Fix the existing Chat system. Do not redesign it.**
