# Chat: backend audit (Part 1)

Read from the C# (controllers, hub, repository, attachment storage, rate limiting, Host wiring) and then **verified against a running Host + Postgres + ClamAV** with the seeded admin session (cookie) and a second passive member. Where this document disagrees with `docs/chat-frontend-handoff.md`, this document is the live result and the handoff is stale (see section 11).

Evidence tags: **LIVE** = observed against the running Host in this audit; **READ** = code only.

## 0. Headline findings

| # | Finding | Type | Status |
|---|---|---|---|
| G1 | **Chat is OFF by default.** Every chat route returns `503 ASQ-CHAT-PERSISTENCE-UNAVAILABLE` (and `/staff` returns `503 ASQ-STAFF-DIRECTORY-UNAVAILABLE`) unless `Chat:Persistence:Enabled=true`. It is `false` in `appsettings.Example.json` and unset in the Host's `appsettings*.json`. The tables exist (`chat_*` in the migrated dev DB). Attachments additionally need `Chat:Attachments:MaxBytes`. | Config gate, not a code defect | Worked around locally: `Chat__Persistence__Enabled=true` and `Chat__Attachments__MaxBytes=26214400` appended to the gitignored repo-root `.env` (LIVE: chat then works). **Needs a decision**: enable it in `appsettings.Development.json` (and set it in the Render/production config). |
| G2 | **Attachment metadata is not available to recipients.** A message carries only `attachmentIds` (GUIDs). The name, type and size are returned only in the *upload* response (to the uploader). No GET returns them, and `Content-Disposition` (which has the file name) is **not CORS-exposed** (`Access-Control-Expose-Headers` is `X-Activation-Email,X-Correlation-Id` only), so a browser at `:3002` cannot read the name from a download response either. `Content-Type` is readable. | Real backend gap | **Flagged, not fixed.** UI degrades gracefully (see Part 2 notes). Smallest fixes: add attachment metadata (`originalName`, `contentType`, `sizeBytes`) to `ChatMessageDto`, or add `Content-Disposition` to `ExposedHeaders`. |
| G3 | **No typing indicators, no reactions, no presence.** The hub has zero client-callable methods (`Method does not exist` for any invoke, LIVE). Not built on the backend. | Absent feature | The UI does not fake them. |
| G4 | **No endpoint for other members' read positions.** `read.updated` events carry `{actorEmployeeId, sequence}`, and the conversation DTO has only the caller's own `lastReadSequence`. Read receipts are only derivable from live events plus the `/events` replay. | Design limit | The UI derives per-member "seen up to" from replayed + live `read.updated` events. |
| G5 | `429` always says `Retry-After: 1`, but the message and upload limits are 60-second fixed windows (LIVE: the 31st send in a minute is 429 and stays 429 until the window resets). | Minor inaccuracy | The UI backs off longer than 1 s. |
| G6 | Docs drift: `chat-frontend-handoff.md` says enums are integers; live they are **strings** (`"Direct"`, `"Owner"`), and string values are accepted on input. `sender` also carries an extra `isValid` field. | Doc bug | Client follows the live behaviour. |

Nothing else was found broken. Every route, every membership rule, the attachment pipeline, the rate limits and the hub behaved as read in code.

## 1. Authentication and authorization (all routes and the hub)

- Policy `Chat.Use` on `ChatController`, `StaffDirectoryController` and the hub. It is satisfied by **any Active employee** (D-028/D-030); there is no chat role or permission. (READ; LIVE for the admin.)
- The actor is resolved by `ChatActorResolver` from the authenticated principal (JWT `sub` + `identity_provider` claims -> employee via identity links; display name from `employees.display_name`). HTTP and the hub use the same path. Unresolvable identity -> `401` on HTTP, connection aborted on the hub.
- Credential sources, in order: hub `access_token` query (hub path only; redacted from the query before logging), the `identity_access` HttpOnly cookie, `Authorization: Bearer`. **LIVE: cookie authentication works for the hub on WebSockets, Server-Sent Events and Long Polling**; unauthenticated negotiate -> `401`. (The handoff marks browser-cookie hub auth UNVERIFIED; it is now verified at the protocol level.)
- CORS (`InternalCorsPolicyProvider`): internal origins, `AllowCredentials`, any header, methods GET/POST/PUT/PATCH/DELETE/OPTIONS. CSRF (`CsrfProtectionMiddleware`): every state-changing request needs `X-Requested-With: fetch`; `/hubs/*` is exempt; chat attachment upload is a **raw-body** route exempt from the JSON/multipart content-type rule but still needs the header.
- The hub aborts the connection when the access token expires (15 minutes): the client must obtain a fresh cookie (refresh) before reconnecting.
- Non-members, removed members and unknown ids all get `404` (never `403`) on conversation-scoped routes. Errors are `application/problem+json` with `title` = the error code.

