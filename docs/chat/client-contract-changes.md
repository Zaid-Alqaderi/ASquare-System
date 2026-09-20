# Chat client contract changes

No existing request or response **shape** changed. Everything below is additive or a behavior change
on an existing route. The frontend for Chat is not in this repository, so none of this was checked
against a real client.

## New

| Item | Detail |
|---|---|
| `POST /api/internal/v1/chat/conversations/{id}/leave` | `204` on success. A non-owner member leaves a Group. Errors below |
| Error code `ASQ-CHAT-GROUP-MINIMUM-MEMBERS` | `400` on group create with no other member; `409` on remove or leave that would leave fewer than two active members |

## Behavior changes on existing routes

| Route | Before | After |
|---|---|---|
| `POST .../group-conversations` | A one-person group could be created | `400 ASQ-CHAT-GROUP-MINIMUM-MEMBERS` unless at least one other member is supplied |
| `DELETE .../members/{employeeId}` | Removed any non-owner | `409 ASQ-CHAT-GROUP-MINIMUM-MEMBERS` if it would leave fewer than two active members |
| `PUT .../archive`, `PUT .../unarchive` | Conversation-wide; second archive from a stale view returned `409 ASQ-CHAT-STALE-CONVERSATION` | Per-member and idempotent; always `204` for an active member, `404` otherwise. No conflict path |
| `GET .../conversations?includeArchived=` | Filtered on the conversation flag | Filters on the caller's own flag. `isArchived` in each item is now per caller |
| `POST .../messages` | Blocked (`404`) in an archived conversation | Allowed. Sending unarchives the conversation for **every** active member, including the sender |
| `POST .../direct-conversations` | If the pair's conversation was archived, a **second** conversation was created | Reuses the single direct conversation and unarchives it for the caller only |
| All membership, attachment, read and replay routes | Returned `404` while archived | Work while archived |

## Realtime (SignalR)

- Event name and payload unchanged (`chatEvent`, `ChatRealtimeEvent`).
- `conversation.membershipChanged` is now also delivered once to a member who **left** on their own,
  the same as a removed member.
- Only the WebSockets transport was verified. Long polling fails to establish identity (see the audit
  report, B2).
