# Feature 14 — Internal Chat

## Scope

Chat is an authenticated Internal Backend module. Every operation requires
`Chat.Use` and active membership in the target conversation. There are two
conversation types: `Direct` and custom `Group`.

Participants resolve through the Internal migration-backed staff directory.
Only active rows from the approved identity source can be selected; missing or
deactivated employees cannot join new conversations.

## Conversation and membership rules

- Any active employee may create a Direct conversation with one other active employee.
- A Direct conversation has exactly two members; membership is immutable and duplicate pairs return the existing conversation.
- Any active employee may create a Group with a title and initial members. The creator is the owner and may appoint one or more admins.
- Group owners/admins may add or remove active members. Owners must transfer ownership before deactivation or departure.
- Removed or deactivated members lose future access to history, messages, edits, deletes, attachments, and SignalR groups. Existing history is retained.
- No automatic General, Department, or Administration rooms are created in this scope.

## Messages

- Plain text body is normalized and limited to 4,000 characters; attachment-only messages are allowed.
- The server assigns message ID, UTC timestamp, and conversation sequence. The client supplies UUIDv4 `clientMessageId` for idempotent retries.
- Messages are persisted before realtime notification. History is keyset-paged by sequence and ordered oldest-to-newest within a page. `beforeSequence` returns the preceding history page; `afterSequence` returns the recovery page after a known cursor. The cursors are mutually exclusive and positive.
- A sender may edit their own message for up to 15 minutes. A sender may soft-remove it, leaving a non-sensitive tombstone. No role receives universal message-deletion authority.
- Store sender identity/name snapshots for display only; never trust client-supplied sender, role, timestamp, or sequence.
- Read state is a per-membership monotonic `last_read_sequence`; unread counts include visible non-deleted messages after that cursor.

## Attachments

Chat attachments use the Internal Backend's private filesystem quarantine
adapter (`Chat:Attachments:RootPath`) behind the `IChatAttachmentService` port.
Only active conversation members can upload or download. Uploads are staged as
`PendingScan`, keyed by an opaque server UUID, and can be attached to one
message by the uploading actor; downloads require `Clean`. Storage paths, raw
MIME headers, and file bytes never appear in chat messages, logs, or API
payloads. An approved scanner may update scan state only through the internal
scan-result sink; there is no public scan-state mutation route. Malicious or
failed results are tombstoned and cleaned by the bounded reconciler. A production
Blob/Defender adapter can replace this provider without changing the chat
contract; an unset root path remains fail-closed.

## REST and realtime contracts

REST is the source of truth:

- search active staff with `GET /api/internal/v1/staff?search=&page=1&pageSize=25`
  for Direct/Group member selection; the response exposes only tenant ID,
  object ID, and display name;
- list conversations and unread counts, including active participant display
  names and the last-message sequence preview;
- create/get a Direct or Group conversation;
- add/remove members and transfer ownership (Group only);
- page messages, send/edit/soft-remove messages, mark read;
- upload and mediate-download attachments.

SignalR at `/hubs/chat` publishes `message.created`, `message.updated`,
`message.deleted`, `read.updated`, and `conversation.membershipChanged` after a
successful commit. Delivery uses server-derived normalized tenant/object user
audiences built from active conversation membership; client-supplied group
membership is never sufficient to receive an event. Removed/deactivated
members are excluded from subsequent fan-out, and clients recover missed events
through REST history. The independent portal at `/internal` uses the
authenticated transport supplied by the separate authentication layer; Chat
does not accept client-supplied actor fields or arbitrary identity headers.

## Privacy, limits, and deployment

Chat bodies are not written to logs, telemetry, or audit summaries. Apply
configurable message-size, attachment-size, rate, concurrency, and
request-deadline limits. Development defaults are 30 messages/minute, 5
uploads/minute, two concurrent operations, 15-second commands, and 60-second
uploads. The hosted staff-directory sync retains existing rows when the source
is unavailable; a successful source snapshot may deactivate missing users.
Abandoned staged files are removed by a bounded reconciliation service.
Retention, legal hold, export, and automatic deletion require a later explicit
decision. PostgreSQL is canonical. Redis SignalR scale-out is wired through
`SignalR:Provider=Redis` and `SignalR:ConnectionString`; set
`SignalR:Required=true` for a multi-instance deployment so startup fails closed
when the provider is absent. A single-instance deployment may leave it disabled.

## Acceptance criteria

- Direct-pair uniqueness and Group owner/admin membership rules are enforced in the database and application.
- Non-members cannot list, read, send, edit, delete, mark read, upload/download, or join realtime groups.
- Duplicate client IDs do not duplicate messages or attachments; ordering and unread cursors remain deterministic under concurrency.
- Deactivation/removal revokes access while preserving history; reconnect/history recovery works after missed realtime events.