## 2. Enumerations (LIVE: serialized as strings)

`ChatConversationType`: `Direct` (exactly two people, immutable, find-or-create per pair, no title) and `Group` (title 1-160, at least 2 active members, membership managed).
`ChatMembershipRole`: `Owner` (creator; the only role that changes roles or transfers ownership; cannot leave without transferring), `Administrator` (adds/removes members, cannot change roles), `Member`.
`ChatOperationStatus` maps to HTTP: NotFound 404, Validation 400, Conflict 409, DependencyUnavailable 503, else 500.

## 3. REST routes (`/api/internal/v1/chat`, all `Chat.Use`, all under the `chat-operation` concurrency limiter)

| Method + route | Request | Success | Errors (title = code) |
|---|---|---|---|
| `GET conversations?includeArchived=false` | | 200 `Conversation[]` (only the caller's; archive is per caller) | |
| `PUT conversations/{id}/archive` / `unarchive` | | 204, idempotent, personal view flag, does not lock anything | 404 non-member |
| `POST direct-conversations` | `{ otherParticipant:{employeeId} }` | 201 `Conversation` (returns the existing one and unarchives it for the caller) | 404 other not Active; 400 `ASQ-CHAT-INVALID-DIRECT` (self) |
| `POST group-conversations` | `{ title, initialMembers:[{employeeId}] }` | 201 `Conversation`; creator = Owner | 400 `ASQ-CHAT-GROUP-MINIMUM-MEMBERS`, `ASQ-CHAT-INVALID-GROUP`; 404 a member not Active |
| `GET conversations/{id}/messages?beforeSequence&afterSequence&limit` | limit 1-100 (default 50); before/after mutually exclusive, both >0 | 200 `Message[]`. **LIVE order: newest first by default and with `beforeSequence`; ascending with `afterSequence`** | 400 bad params |
| `POST conversations/{id}/messages` | `{ clientMessageId (UUID v4), body (<=4000, nullable if attachments), attachmentIds[] }` | 201 `Message`. Idempotent per (sender, clientMessageId) (LIVE). Unarchives the conversation for everyone | 400 `ASQ-CHAT-INVALID-CLIENT-ID` (non-v4), `ASQ-CHAT-INVALID-MESSAGE` (blank), `ASQ-CHAT-INVALID-ATTACHMENT`; 503 `ASQ-CHAT-ATTACHMENTS-UNAVAILABLE` (attachment not usable / not yours); 429 |
| `PUT conversations/{id}/messages/{messageId}` | `{ body, expectedVersion }` | 200 `Message` (`editedAt` set) | 409 `ASQ-CHAT-MESSAGE-AUTHOR-ONLY`, `ASQ-CHAT-EDIT-WINDOW-EXPIRED` (15 min), `ASQ-CHAT-STALE-MESSAGE` (LIVE) |
| `DELETE conversations/{id}/messages/{messageId}?expectedVersion` | | 204, soft delete (`deletedAt`, body cleared) | 409 `...AUTHOR-ONLY`, `...DELETE-WINDOW-EXPIRED`, `...STALE-MESSAGE` |
| `PUT conversations/{id}/read` | `{ sequence }` | 204, monotonic | 400 `ASQ-CHAT-READ-CURSOR-AHEAD` (LIVE), `ASQ-CHAT-INVALID-READ-CURSOR` |
| `GET conversations/{id}/events?afterPosition&limit` | limit 1-100 | 200 `{ events[], nextPosition }` (durable replay, filtered by the caller's visibility) | 404 once no longer a member (LIVE) |
| `POST conversations/{id}/members` | `{ member:{employeeId} }` | 204 | 409 `...MEMBERSHIP-MANAGEMENT-FORBIDDEN` (direct, or not Owner/Admin), `ASQ-CHAT-MEMBER-ALREADY-ACTIVE`; 404 not Active |
| `DELETE conversations/{id}/members/{employeeId}` | | 204 | 409 `...MEMBERSHIP-MANAGEMENT-FORBIDDEN`, `ASQ-CHAT-OWNER-TRANSFER-REQUIRED`, `ASQ-CHAT-GROUP-MINIMUM-MEMBERS` |
| `PUT conversations/{id}/members/{employeeId}/role` | `{ role: "Administrator"\|"Member" }` | 204 | 409 `ASQ-CHAT-ROLE-MANAGEMENT-FORBIDDEN` (not Owner), `ASQ-CHAT-OWNER-ROLE-IMMUTABLE`; 400 `ASQ-CHAT-INVALID-MEMBER-ROLE` |
| `POST conversations/{id}/ownership` | `{ newOwner:{employeeId} }` | 204; the old owner becomes Administrator (LIVE) | 404 not the owner; 409 `ASQ-CHAT-DIRECT-IMMUTABLE` |
| `POST conversations/{id}/leave` | | 204 | 409 `ASQ-CHAT-DIRECT-IMMUTABLE`, `ASQ-CHAT-OWNER-TRANSFER-REQUIRED`, `ASQ-CHAT-GROUP-MINIMUM-MEMBERS` |
| `POST conversations/{id}/attachments` | **raw file body**, headers `Content-Type`, `X-ASQ-File-Name`, `Content-Length` required | 201 `{ attachmentId, storedFileObjectId, originalName, validatedContentType, sizeBytes, scanState }` | see section 6 |
| `GET conversations/{id}/attachments/{attachmentId}` | | 200 file (`attachment` disposition, `nosniff`, sandbox CSP, `no-store`) | 404 `ASQ-CHAT-ATTACHMENT-NOT-READY` (not yet attached to a message), 404 non-member, 503 |
| `GET /api/internal/v1/staff?search&page&pageSize` | pageSize 1-100, search <=100, no control chars, no repeated params | 200 `{ items:[{employeeId,displayName}], page, pageSize, totalCount, totalPages }` | 400 `ASQ-STAFF-DIRECTORY-INVALID-QUERY` |

Shapes (LIVE): `Conversation = { id, type, title|null, membershipRole, lastReadSequence, latestSequence, unreadCount, lastMessage|null, participants:[{employeeId, displayName, membershipRole}], isArchived }`. `Message = { id, conversationId, sequence, sender:{employeeId,isValid}, senderDisplayName, body|null, createdAt, editedAt, deletedAt, rowVersion (Guid), attachmentIds[] }`. `lastMessage` has the same fields minus `conversationId`/`rowVersion`.

## 4. The hub (`/hubs/chat`)

- **Server methods: none** (LIVE: invoking any name returns `HubException: Method does not exist`). The hub is server-to-client only.
- On connect the server adds the connection to the personal group `user:{employeeId}` only. Knowing a conversation id grants nothing.
- Single client event: **`chatEvent`**, payload `{ conversationId, eventType, sequence, message|null, actorEmployeeId, occurredAt, alsoIncludeEmployeeId|null }` (LIVE keys confirmed).

| `eventType` | `message` | Recipients (LIVE: includes the sender) | Meaning |
|---|---|---|---|
| `message.created` / `message.updated` / `message.deleted` | the message | active members whose visibility includes that sequence | append / replace / mark deleted by `message.id` |
| `read.updated` | null | active members | `actorEmployeeId` has read up to `sequence` |
| `conversation.membershipChanged` | null | active members, plus once the removed/leaving member | refetch conversations and participants |

- Durable rows (`chat_message_events`) are the source of truth; live fan-out is best-effort and never rolls back a command. Recovery = `GET .../events?afterPosition=<last nextPosition>` until empty; dedupe by `eventId` (replay) or `message.id`+`rowVersion`. Replay returns the *current* state of a message, not a historical snapshot.
- Transports: WebSockets, SSE and Long Polling all connected and delivered events (LIVE).

## 5. Read receipts, edit, delete, reactions, typing (complete inventory)

- **Read receipts: supported** via `PUT read` + `read.updated` (monotonic cursor; unread counts come from the conversation list). Per-member cursors are not exposed except through events (G4).
- **Edit / delete: supported**, author only, 15-minute window, optimistic concurrency by message `rowVersion` (`expectedVersion`), soft delete.
- **Archive / unarchive: supported** (per member; a new message unarchives for everyone; reopening a direct chat unarchives it for the caller).
- **Ownership transfer, role change, add/remove, leave: supported** (section 3/8).
- **Not present anywhere in the module:** typing indicators, reactions, presence, message search, pinning, mentions, threads, group rename/title edit, conversation delete, per-conversation mute, unread total endpoint, link previews, message forwarding.
- Email/notification outbox for direct messages and membership changes exists but is **off by default** (`Chat:Notifications:EmailEnabled=false`, in-app only).

## 6. Attachments (LIVE)

- Same pipeline as Files/Submissions: bytes go through the shared `IFileObjectStore`, are scanned by the shared `IFileScanner` (ClamAV `INSTREAM`), and metadata is recorded through `IStoredFileObjectService` (`stored_file_objects`). Container `chat`.
- **The scan runs inline during the upload request.** Only a definitive Clean verdict returns `201` with `scanState:"Clean"`. So a sender never sees a Pending attachment, and a message can only ever reference Clean attachments; recipients never see anything but Clean ones. Scan-status awareness therefore means mapping upload failures (below), not rendering states.
- Limits: 25 MB (`Chat:Attachments:MaxBytes`, hard cap 100 MB), request cap 25 MB (413 `ASQ-CHAT-PAYLOAD-TOO-LARGE`), upload deadline 60 s (408). Allowed types: pdf, zip, doc, docx, xlsx, pptx, png, jpeg, gif, webp, txt, csv, octet-stream. Leading bytes must match the declared type; HTML/SVG-looking text is rejected. Name <=255 chars, no control chars.
- LIVE results: png upload 201 Clean; `application/x-msdownload` -> 400 `ASQ-CHAT-INVALID-ATTACHMENT`; png bytes as pdf -> 400 `ASQ-CHAT-ATTACHMENT-CONTENT-MISMATCH`; **EICAR -> 400 `ASQ-CHAT-ATTACHMENT-REJECTED`**; download before it is attached to a message -> 404 `ASQ-CHAT-ATTACHMENT-NOT-READY`; after attaching, download 200 with `Content-Type: image/png` and `Content-Disposition: attachment; filename="pixel.png"` (not readable cross-origin, G2). Scanner unreachable -> 503 `ASQ-CHAT-ATTACHMENT-SCAN-UNAVAILABLE` (fail closed, READ).
- An unattached upload is deleted after about an hour. Only the uploader can attach it, only once.

## 7. Rate limiting and payload limits (LIVE)

| Limit | Value | On hit |
|---|---|---|
| `chat-operation` (all controller routes except send/upload have this too) | 8 concurrent per user, **queue of 16 waits** (not failed) | beyond that: 429 |
| `chat-message` (send) | 30 per 60 s per (user, conversation), fixed window, no queue | **LIVE: 30x 201, then 429** `application/problem+json` `{ title:"Too many chat requests.", errorCode:"ASQ-CHAT-RATE-LIMITED" }` + `Retry-After: 1` (G5) |
| `chat-attachment` (upload) | 5 per 60 s per (user, conversation) | 429 |
| Body caps | message/command 256 KB, attachment 25 MB | 413 `ASQ-CHAT-PAYLOAD-TOO-LARGE` |
| Deadlines | command 15 s, upload 60 s | 408 `ASQ-CHAT-DEADLINE-EXCEEDED` |

## 8. Who can do what (all enforced server-side; LIVE unless noted)

| Action | Rule |
|---|---|
| Create direct | Any Active employee, with any other Active employee; not self (400). Existing pair returns the same conversation. |
| Create group | Any Active employee; title 1-160; at least one other Active member; creator = Owner. |
| Add member | Group only; Owner or Administrator; target must be Active and not already a member (re-adding a former member is allowed; they only see messages from the re-add). |
| Remove member | Group only; Owner or Administrator; cannot remove the Owner; a group never drops below 2 active members. |
| Change role | Group only; **Owner only**; target may be set to Administrator or Member; the Owner's role is immutable. |
| Transfer ownership | Owner only; new owner must be an active member; the old owner becomes Administrator. |
| Leave | Group members and administrators; the Owner must transfer first; direct chats cannot be left; never below 2 members. |
| Send | Any active member. Attachments: uploader's own, Clean, unattached. |
| Edit / delete a message | The sender only, within 15 minutes, with the current `rowVersion`. There is no moderator delete. |
| Read / archive | Any active member, for themselves only. |
| Search staff | Any Active employee (Active employees only, includes the caller). |

## 9. Staff directory

`GET /api/internal/v1/staff`: Active employees only, case-insensitive substring on `display_name` (`ILIKE`, wildcards escaped), ordered by name then id, paged (max 100), returns only `{ employeeId, displayName }` (no department, role or photo). It includes the caller, so pickers must filter the caller out. This is separate from `GET /api/v1/profiles` (which has departments but is a different module).

## 10. Live verification summary (what was and was not exercised)

Verified live with the seeded admin (cookie session) and two passive Active employees (A2mby, Chief Executive): staff search; direct find-or-create and self-rejection; group create/min-members; send + idempotent replay + invalid ids/bodies; edit + stale edit; read cursor + ahead; events replay + 404 after leaving; ordering and both paging directions; add/remove/re-add member; role change and owner immutability; ownership transfer and leave; archive/unarchive; attachments (upload, type/content/EICAR rejection, not-ready, download, headers); rate limit (30 then 429); hub on three transports with cookie auth and live `message.created` + `read.updated`; unauthenticated 401.

**Not exercisable with the available identities** (only the admin can log in; the other employees have no MFA enrollment): a message or read cursor originating from a *different* authenticated person, and the action being performed by a non-owner (for example an Administrator being refused a role change). Those paths use the same server code (events carry `actorEmployeeId`), and the UI handles the "someone else" branch by comparing `sender.employeeId` to the caller; they are covered only by reading the code, not by a second live login.

## 11. Stale statements in `docs/chat-frontend-handoff.md`
- "Enums are integers" is wrong (live: strings, both accepted).
- Browser cookie auth for the hub is no longer UNVERIFIED at the protocol level (section 1).
- Otherwise the handoff matched the live behaviour (routes, error codes, limits, event names).

## 12. Resolution (gaps fixed, then UI built)

| Gap | Fix | Verified |
|---|---|---|
| G1 chat off by default | `Chat:Persistence:Enabled=true`, `Chat:Attachments`, and the ClamAV scanner set in `appsettings.Development.json` (production untouched: decide per environment) | live |
| G2 attachment metadata | `ChatMessageDto.attachments[{attachmentId, originalName, contentType, sizeBytes}]` (ids kept) | backend test + live UI |
| G3 typing | hub method `SetTyping` + ephemeral `chatTyping` push to other active members only, throttled | backend test (real hub, 3 users) |
| G4 read positions | `participants[].lastReadSequence` | backend test + live UI |
| G5 Retry-After | real seconds until the window resets; `Retry-After` and `Content-Disposition` are now CORS-exposed (browser could not read them) | backend test |
| G6 docs | handoff and realtime contract corrected | n/a |
| New | a member's own messages counted as unread for them: fixed in both unread queries | backend test |
| Not built (absent by design) | reactions, presence, message search, group rename | n/a |

Frontend: `features/chat` at `/communication/chat` (sidebar "Messages"). Not verified live: messages/typing/read events originating from a second logged-in person (no second login exists); covered by backend tests with real users and by reducer unit tests. The 15-minute token-expiry reconnect was not conclusively exercised.
