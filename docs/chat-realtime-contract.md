# Chat realtime and recovery contract

Durable rows in `chat_message_events` are authoritative. SignalR delivery is best-effort, uses only
`user:{employeeId}` groups and works on WebSockets, Server-Sent Events and Long Polling (verified).
The hub resolves identity from the authenticated principal, the same path as HTTP. Clients recover with
`GET /api/internal/v1/chat/conversations/{conversationId}/events?afterPosition={cursor}`.

| Event | Live recipients | Removed member | New member | Persisted | Recovery |
|---|---|---|---|---|---|
| `message.created` | Active members whose `VisibleFromSequence` includes the message | No future delivery | Messages from visibility point onward | Yes | Event replay; message is authoritative current state |
| `message.updated` | Same visibility rule as the original message | No future delivery | Hidden when the message predates visibility | Yes | Event replay; current message state |
| `message.deleted` | Same visibility rule as the original message | No future delivery | Hidden when the message predates visibility | Yes | Event replay; deleted state |
| `conversation.membershipChanged` | Active members; a removed member, or a member who left on their own (`POST .../leave`), is additionally notified once | One best-effort removal/leave event, then no delivery or replay access | Receives changes from its join time | Yes | Active members replay; clients refetch conversations/participants |
| `read.updated` | Active members | No future delivery | Receives updates from its join time | Yes | Event replay contains actor and read sequence |

## Cursor and authorization

- `Position` is a generated, monotonic event cursor. `NextPosition` is returned with every page.
- Catch-up requires current active membership. Archive is a per-member view flag (D4), not a lock: an archived member keeps live delivery and replay, and a new message unarchives the conversation for every active member (D5) in the same transaction as the message insert.
- Message events are filtered by `VisibleFromSequence`.
- All events are filtered by the membership's `VisibleFromEventPosition`; message events also
  enforce `VisibleFromSequence`.
- A removed member receives `404` from catch-up immediately, even if it knows the conversation ID.
  The same applies to a member who left. Leaving emits no separate event type; it reuses
  `conversation.membershipChanged`, and no email is sent to the leaver.
- A group never drops below two active members. Remove and leave both fail with
  `ASQ-CHAT-GROUP-MINIMUM-MEMBERS` (409) instead of emitting an event.
- SignalR failure never rolls back a committed command; clients must replay from their last cursor.

The replay payload intentionally returns the current authoritative message state rather than a
historical body snapshot. Membership events are invalidation signals, so clients refetch the
conversation list and participant state after receiving one.
