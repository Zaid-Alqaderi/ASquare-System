# D-030 — Chat Module (Retroactive Ratification)

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Chat
- Related: [D-028](D-028-IDENTITY-VS-ORGANIZATION.md), [D-033](D-033-MIGRATION-HISTORY-REGENERATION.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md), [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md); background in `docs/chat/decisions.md` and `docs/chat-full-audit-report.md`
- Decision label in the Phase 0 brief: **D2 (Chat)**

## Context

Chat was integrated with its own decision notes under `docs/chat/` but no ratified record in `docs/internal-system/decisions/`. Six of its migrations (17, 18, 19, 22 and 23, plus the outbox widening at 20) are unratified. The committed `appsettings.json` has no `Chat` section, so `Chat:Persistence:Enabled` is off by default (`ChatInfrastructureServiceCollectionExtensions.cs:19-20`).

## Decision

Chat is ratified **as built**, with this scope:

- REST under `/api/internal/v1/chat` and SignalR at `/hubs/chat`.
- **Single Host instance, no backplane.**
- **In-app notifications only.**
- Attachments live in `/storage` through `IFileObjectStore` (S3 later); every attachment is scanned by ClamAV over TCP.
- **Every `Active` employee** may use Chat; admin actions map to role codes (D-028). The CEO has no automatic access to private Chat content (AGENTS.md §6).
- **On by default:** add `Chat:Persistence:Enabled=true` to `appsettings.json`.
- **The backend ships at launch; the frontend ships after launch.**

Migrations covered (branch-only): `20260919103856_AddChatAndFileStorageFoundation`, `20260919114927_AddChatAttachmentConcurrencyToken`, `20260919115130_AddChatEventReplayPosition`, `20260919120000_ExpandNotificationOutboxAggregateTypes` (outbox, shared with Submissions), `20260920131432_AddChatMemberArchive`, `20260920134945_AddChatAttachmentStorageRemoved`. This record ratifies the **design**; the files are deleted and regenerated as one Chat migration in the last position of the D-033 order.

Row versions convert from `long` to `Guid` (D-033): `chat_attachments`, `chat_conversations`, `chat_messages`. Chat keeps enqueueing notifications into `notification_outbox` (D-034) and stages `stored_file_objects` through the single file-object writer once D-034 lands.

### Physical model (5 tables owned by Chat; from the model snapshot at `4eeb5e6`)

#### `chat_attachments`
- Columns: `id` uuid, `conversation_id` uuid, `created_at` timestamptz, `deleted_at` timestamptz?, `message_id` uuid?, `original_file_name` varchar(255), `row_version` bigint, `scan_state` varchar(32), `size_bytes` bigint, `storage_removed_at` timestamptz?, `stored_file_object_id` uuid, `uploaded_by_employee_id` uuid, `validated_content_type` varchar(128)
- PK: `pk_chat_attachments`
- Indexes: `ix_chat_attachments_message_id` (MessageId); `ux_chat_attachments_stored_file_object` (StoredFileObjectId) UNIQUE; `ix_chat_attachments_uploaded_by_employee_id` (UploadedByEmployeeId); `ix_chat_attachments_conversation_message` (ConversationId,MessageId); `ix_chat_attachments_staged_owner` (ConversationId,UploadedByEmployeeId,MessageId)
- Checks: `ck_chat_attachments_scan_state`
- FKs: `fk_chat_attachments_conversation` (ConversationId) → `chat_conversations` ON DELETE Restrict; `fk_chat_attachments_message` (MessageId) → `chat_messages` ON DELETE Restrict; `fk_chat_attachments_stored_file_object` (StoredFileObjectId) → `stored_file_objects` ON DELETE Restrict; `fk_chat_attachments_uploaded_by_employee` (UploadedByEmployeeId) → `employees` ON DELETE Restrict

