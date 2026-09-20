# Chat decisions (Phase 0)

Source of truth for later Chat completion phases. Canonical implementation target: `src/Modules/Chat` + `src/A.Square.InternalSystem.Host` (employee-centric `ChatActor`). The tree under `backend/` is a parallel/legacy InternalApi stack (tenant/object `ChatActor`) and is **not** the migration or DI source of truth for these decisions unless a human overrides D0 below.

Status words follow the phase pack: `IMPLEMENTED` / `VERIFIED` / `NOT IMPLEMENTED` / `BLOCKED` / `UNKNOWN`.

---

## D0 — Deployed host / source of truth (prerequisite)

| Field | Value |
|---|---|
| Decision | Canonical Chat work targets `A.Square.InternalSystem` under `src/` |
| Status | **CONFIRM-NEEDED** (deployment) |
| Evidence | Audit + `A.Square.InternalSystem.slnx`; CI `.github/workflows/internal-foundation.yml` builds only that solution. Parallel stack: `backend/A.Square.InternalApi.slnx` with different identity model and wired rate limiting / Redis SignalR. |
| Human question | Is production currently `src/A.Square.InternalSystem.Host` or still `backend/A.Square.InternalApi.Host`? If backend remains live, Phase 1+ must be re-targeted or both hosts updated deliberately. |

---

## D1 — Production replica count

| Field | Value |
|---|---|
| Default | **1** (Redis / SignalR backplane only if replicas > 1) |
| Applied value | **1** |
| Status | **UNKNOWN** for real deployment; **default applied** for planning |
| Evidence | No Dockerfile, compose, k8s, Helm, Bicep, or IIS/nginx Internal API manifests under `ASquare-System` (glob empty except GitHub Actions). Canonical host registers SignalR via `AddInternalChatApi` only (`ChatApiServiceCollectionExtensions.cs:11`); no Redis backplane under `src/`. Backend has optional Redis (`backend/.../SignalRBackplane.cs`). |
| Human question | What is the production replica count for the Internal System Chat host? |

---

## D2 — Attachments at launch

| Field | Value |
|---|---|
| Default | **Enabled** |
| Applied value | **Enabled** (product intent); runtime example config is currently fail-closed |
| Status | **UNKNOWN** for production env; committed example has attachments **not** usable |
| Evidence | `src/.../appsettings.Example.json` — `Chat:Persistence:Enabled: false`; Chat attachments disabled by default. Attachment storage uses the global `FileStorage:RootPath` (not a Chat-specific path). `ChatAttachmentOptions.IsUsable` (`ChatAttachmentStorage.cs`) only checks `MaxBytes` range (> 0 and ≤ 100 MB); it does not check a path. `FileStorage:RootPath` is validated at startup via `ValidateOnStart()` and the `LocalFileStorage` singleton constructor; an empty or missing value fails fast with a clear error. The example shows `FileStorage:RootPath: "../../storage"` (a relative dev path resolved to absolute via `ContentRootPath` in `FileStorageServiceCollectionExtensions.PostConfigure`). |
| Human question | Confirm production will set `Chat:Persistence:Enabled=true` and a durable absolute `FileStorage:RootPath` at launch. |

---

## D3 — Scanner

| Field | Value |
|---|---|
| Default | In-solution hosted worker calling ClamAV via `IChatAttachmentScanResultSink` |
| Applied value | **Same default** (Phase 4 plan) |
| Status | **NOT IMPLEMENTED** in repo; ClamAV daemon **UNKNOWN** / **BLOCKED** for infra |
| Evidence | Zero `ClamAV`/`clamav`/`clamd` matches in `ASquare-System`. Port `IChatAttachmentScanResultSink` exists (`ChatContracts.cs:106-116`); only test caller found (`ChatFeatureIntegrationTests.cs:151`). Submission docs lock **Microsoft Defender for Storage** for careers/services (D-16), not Chat filesystem attachments. |
| Human question | Confirm ClamAV sidecar (host/port) for Chat, or override D3 to a different scanner product. |

---

## D4 — Archive semantics

| Field | Value |
|---|---|
| Default | **Per-member** (`archived_at` on member row) |
| Applied value | **Per-member** (Phase 2.6 will migrate; current code is conversation-global) |
| Status | Current behavior **VERIFIED** as global; target **CONFIRM-NEEDED** only if product rejects the default |
| Evidence today | `ChatConversationEntity.ArchivedAt` (`ChatEntities.cs:20`); any active member can archive/unarchive (`EfChatRepository.cs:83-138`); list filter uses conversation `ArchivedAt` (`EfChatRepository.cs:56-58`); unique direct-pair index filtered by conversation `archived_at IS NULL` (`ChatEntityModelContributor.cs:65-68`). |
| Phase note | Expand/contract: add member `archived_at`, keep deprecated conversation column until a later contract migration. |

---

## D5 — New message to a member who archived

