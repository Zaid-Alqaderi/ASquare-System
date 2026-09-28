# Chat frontend handoff

Everything a frontend developer needs to build the Chat UI. Evidence tags: **VERIFIED** = exercised by an
automated test against the real Host and PostgreSQL; **READ** = taken from the code only; **UNVERIFIED** = not
checked, with the reason. Companion docs: `chat-realtime-contract.md`, `chat-client-contract-changes.md`,
`chat/authorization-grid-results.md`.

## 0. Conventions that apply everywhere

| Topic | Rule |
|---|---|
| Base path | REST: `/api/internal/v1/chat/...` and `/api/internal/v1/staff`. Hub: `/hubs/chat`. |
| JSON | camelCase. Dates are ISO-8601 with offset. IDs are GUID strings. |
| **Enums are strings** | Live responses carry `"Direct"` / `"Group"` and `"Owner"` / `"Administrator"` / `"Member"`, and string values are accepted on input (VERIFIED against the running Host; the earlier claim that they were integers was wrong). |
| Errors | Failures are `application/problem+json` with `status` and **`title` = the error code** (for example `ASQ-CHAT-GROUP-MINIMUM-MEMBERS`) (VERIFIED). The 429 body also carries `errorCode`. |
| Cross-cutting statuses | `401` no/invalid credential, `403` authenticated but no `Chat.Use`, `404` not found **or not allowed to know** (non-members, removed members, hidden resources), `409` state conflict, `429` rate limited, `503` dependency unavailable (VERIFIED, authorization grid). |
| IDs of people | `employeeId` is the internal Organization employee id. Participants are `{ "employeeId": "<guid>" }`. |
| Version fields | Messages carry `rowVersion`; send it back as `expectedVersion` on edit/delete. |

## 1. Authentication

**Browser cookie auth on the hub is VERIFIED** (WebSockets, SSE and Long Polling, and the real frontend): the
`identity_access` HttpOnly cookie authenticates `/hubs/chat` with `withCredentials`, no token handling in JS.

**Today (dev flow, READ + VERIFIED for token acceptance).** Chat is only available when `Chat:Persistence:Enabled=true` (now set in `appsettings.Development.json`; without it
every chat route answers `503 ASQ-CHAT-PERSISTENCE-UNAVAILABLE`). Chat authenticates with the Identity-issued *Human
JWT* (15-minute lifetime). The token is accepted in this order: SignalR `access_token` query string (hub only),
the `identity_access` HttpOnly cookie, then `Authorization: Bearer <token>`.
- Browser: the existing Identity flow ends in `POST /api/v1/session/establish`, which sets the
  `identity_access` (and refresh) cookies; CORS allows the configured internal frontend origin with credentials
  (READ). Send requests with `credentials: 'include'`.
- The token must belong to an employee with the `Chat.Use` permission and an active linked Organization
  employee, otherwise `403`/`404` (VERIFIED).
- The browser cookie login through the real login/MFA screens was not exercised; tests inject the cookie the same login chain issues. Tests mint the same JWT through
  Identity's issuer and send it as a Bearer header.

**Token lifetime and the hub.** The server closes a hub connection when its token expires (15 minutes). The client
must supply a fresh token on every (re)connect (see 3).

**What changes with the real Access identity.** The temporary accessor will be replaced behind
`IExternalRequestIdentityAccessor`. The Chat API and the events do not change; only how the credential reaches the
server (Cloudflare Access assertion instead of the Human JWT) changes. Do not build client logic that parses the
token.

## 2. REST

All routes are under `/api/internal/v1/chat`. "Any member" = active member of the conversation. Statuses are the
documented ones and were checked by the authorization grid (VERIFIED) unless marked.

### 2.1 Conversations

