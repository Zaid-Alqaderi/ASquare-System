# Chat Phase 3 hardening

## Concurrency contract

- Direct creation keeps its database uniqueness winner lookup. Message send keeps its
  `client_message_id` replay behavior.
- `23505` is interpreted only in the operation that owns the relevant uniqueness contract:
  direct pair, message idempotency/sequence, or active membership.
- Stale conversation mutations return `409 / ASQ-CHAT-STALE-CONVERSATION`.
- PostgreSQL `40001` and `40P01` return `409 / ASQ-CHAT-RETRY`. They are not retried inside a
  request because replaying membership and ownership decisions against changed authority is unsafe.
- Read cursors use an atomic monotonic update, so concurrent lower cursors cannot overwrite a
  higher cursor.
- Attachment and message optimistic concurrency retain their operation-specific conflict codes.

## Authorization matrix

- Conversation create/list/archive/unarchive: authenticated `Chat.Use` actor; list is active
  membership scoped; archive transitions require active membership and optimistic concurrency.
- Membership add/remove: active group owner or administrator. Role changes and ownership
  transfer require the active owner. Direct-conversation membership remains immutable.
- Message send/list/edit/delete/read: active, non-archived membership. History and realtime
  enforce membership visibility; edit/delete additionally require the original sender and the
  edit window.
- Attachment upload/attach/download: active, non-archived membership. Attach requires the
  uploader's clean staged object. Download now also requires a clean attachment on a visible,
  non-deleted message.
- SignalR: `Chat.Use`, authoritative actor resolution, and per-user groups. Conversation IDs do
  not grant delivery.
- Staff directory: `Chat.Use` plus the same authoritative Chat actor resolution as Chat HTTP and
  SignalR; an unlinked identity cannot enumerate employees.
- Removed members and actors outside the visibility boundary receive `404` rather than resource
  existence details.

## Query and index evidence

`ListForMemberAsync` previously issued one membership query plus three queries for every
conversation. It now uses five bounded queries regardless of conversation count: memberships,
participants, latest-message IDs, latest messages, and unread counts. An integration interceptor
asserts the constant query count with multiple conversations.

Existing membership, message sequence, direct-pair, event-position, and attachment indexes match
the resulting predicates. No new index was added.

## Operational limit decision

`OperationPermitLimit = 2` is an actor-keyed concurrency limiter, not a per-window request quota.
Message and attachment commands use their dedicated fixed-window policies. No evidence showed the
two-operation default violating the intended abuse boundary, so Phase 3 leaves it unchanged.
