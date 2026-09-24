# Chat Phase 5 — Decision docs

Documentation only. No code, migration or configuration was changed in this phase.

Evidence is from the `src/` tree at the time of writing. Classifications marked **PROPOSED** are
recommendations that need a product owner to confirm; they are not decisions.

---

## 5.1 Notifications

### Finding: `NotificationOutbox` is reused; no second outbox exists

| Aspect | State |
|---|---|
| Outbox table | `NotificationOutbox`, owned by `Website.Submissions.Domain` |
| Chat write path | `INotificationOutboxWriter` (`Persistence.Abstractions`) → `EfNotificationOutboxWriter` (`Persistence`) |
| Atomicity | `EfChatRepository` enqueues into the EF change tracker before `SaveChangesAsync`, so the outbox row commits with the Chat mutation |
| Triggers implemented | Direct-conversation message (`ChatDirectMessage`), member added (`ChatMemberAdded`), member removed (`ChatMemberRemoved`) |
| Delivery | `NotificationOutboxBackgroundService` (Submissions worker), email templates for the three Chat types |
| Constraint | `ck_notification_outbox_aggregate_type` expanded to `ChatMessage` / `ChatMembership` (`20260919120000_ExpandNotificationOutboxAggregateTypes`) |
| Test / disabled wiring | `NoopNotificationOutboxWriter` in `ChatNotificationConstants.cs` |

This matches `decisions.md` D6 (`IMPLEMENTED (partial)`). Nothing to add to the plan's
"reuse if cleanly supported" branch: it is reused.

### Boundary concern to raise (not fixed here)

`AGENTS.md` §5 says every table has exactly one write-owning module and other modules must not
write another module's tables. Chat inserts rows into a Submissions-owned table. The current
design routes this through a port implemented in `Persistence`, so Chat never touches the entity
directly, but Submissions still owns the table and the worker that reads it.

**Decision needed from the owner of `NotificationOutbox`:** confirm this port-based write is an
accepted cross-module contract. If not, the outbox needs to move to a shared/notification owner.
Do not resolve this by adding a Chat-specific outbox.

### Not covered (deferred, matches D6)

- @mention notifications: no mention syntax exists in message bodies (zero `mention` matches in
  the Chat or Host code).
- Notifications for edit, delete and read-cursor events.
- Per-message notifications for group conversations.
- Recipients without an email address are skipped (best-effort, by design).

---

## 5.2 SignalR scale-out

### Finding: single-instance only; no backplane, deliberately

| Aspect | State |
|---|---|
| Hub registration | `AddSignalR()` in `ChatApiServiceCollectionExtensions.cs:11`; `MapHub<ChatHub>("/hubs/chat")` in `Program.cs:60` |
| Group model | One per-user group, `user:{employeeId}`, joined in `ChatHub.OnConnectedAsync` |
| Audience | `SignalRChatEventPublisher` resolves active, visibility-filtered members per event (D9) |
| Backplane | None. No Redis package or reference anywhere under `src/` |
| Catch-up | `GET .../conversations/{id}/events` replays by position; this recovers a client that missed events across a reconnect |
| Replica count | D1: default **1**, real value **UNKNOWN** |

### Limitation

With more than one host instance, SignalR groups are process-local. A message sent through
instance A would not reach a client connected to instance B. Catch-up replay would still deliver
it on the next reconnect or poll, but live delivery would silently degrade.

The legacy `backend/A.Square.InternalApi` stack has an optional Redis backplane. That stack is not
the canonical target (D0), so it is not evidence for this host.

### Recommendation

- Keep single-instance. Do not add Redis speculatively.
- **If D1 becomes > 1**, the minimal mechanism is the SignalR Redis backplane
  (`AddStackExchangeRedis`) plus WebSocket-capable, sticky-session routing. Nothing else in the
  Chat design needs to change, because delivery is already keyed by per-user groups.
- Add a startup warning or deployment note so a second replica is not started without this.
- Not verified in this phase: whether the hosted workers (notification outbox, attachment
  reconciliation, scanner poller) are safe to run on multiple instances. Check before scaling.

**Open question (D1, unchanged):** what is the production replica count?

---

## 5.3 Product gaps

Status is what the code does today. Class is **PROPOSED**.