| Method + route | Body | Success | Notes / errors |
|---|---|---|---|
| `GET conversations?includeArchived=false` | | `200` array of Conversation | Only the caller's conversations. `isArchived` is per caller. |
| `POST direct-conversations` | `{ otherParticipant: {employeeId} }` | `201` Conversation | Find-or-create: returns the existing direct conversation and unarchives it for the caller. `404` if the other employee is not active. |
| `POST group-conversations` | `{ title, initialMembers: [{employeeId}] }` | `201` Conversation | `400 ASQ-CHAT-GROUP-MINIMUM-MEMBERS` if no other member. Title 1-160 chars. Creator becomes Owner. |
| `PUT conversations/{id}/archive` | | `204` | Per member, idempotent, not a lock. `404` non-member. |
| `PUT conversations/{id}/unarchive` | | `204` | Same. |

**Conversation** = `{ id, type, title, membershipRole, lastReadSequence, latestSequence, unreadCount, lastMessage,
participants:[{employeeId, displayName, membershipRole, lastReadSequence}], isArchived }`. Each participant carries
their own read cursor (for "seen by"); live changes arrive as `read.updated`. `unreadCount` never includes your own
messages. `lastMessage` =
`{ id, sequence, sender:{employeeId}, senderDisplayName, body, createdAt, editedAt, deletedAt, attachmentIds }` or
null.

### 2.2 Membership

| Method + route | Body | Success | Errors |
|---|---|---|---|
| `POST conversations/{id}/members` | `{ member: {employeeId} }` | `204` | Owner or Administrator only, Groups only: `409 ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN`; `409 ASQ-CHAT-MEMBER-ALREADY-ACTIVE`; `404` target inactive. Re-adding a former member is allowed; they see only messages from the re-add on. |
| `DELETE conversations/{id}/members/{employeeId}` | | `204` | Owner/Administrator only; cannot remove the Owner (`409 ASQ-CHAT-OWNER-TRANSFER-REQUIRED`); `409 ASQ-CHAT-GROUP-MINIMUM-MEMBERS` if fewer than 2 would remain. |
| `PUT conversations/{id}/members/{employeeId}/role` | `{ role: 2 \| 3 }` | `204` | Owner only: `409 ASQ-CHAT-ROLE-MANAGEMENT-FORBIDDEN`; `409 ASQ-CHAT-OWNER-ROLE-IMMUTABLE`. |
| `POST conversations/{id}/ownership` | `{ newOwner: {employeeId} }` | `204` | Owner only (others get `404`). Previous owner becomes Administrator. |
| `POST conversations/{id}/leave` | | `204` | Members and administrators. Owner: `409 ASQ-CHAT-OWNER-TRANSFER-REQUIRED`. `409 ASQ-CHAT-GROUP-MINIMUM-MEMBERS`. Direct: `409 ASQ-CHAT-DIRECT-IMMUTABLE`. |

Direct conversations are immutable: add/remove/role/leave never apply (VERIFIED, grid).

### 2.3 Messages

| Method + route | Body / query | Success | Notes / errors |
|---|---|---|---|
| `POST conversations/{id}/messages` | `{ clientMessageId, body, attachmentIds }` | `201` Message | `clientMessageId` is a client-generated UUID v4 and makes the call idempotent: replaying the same id returns the original message instead of a duplicate. `body` 1-4000 chars, no control characters except newline/tab. For an attachment-only message send `body: null`; an empty or whitespace-only string is rejected with `400 ASQ-CHAT-INVALID-MESSAGE` (READ). Sending unarchives the conversation for **all** members. Attachments: see 5. `429` after 30 sends per minute per conversation and user. |
| `GET conversations/{id}/messages?beforeSequence&afterSequence&limit=50` | limit 1-100; `beforeSequence` and `afterSequence` are mutually exclusive, both > 0 | `200` array of Message | Newest first when paging backwards (`beforeSequence`), ascending with `afterSequence`. Only messages from the caller's visibility point. |
| `PUT conversations/{id}/messages/{messageId}` | `{ body, expectedVersion }` | `200` Message | Author only (`409 ASQ-CHAT-MESSAGE-AUTHOR-ONLY`), within **15 minutes** (`409 ASQ-CHAT-EDIT-WINDOW-EXPIRED`), `409 ASQ-CHAT-STALE-MESSAGE` on version mismatch. |
| `DELETE conversations/{id}/messages/{messageId}?expectedVersion=n` | | `204` | Same rules; soft delete (body cleared, `deletedAt` set). |
| `PUT conversations/{id}/read` | `{ sequence }` | `204` | Monotonic: never moves backwards. `400 ASQ-CHAT-READ-CURSOR-AHEAD` if beyond the latest message (READ). |

