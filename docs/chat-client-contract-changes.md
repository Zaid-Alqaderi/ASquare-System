# Chat client contract changes

No frontend exists yet, so nothing here breaks a shipped client, but the shapes below are what the frontend
should build against. No existing request or response **field** was renamed or removed; everything is additive or
a behavior change on an existing route. Full detail: `chat-frontend-handoff.md`.

## New

| Item | Detail |
|---|---|
| `POST /api/internal/v1/chat/conversations/{id}/leave` | `204`. A non-owner member leaves a Group. |
| Error `ASQ-CHAT-GROUP-MINIMUM-MEMBERS` | `400` on group create with no other member; `409` on remove or leave that would leave fewer than two active members. |
| Error `ASQ-CHAT-ATTACHMENT-REJECTED` | `400`. The scanner found malware; the upload fails and the file is discarded. |
| Error `ASQ-CHAT-ATTACHMENT-SCAN-UNAVAILABLE` | `503`. Scanner unreachable, timed out or errored; the upload fails closed and the file is discarded. |

## Behavior changes on existing routes

| Route | Before | After |
|---|---|---|
| `POST .../attachments` | Returned `scanState: "PendingScan"`; a background worker scanned later and the client had to wait | Scanned **inline**; the `201` response is returned after the scan and has `scanState: "Clean"`. A rejected or unscannable upload fails instead of returning a pending id |
| `POST .../group-conversations` | A one-person group could be created | `400 ASQ-CHAT-GROUP-MINIMUM-MEMBERS` unless at least one other member is supplied |
| `DELETE .../members/{employeeId}` | Removed any non-owner | `409 ASQ-CHAT-GROUP-MINIMUM-MEMBERS` if it would leave fewer than two active members |
| `PUT .../archive`, `PUT .../unarchive` | Conversation-wide; a stale second archive returned `409 ASQ-CHAT-STALE-CONVERSATION` | Per member and idempotent: `204` for an active member, `404` otherwise. No conflict path |
| `GET .../conversations?includeArchived=` | Filtered on the conversation flag | Filters on the caller's own flag; `isArchived` is per caller |
| `POST .../messages` | Blocked (`404`) in an archived conversation | Allowed. Sending unarchives the conversation for **every** active member, including the sender |
| `POST .../direct-conversations` | If the pair's conversation was archived, a **second** conversation was created | Reuses the single direct conversation and unarchives it for the caller only |
| All membership, attachment, read and replay routes | `404` while archived | Work while archived |
| Rate limiting | At most 2 concurrent requests per user, no queue: a normal screen load got `429` | 8 concurrent plus a queue of 16; send and upload keep their own windows |

## Realtime (SignalR)

- Event name and payload unchanged (`chatEvent`, `ChatRealtimeEvent`).
- `conversation.membershipChanged` is also delivered once to a member who **left** on their own, like a removed member.
- The hub now connects and delivers on **all three transports** (WebSockets, Server-Sent Events, Long Polling).
  Previously long polling was closed by the server with no error.
- The hub methods `JoinConversation` and `LeaveConversation` no longer exist; nothing needs to be called.

## Server-side only (no client change)

Chat email through the notification outbox is now **off** unless `Chat:Notifications:EmailEnabled=true`.
Attachment scanning is configured under `Chat:Attachments:Scanner`. Neither affects the API.