| Gap | Current state (evidence) | Proposed class |
|---|---|---|
| Per-user archive | **Implemented 2026-09-20 (D4/D5)**; original finding: not implemented. Archive is conversation-global: `EfChatRepository.cs:147-149` sets `conversation.ArchivedAt`; list filter and realtime audience read it (`EfChatRepository.cs:63`, `EfChatRealtimeAudience.cs:26`). Any member archiving hides it for everyone. `decisions.md` D4/D5 already set the target as per-member. | **CURRENT PHASE**: existing decision, and current behavior is a correctness surprise |
| Self-leave | **Implemented 2026-09-20 (D10)**; original finding: not implemented. `DELETE .../members/{employeeId}` requires actor role Owner/Administrator and a Group conversation (`EfChatRepository.cs:~865`). A plain member cannot leave. | **CURRENT PHASE**: pairs with the D8 ownership rules |
| Group-size invariants | **Implemented 2026-09-20 (D8)**; original finding: not enforced. `CreateGroupAsync` allows a one-person group; frontend allows zero other members (`ManagementPages.tsx:277`). Owner removal already requires transfer. Target in D8 is creator + ≥1. | **CURRENT PHASE**: D8 is `CONFIRM-NEEDED` |
| Reactions | No code. | **LATER** |
| Typing indicators | No code. | **LATER** |
| Presence | No code, and no connection tracker exists (also blocked by 5.2 single-instance assumptions). | **LATER** |
| Message search | No code. Search must respect membership and hidden-conversation rules if built. | **LATER** |
| Push notifications | No code. | **NOT REQUIRED** for now |
| Email notifications | Partly implemented (5.1). | **DONE (partial)**; the rest is **LATER** |
| Expose `FindDirectAsync` | Exists in `IChatRepository` and `EfChatRepository.cs:25`; no controller route. `POST direct-conversations` is the only direct-conversation entry point. | **NOT REQUIRED**: no client needs a read-only lookup |
| Staff role taxonomy (`ChatStaffBusinessRole`) | Defined in `ChatAuthorization.cs:16` but only ever set to `Employee` (`EmployeeStaffDirectory.cs:26,43`). No behavior depends on the other values. | **NOT REQUIRED** now. Roles must come from Identity/Organization (`AGENTS.md` §6); do not build a parallel taxonomy. Consider deleting the unused values |

Notes on the classifications:
- The three **CURRENT PHASE** items are the only ones that change behavior a user can already
  hit. Per-user archive and group size are also already recorded as open decisions (D4, D5, D8).
- `AGENTS.md` §6 says the CEO gets no automatic access to private Chat content. Any future
  search or staff-role work must preserve that.

---

## 5.4 Structure debt (monitor only)

Do not refactor now.

- There is no `Chat.Infrastructure` project. The folder
  `src/Modules/Chat/A.Square.InternalSystem.Chat.Infrastructure/` contains source only.
- `Chat.Persistence` compiles it in with
  `<Compile Include="..\A.Square.InternalSystem.Chat.Infrastructure\**\*.cs" ... LinkBase="Infrastructure" />`,
  excluding `ChatEntities.cs` and `ChatEntityModelContributor.cs`.
- `Chat.Persistence.Configuration` links those two excluded files back in individually.
- Result: `Chat.Persistence` (referenced by the Host, the solution and the PostgreSQL integration
  tests) contains repository, storage, scanner, reconciliation and notification code, not only
  persistence. The folder name and the project name disagree, and namespaces follow the folder
  (`...Chat.Infrastructure`).
- This is separate from the top-level `src/Infrastructure/...Persistence` project, which is the
  central EF context and migrations assembly. Two different things are called Persistence.

**Risk if left:** new contributors will look for a `Chat.Infrastructure` project or add files to
the wrong place. There is no runtime risk.

**Trigger to revisit:** when Chat adds a second consumer of the infrastructure code, or when
Phase 6 reviews module boundaries against Identity/Organization.

---

## Items that need a human answer

| # | Question | Ref |
|---|---|---|
| 1 | Is a Chat write into the Submissions-owned `NotificationOutbox` an accepted contract? | 5.1 |
| 2 | Production replica count for the Chat host. | 5.2 / D1 |
| 3 | Confirm the PROPOSED classes in 5.3, in particular the three CURRENT PHASE items. | 5.3 |
| 4 | Mention syntax, if @mention notifications are wanted. | 5.1 / D6 |
| 5 | D0, D3 and D8 remain open in `decisions.md`. | — |