**Message** = `{ id, conversationId, sequence, sender:{employeeId}, senderDisplayName, body, createdAt, editedAt,
deletedAt, rowVersion, attachmentIds, attachments:[{attachmentId, originalName, contentType, sizeBytes}] }`.
`attachments` gives a recipient the name, type and size without downloading (every attachment on a message is Clean).
Note the upload response names the type `validatedContentType`; the message summary names it `contentType`. `sequence` is per-conversation and increasing.

### 2.4 Replay (catch-up)

`GET conversations/{id}/events?afterPosition=0&limit=50` (limit 1-100) → `200`
`{ events:[Event], nextPosition }`. Event = `{ position, eventId, conversationId, eventType, sequence, message,
actorEmployeeId, occurredAt }`. See 4.

### 2.5 Staff directory (for pickers)

`GET /api/internal/v1/staff?search=&page=1&pageSize=25` → `{ items:[{employeeId, displayName}], page, pageSize,
totalCount, totalPages }`. Requires `Chat.Use` and a resolved Chat actor (READ + tested for the auth part).

### 2.6 Rate limits (VERIFIED)

Send: 30 per minute per user per conversation. Upload: 5 per minute per user per conversation. A 429 carries
`Retry-After` = seconds until that window resets (it used to be a flat `1`), and `Retry-After` is CORS-exposed so the
browser can read it. Everything else: up
to 8 concurrent requests per user (16 more queue) before `429 ASQ-CHAT-RATE-LIMITED` with `Retry-After: 1`. A
normal screen load with several parallel reads is not throttled (tested). Request bodies: message 256 KB,
attachment 25 MB.

## 3. Hub (SignalR)

| | |
|---|---|
| URL | `/hubs/chat` |
| Transports | **WebSockets, Server-Sent Events and Long Polling all work** (VERIFIED, each connects, receives a live event and replays). Use the default negotiation. |
| Auth | `Authorization`/cookie, or `accessTokenFactory` (sent as `access_token` on the query string for hub connections). Return a **fresh** token from the factory. |
| Server methods | `SetTyping(conversationId, isTyping)` only (ephemeral typing indicator, see below). Do not call `JoinConversation`/`LeaveConversation`; they were removed. |
| Client events | `chatEvent` (`ChatRealtimeEvent`, below) and `chatTyping` (`{ conversationId, employeeId, displayName, isTyping, occurredAt }`). |
| Groups | The server joins the connection to your personal group only. You receive events for conversations you are currently a member of; knowing a conversation id grants nothing (VERIFIED). |

```js
const hub = new signalR.HubConnectionBuilder()
  .withUrl('/hubs/chat', { accessTokenProvider: () => getFreshToken() }) // or rely on the cookie
  .withAutomaticReconnect()
  .build();
hub.on('chatEvent', e => apply(e));
```

**Connection flow.** Connect → load the conversation list over REST → subscribe (`chatEvent`) → on every
(re)connect, and on tab focus after being hidden, run **replay** for each open conversation from the last
`nextPosition` you stored. The connection is closed by the server when the token expires (15 min): reconnect with a
fresh token (`withAutomaticReconnect` plus a token provider does this). A connection whose identity cannot be
resolved is closed by the server without an error message.

**Event payload** `ChatRealtimeEvent` = `{ conversationId, eventType, sequence, message, actorEmployeeId,
occurredAt, alsoIncludeEmployeeId }`.

| `eventType` | `message` | Meaning |
|---|---|---|
| `message.created` / `message.updated` / `message.deleted` | the message | Append/replace/mark deleted by `message.id` |
| `conversation.membershipChanged` | null | Refetch the conversation list/participants. Also sent once to a member who was removed or left. |
| `read.updated` | null | `actorEmployeeId` read up to `sequence` |