#### `chat_conversation_members`
- Columns: `id` uuid, `added_by_employee_id` uuid, `archived_at` timestamptz?, `conversation_id` uuid, `created_at` timestamptz, `display_name_snapshot` varchar(200), `employee_id` uuid, `joined_at` timestamptz, `last_read_sequence` bigint, `left_at` timestamptz?, `member_role` varchar(16), `visible_from_event_position` bigint, `visible_from_sequence` bigint
- PK: `pk_chat_conversation_members`
- Indexes: `ix_chat_conversation_members_added_by_employee_id` (AddedByEmployeeId); `ux_chat_conversation_members_active_employee` (ConversationId,EmployeeId) UNIQUE; `ix_chat_conversation_members_employee_membership` (EmployeeId,LeftAt)
- Checks: `ck_chat_conversation_members_shape`
- FKs: `fk_chat_conversation_members_added_by_employee` (AddedByEmployeeId) → `employees` ON DELETE Restrict; `fk_chat_conversation_members_conversation` (ConversationId) → `chat_conversations` ON DELETE Restrict; `fk_chat_conversation_members_employee` (EmployeeId) → `employees` ON DELETE Restrict

#### `chat_conversations`
- Columns: `id` uuid, `archived_at` timestamptz?, `conversation_type` varchar(16), `created_at` timestamptz, `created_by_employee_id` uuid, `direct_first_employee_id` uuid?, `direct_second_employee_id` uuid?, `row_version` bigint, `title` varchar(160)?
- PK: `pk_chat_conversations`
- Indexes: `ix_chat_conversations_created_by_employee_id` (CreatedByEmployeeId); `ix_chat_conversations_direct_second_employee_id` (DirectSecondEmployeeId); `ux_chat_conversations_direct_pair` (DirectFirstEmployeeId,DirectSecondEmployeeId) UNIQUE
- Checks: `ck_chat_conversations_shape`

#### `chat_message_events`
- Columns: `id` uuid, `actor_employee_id` uuid, `conversation_id` uuid, `created_at` timestamptz, `event_type` varchar(64), `message_id` uuid?, `position` bigint, `sequence` bigint
- PK: `pk_chat_message_events`
- Indexes: `ix_chat_message_events_actor_employee_id` (ActorEmployeeId); `ix_chat_message_events_message_id` (MessageId); `ux_chat_message_events_conversation_position` (ConversationId,Position) UNIQUE; `ix_chat_message_events_conversation_sequence` (ConversationId,Sequence)
- Checks: `ck_chat_message_events_type`
- FKs: `fk_chat_message_events_actor_employee` (ActorEmployeeId) → `employees` ON DELETE Restrict; `fk_chat_message_events_conversation` (ConversationId) → `chat_conversations` ON DELETE Restrict; `fk_chat_message_events_message` (MessageId) → `chat_messages` ON DELETE Restrict

#### `chat_messages`
- Columns: `id` uuid, `body` varchar(4000)?, `client_message_id` uuid, `conversation_id` uuid, `created_at` timestamptz, `deleted_at` timestamptz?, `edited_at` timestamptz?, `row_version` bigint, `sender_display_name_snapshot` varchar(200), `sender_employee_id` uuid, `sequence` bigint
- PK: `pk_chat_messages`
- Indexes: `ix_chat_messages_sender_employee_id` (SenderEmployeeId); `ux_chat_messages_conversation_sequence` (ConversationId,Sequence) UNIQUE; `ux_chat_messages_client_id` (ConversationId,SenderEmployeeId,ClientMessageId) UNIQUE
- Checks: `ck_chat_messages_body`, `ck_chat_messages_client_id`

## Consequences

- `ChatUseAuthorization` is rewritten from the Identity permission `Chat.Use` to "employee is `Active`".
- The duplicate `stored_file_objects` mapping and the phantom `StoredFileObjectEntity` (D-016 open item) are removed with the D-034 file pipeline.
- Chat's ClamAV scanner becomes the single `IFileScanner` for the whole system (D-034), talking to `clamd` on TCP 3310 (Render private service, about 2 GB RAM).
- A single Host instance and a persistent disk mean no zero-downtime deploys; accepted for launch (D-038).
- Chat frontend, cross-instance fan-out and e-mail notifications are post-launch.

## Implementing phase

**Pre-launch** for the config flag, `ChatUseAuthorization` rewrite, `Guid` row versions and the shared file pipeline. The frontend is **post-launch**.

## Docs amended

`docs/internal-system/MODULE_OWNERSHIP.md`, `docs/internal-system/README.md`.