| Field | Value |
|---|---|
| Default | **Auto-unarchive that member** (clear their `archived_at` in the send transaction) |
| Applied value | **Default retained** |
| Status | **CONFIRM-NEEDED** |
| Evidence | Not implemented today (archive is conversation-global). Depends on D4. |
| Human question | Should a new message from another participant automatically unarchive the conversation for an archiving member? |

---

## D6 — Notifications

| Field | Value |
|---|---|
| Default | In-app unread badge + email for offline **mentions only** |
| Applied value | **Email for direct messages and membership changes** (Phase 5 — mentions deferred) |
| Status | **IMPLEMENTED** (partial) |
| Evidence | Phase 5 reuses the existing `NotificationOutbox` table (owned by `Website.Submissions.Domain`). `INotificationOutboxWriter` added to `Persistence.Abstractions`; `EfNotificationOutboxWriter` in the Persistence project adds outbox rows to the EF change tracker atomically with each Chat mutation. `EfChatRepository` enqueues notifications in `SendAsync` (Direct conversations only), `AddMemberAsync`, and `RemoveMemberAsync` before `SaveChangesAsync`. `NotificationOutboxBackgroundService` (Submissions worker) extended with Chat notification email templates (`ChatDirectMessage`, `ChatMemberAdded`, `ChatMemberRemoved`). `ck_notification_outbox_aggregate_type` DB constraint expanded to include `'ChatMessage'` and `'ChatMembership'` (migration `20260919120000_ExpandNotificationOutboxAggregateTypes`). |
| Deferred | @mention notifications (requires defining a mention syntax in message body), edit/delete/read-cursor events, per-group-message notifications for all members. |
| Human question | None — partial implementation is live; mentions require product decision on mention format. |

---

## D7 — Retention

| Field | Value |
|---|---|
| Default | Keep forever; hard deletes prohibited |
| Applied value | **Same** |
| Status | **VERIFIED** for DB hard-delete ban |
| Evidence | `InternalSystemDbContext.PrepareChanges` rejects `EntityState.Deleted` (`InternalSystemDbContext.cs:60-63`). Soft-delete patterns already used for messages (`DeletedAt`), members (`LeftAt`), attachments (`DeletedAt`). |

---

## D8 — Minimum group size / ownership

| Field | Value |
|---|---|
| Default | Creator + at least 1 other active member; exactly one active Owner at all times |
| Applied value | **Default retained for Phase 2.7** |
| Status | **CONFIRM-NEEDED** (contradicts current create path) |
| Evidence today | Domain only enforces distinct valid members + title (`ChatConversationRules`, `ChatConversation.cs:80-107`) — **no** minimum size. `CreateGroupAsync` appends creator and allows a one-person group (`EfChatRepository.cs:240-288`). Owner cannot be removed without transfer (`EfChatRepository.cs:642-645`); only Owner transfers (`655-691`); Direct forbids membership changes (API + repository). Frontend allows group create with title and zero other members (`ManagementPages.tsx:277`). |
| Human question | Confirm creator + ≥1 other is required, and that removing the last non-owner leaving one member must fail (no auto-archive/close in Phase 2). |

---

## D9 — `JoinConversation` / `LeaveConversation`

| Field | Value |
|---|---|
| Default | Keep as **deprecated no-ops** for one release, then remove |
| Applied value | **Applied in Phase 2** — remove hub join/leave methods and conversation-group fan-out; retain only authoritative per-user groups |
| Status | **IMPLEMENTED** |
| Evidence | No current in-repository client caller remained. `ChatHub` joins only `user:{employeeId:D}` and `SignalRChatEventPublisher` resolves the active, visibility-filtered audience for every send. |
| Phase note | Knowledge of a conversation ID no longer creates any SignalR delivery path. |
| Human question | None. |

---

## Follow-ups recorded for later phases

| Item | Owner phase | Note |
|---|---|---|
| Drop deprecated conversation `archived_at` | After 2.6 | Contract migration only after backfill + uniqueness rewrite verified |
| Remove conversation-group SignalR path + hub join/leave | After 1.5 + client change | Tied to D9 |
| Redis / shared connection tracker | 3.8 | Only if D1 becomes > 1 |
| Notification module adapter | 5.4 | Port + Unavailable until D6 owner exists |
| ClamAV container / signature updates | 4.1 / runbook | Infra outside repo |

---

## Working branch policy

| Field | Value |
|---|---|
| Branch | **`chat/completion`** (single long-lived Chat branch) |
| Policy | All Chat completion phases (0→1→2→3→4→5→6→8→9→7) land on this branch. Do **not** create `chat/phase-N-*` branches. |
| History | Renamed from `chat/phase-1-security-ops` (tip `3c94986`). Obsolete `chat/phase-0-inspection` deleted after verifying Phase 0 docs were already on tip. |

---

## Evidence snapshot

| Fact | Location |
|---|---|
| Working branch | `chat/completion` |
| Audit | Chat Architecture Audit (18 Sep 2026) |
| Canonical host | `src/A.Square.InternalSystem.Host/Program.cs` |
| Migration head | `20260913160311_AddChatAndFileStorageFoundation` |