Live delivery is **best-effort**. The database event rows are the source of truth; the client must reconcile with
replay.

**Typing indicator.** Call `hub.send("SetTyping", conversationId, true)` while the user types (at most about every
2.5 s; the server ignores a burst inside 1.5 s per connection and conversation) and `false` when they stop, send or
leave. Others receive `chatTyping`. It is ephemeral and best-effort: nothing is stored or replayed, a caller who is not
an active member is ignored silently, and the typist never receives their own indicator. Clients should drop an
indicator about 6 s after the last "typing" push in case the "stopped" was lost.

**Catch-up without the cursor.** Live events carry no replay `position`, so the reference frontend reconnects by
re-reading REST state (conversation list, plus the newest page of the open conversation) instead of the `/events`
log. That gives current messages, edits, deletes, unread counts and every member's read position.

## 4. Recovery (replay)

Store, per conversation, the highest `nextPosition` you received. After a disconnect, refresh or reconnect call
`GET .../events?afterPosition=<stored>` repeatedly until `events` is empty, applying each event in order
(`message.*` replace by `message.id`; `conversation.membershipChanged` → refetch the conversation list). Use the
returned `nextPosition` as the next cursor; it never goes backwards. First load: `afterPosition=0`.
- Events respect the caller's visibility: you never get events from before you joined, or after you were removed
  (`404` once you are no longer a member) (VERIFIED).
- A live event and the same event via replay can both arrive; dedupe by `eventId` (replay) or `message.id` +
  `rowVersion`.

## 5. Attachments

Flow (VERIFIED end to end on the real Host with a fake clamd): **upload → scanned inline → `Clean` → attach to a
message → members download**.

1. `POST conversations/{id}/attachments` with the **raw file as the request body**, headers
   `Content-Type: <one of the allowed types>` and `X-ASQ-File-Name: <name>` (`Content-Length` is required).
   Success `201` `{ attachmentId, storedFileObjectId, originalName, validatedContentType, sizeBytes, scanState }`
   where `scanState` is `"Clean"` when it succeeds. The response is returned only after the virus scan finished.
2. Send a message with `attachmentIds:[attachmentId]` (the uploader only, and only `Clean` uploads can be used).
   `body` may be empty when there are attachments.
3. Members download with `GET conversations/{id}/attachments/{attachmentId}`; the response is forced to
   `Content-Disposition: attachment`, `X-Content-Type-Options: nosniff` and a sandbox CSP. An upload that is not yet
   attached to a message cannot be downloaded by anyone. Non-members and removed members get `404`.

**Limits and types.** Default max **25 MB** (`Chat:Attachments:MaxBytes`, server-configured). Allowed types:
`application/pdf`, `application/zip`, `application/msword`, the three `openxmlformats` Word/Excel/PowerPoint types,
`image/png`, `image/jpeg`, `image/gif`, `image/webp`, `text/plain`, `text/csv`, `application/octet-stream`. The
server also checks the file's leading bytes against the declared type.

| Error | Status | Meaning |
|---|---|---|
| `ASQ-CHAT-ATTACHMENT-TOO-LARGE` | 400 | Over the size limit |
| `ASQ-CHAT-INVALID-ATTACHMENT` | 400 | Missing/invalid name or a type that is not allowed |
| `ASQ-CHAT-ATTACHMENT-CONTENT-MISMATCH` | 400 | Bytes do not match the declared type |
| `ASQ-CHAT-ATTACHMENT-REJECTED` | 400 | The scanner found malware; the file is discarded |
| `ASQ-CHAT-ATTACHMENT-SCAN-UNAVAILABLE` | 503 | Scanner unreachable, timed out or errored; the file is discarded (fail closed). Offer "try again later". |
| `ASQ-CHAT-ATTACHMENTS-UNAVAILABLE` | 503 | Attachments are disabled or storage failed |
| `429` | | 5 uploads per minute per conversation |

