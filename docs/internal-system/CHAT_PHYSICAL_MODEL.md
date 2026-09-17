---
title: Chat and File-storage Foundation Physical Model
version: 1.0
status: implementation-candidate
last_updated: 2026-09-13
---

# Chat physical model

This specification implements the Chat portion of the shared internal data model. It derives from the logical `stored_file_objects` contract in Canonical Data Model section 10.1 and the Chat contracts in section 12; `MODULE_OWNERSHIP.md` remains authoritative for table ownership.

It is the implementation record used by the disposable PostgreSQL test migration in this branch. Team ratification is still required before any production migration is generated or applied.

The serialized internal migration `AddChatAndFileStorageFoundation` creates only `internal`-schema tables in the dedicated shared internal database. It does not create a separate Chat database, alter the public website database, or start a second migration stream.

## Ownership and migration order

| Tables | Sole write owner | Order |
|---|---|---|
| `stored_file_objects` | File-storage foundation | Before `chat_attachments`; Chat only consumes clean private objects through the File-storage contract. |
| `chat_conversations`, `chat_conversation_members`, `chat_messages`, `chat_message_events`, `chat_attachments` | Chat | Same migration; `chat_attachments` follows file storage |

`InternalSystemDbContext` and `A.Square.InternalSystem.Persistence` remain the sole context, migration assembly and snapshot owner. The Chat mapping is supplied through the approved configuration-contributor contract.

## Tables, constraints and indexes

- `stored_file_objects`: UUID key; private container/key, content type, positive byte size, SHA-256, scan status (`Pending`, `Clean`, `Infected`, `Failed`), scan instant and creation instant. Container/key is unique.
- `chat_conversations`: Direct or Group shape check; Direct pairs are canonical and unique while active; Group titles are required. `row_version` enforces optimistic concurrency.
- `chat_conversation_members`: historical membership uses `left_at`; exactly one active conversation/employee row; read and visibility sequences are non-negative.
- `chat_messages`: unique conversation sequence and sender idempotency tuple. Present message bodies cannot be blank. `row_version` enforces optimistic concurrency.
- `chat_message_events`: append-only security metadata only; no historical message body is stored.
- `chat_attachments`: one private stored object per attachment, restrictively referenced through `fk_chat_attachments_stored_file_object`. `ck_chat_attachments_scan_state` limits the attachment lifecycle to `PendingScan`, `Clean`, `SecurityRejected`, or `ScanFailed`; a staged attachment has no message. Application queries require both attachment and stored-object status to be `Clean` before attachment or download.

All historical foreign keys are `RESTRICT`; normal hard deletion is unavailable. The local filesystem provider is development-only and preserves the same private-object contract that production Blob storage will use. Pending, infected and failed objects are never downloadable.

## Verification required

- Apply the migration to a disposable PostgreSQL container.
- Verify that the migration is applied by `A.Square.InternalSystem.Persistence` through the one shared `InternalSystemDbContext`, not by a Chat-specific context or database.
- Test Direct uniqueness, active-membership uniqueness, message ordering/idempotency and restrictive foreign keys.
- Test member-only list, direct lookup, messages, Hub, attachments, downloads, search and unread counts, including CEO denial without membership.
- Test ownership transfer, removal, sender-only 15-minute edit/delete, tombstones and clean-scan enforcement.
