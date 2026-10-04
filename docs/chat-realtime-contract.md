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
| `chatUnread` (separate hub event) | ONLY the actor's own `user:{id}` group (their other devices); payload `{ conversationId, employeeId, isMarkedUnread, occurredAt }` | None | None | **No** (push-only, like `chatReaction`) | None: `isMarkedUnread` on `GET .../conversations` is the source of truth |
| `chatTyping` (separate hub event) | The OTHER active members only (never the typist, never non-members) | None | From its join time | **No** (ephemeral) | None: a missed "typing" is simply not shown; clients drop an indicator after a few seconds without a refresh |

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

## Phase 1 enhancements (additive)

| Item | Contract |
|---|---|
| `PUT .../conversations/{id}/unread` | `204`, idempotent. Sets the member's display-only unread flag; **never** touches `lastReadSequence` (that cursor is also the read receipt others see). `404` if not an active member, or the chat was deleted for them. |
| Clearing the flag | Automatic when the member's read cursor advances (`PUT .../read`), and when `PUT .../read` re-acknowledges the current cursor (so opening an already fully read chat dismisses it). Either emits `chatUnread { isMarkedUnread: false }` to the actor's devices. |
| `ChatConversationDto` | New `isMarkedUnread` and `isUnread` (`unreadCount > 0 \|\| isMarkedUnread`). `unreadCount` is unchanged and still counts real unread messages. |
| `DELETE .../conversations/{id}/me` | `204`, idempotent, any active member (direct or group). Hides the chat and clears history **for the caller only** by raising `visibleFromSequence`, `visibleFromEventPosition` and `lastReadSequence` (never lowering them). The caller stays a member; `POST .../leave` remains the only way to exit a group. Excluded from `GET .../conversations` (also with `includeArchived`). A new message, or `POST .../direct-conversations` for the pair, brings it back with the cleared history still cleared. |
| `SendChatMessageCommand.replyToMessageId` | Optional. Must be a message of the **same** conversation that the sender can see; otherwise `400 ASQ-CHAT-REPLY-TARGID` (missing, foreign and invisible targets are indistinguishable). |
| `ChatMessageDto.replyTo` | `{ messageId, sender, senderDisplayName, bodyPreview, hasAttachments, isDeleted, isRedacted }`, resolved at **read time** (nothing is stored): a deleted original has `isDeleted` and no body; a reader who joined after the original gets a stub with `isRedacted: true` and no sender, name, body or attachment info. Present on list, replay, send and edit responses, and on `message.created` / `message.updated` pushes, where members who cannot see the quoted message receive the redacted variant. |
| Delete-for-everyone | Now also soft-deletes the message's attachments in the same transaction, so the reconciler purges their bytes. A migration backfills attachments of messages deleted earlier. |