Unattached uploads are cleaned up automatically after about an hour, so do not cache an `attachmentId` across long
idle periods. Attaching someone else's upload, or an unusable one, returns `503 ASQ-CHAT-ATTACHMENTS-UNAVAILABLE`.
**UNVERIFIED:** behavior against a *real* ClamAV inside the Host (the client was verified against a real clamd
container and the Host against a protocol-accurate fake).

## 6. Rules the UI must respect

| Rule | Detail |
|---|---|
| Group minimum | A group always has at least 2 active members. Disable "remove"/"leave" when only 2 remain (the server refuses). |
| Roles | Owner (1), Administrator (2), Member (3). Only Owner changes roles or transfers ownership; Owner and Administrators add/remove members. |
| Leave | Non-owners may leave a group. The Owner must transfer ownership first. Direct conversations cannot be left. |
| Per-member archive | Archive hides a conversation for you only and does not block anything. `includeArchived=true` lists archived ones. |
| Unarchive on send | Any new message unarchives the conversation for every member. Reopening a direct chat unarchives it for you. |
| Direct reuse | `POST direct-conversations` returns the same conversation for a pair, forever. |
| Edit/delete | Author only, within 15 minutes, with `expectedVersion`. |
| Idempotency | Generate a UUID v4 `clientMessageId` per send and reuse it on retry. |
| Read cursor | Send the highest visible `sequence`; unread counts come from the conversation list. |
| Visibility | A member joining or rejoining sees messages from that moment on. |

## 7. Error code table

| Code | Status | Meaning |
|---|---|---|
| `ASQ-CHAT-NOT-FOUND` | 404 | Not found, or you may not know about it |
| `ASQ-CHAT-INVALID-*` (`ACTOR`, `ARCHIVE`, `ATTACHMENT`, `CLIENT-ID`, `DELETE`, `DIRECT`, `EDIT`, `EVENT-REQUEST`, `GROUP`, `HISTORY-REQUEST`, `LEAVE`, `MEMBER`, `MEMBER-ROLE`, `MESSAGE`, `OWNER`, `PARTICIPANT`, `READ-CURSOR`) | 400 | Malformed request |
| `ASQ-CHAT-GROUP-MINIMUM-MEMBERS` | 400 / 409 | Group needs ≥ 2 members (400 on create, 409 on remove/leave) |
| `ASQ-CHAT-MEMBERSHIP-MANAGEMENT-FORBIDDEN` | 409 | Only owner/administrator may add or remove |
| `ASQ-CHAT-ROLE-MANAGEMENT-FORBIDDEN` | 409 | Only the owner changes roles |
| `ASQ-CHAT-OWNER-ROLE-IMMUTABLE` | 409 | The owner's role cannot be changed |
| `ASQ-CHAT-OWNER-TRANSFER-REQUIRED` | 409 | Owner cannot leave/be removed without transferring ownership |
| `ASQ-CHAT-DIRECT-IMMUTABLE` | 409 | Direct conversations cannot change membership |
| `ASQ-CHAT-MEMBER-ALREADY-ACTIVE` | 409 | Already a member |
| `ASQ-CHAT-MESSAGE-AUTHOR-ONLY` | 409 | Only the author may edit/delete |
| `ASQ-CHAT-EDIT-WINDOW-EXPIRED` / `ASQ-CHAT-DELETE-WINDOW-EXPIRED` | 409 | 15-minute window passed |
| `ASQ-CHAT-STALE-MESSAGE` | 409 | `expectedVersion` is out of date: reload the message |
| `ASQ-CHAT-STALE-CONVERSATION` | 409 | Conversation changed concurrently: reload and retry |
| `ASQ-CHAT-MESSAGE-RACE`, `ASQ-CHAT-DIRECT-RACE` | 409 | Concurrent create; reload |
| `ASQ-CHAT-RETRY` | 409 | Transient database conflict: safe to retry the same request |
| `ASQ-CHAT-READ-CURSOR-AHEAD` | 400 | Read cursor beyond the latest message |
| `ASQ-CHAT-PAYLOAD-TOO-LARGE` | 413 | Body over the limit |
| `ASQ-CHAT-RATE-LIMITED` | 429 | Slow down; honor `Retry-After` |
| `ASQ-CHAT-DEADLINE-EXCEEDED` | 408 | The command exceeded its deadline; retry |
| `ASQ-CHAT-PERSISTENCE-UNAVAILABLE` | 503 | Chat is not enabled on this server |
| Attachment codes | see 5 | |
| `ASQ-STAFF-DIRECTORY-UNAVAILABLE` | 503 | Staff directory not available |

## 8. Contract changes vs. earlier shapes

See `chat-client-contract-changes.md`. In short: new `POST .../leave`; new error code
`ASQ-CHAT-GROUP-MINIMUM-MEMBERS`; archive is per member and never a lock; send unarchives everyone; direct chats
are reused; uploads are scanned inline and return `Clean` (there is no `PendingScan` for clients any more); new
attachment error codes; the operation limiter now allows 8 concurrent requests instead of 2; the hub works on all
transports.

## 9. Known limits (tell the UI team)

- Single server instance only (live delivery is per process). Replay recovers anything missed.
- No typing indicators, presence, reactions, search or push/email notifications outside the app. In-app: live
  delivery, replay and unread counts only.
- Email notifications for direct messages and membership changes exist in the server but are **off by default**
  (`Chat:Notifications:EmailEnabled`). Chat is in-app only.

## 7. Reactions, stickers and emoji

- **Reactions** (`like`, `love`, `haha`, `wow`, `sad`, `angry`): one per person per message. `PUT
  conversations/{id}/messages/{messageId}/reaction` with `{ "reaction": "love" }` sets or replaces mine;
  `DELETE` on the same route clears it (idempotent). Both return the message's full current summary
  `[{ reaction, count, employeeIds }]`. Members only (`404` otherwise), never on a deleted message (`409
  ASQ-CHAT-MESSAGE-DELETED`), unknown type `400 ASQ-CHAT-INVALID-REACTION`. Every message DTO now carries `reactions`.
  Live: hub event `chatReaction` = `{ conversationId, messageId, messageSequence, reactions, actorEmployeeId,
  occurredAt }` (the full summary, so a missed push cannot drift; not persisted or replayed). Removal is a soft
  removal (`removed_at`): chat records are never hard-deleted.
- **Stickers** are ordinary messages whose whole body is `[[sticker:<id>]]`; the frontend renders a large sticker.
  There is no server-side sticker catalogue, so an id the client does not know is shown as text.
- **Emoji** are plain Unicode in the message text.
- **Reply.** `POST .../messages` accepts an optional `replyToMessageId` (a message of the same conversation the sender
  can see, else `400 ASQ-CHAT-REPLY-TARGID`). Every message DTO carries `replyTo` (`null` for non-replies):
  `{ messageId, sender, senderDisplayName, bodyPreview, hasAttachments, isDeleted, isRedacted }`, resolved when the
  message is read. UI: a Reply button on each message's hover toolbar, a "Replying to" bar in the composer (Esc or
  the X cancels it), a quote above the reply that scrolls to the original when it is loaded, and the quote shown on
  the pending bubble. A deleted original reads "This message was deleted"; a redacted stub reads "Message unavailable".
- **Mark as unread.** `PUT .../conversations/{id}/unread`. The conversation DTO gains `isMarkedUnread` and `isUnread`
  (`unreadCount > 0 || isMarkedUnread`); `unreadCount` is unchanged. UI: a row menu (also on the details panel) with
  Mark as unread / Mark as read, a dot on a flagged row that has no unread messages, and the sidebar and bell count a
  flagged chat as one. Marking the open chat unread closes it. Opening a flagged chat clears it: the client re-sends
  the current read cursor, which the server treats as dismissing the flag. Hub push `chatUnread` (own devices only)
  keeps other tabs in sync.
- **Delete chat from me.** `DELETE .../conversations/{id}/me`, confirmed in a dialog from the row menu or the details
  panel. The conversation disappears and its history is cleared for the caller only; they stay a member, and a new
  message (or reopening a direct chat) brings it back without the old history. Leaving a group is unchanged.
