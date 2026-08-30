# Feature 14 — Internal Chat

## Scope

Chat is an authenticated internal module. Every role may use it, but every operation also requires conversation membership.

MVP conversation types:

```text
Direct
Department
Administration
General
```

## Membership rules

### General

- Exactly one active General conversation.
- Every active internal user is a member.
- Membership is system-managed; users cannot leave or remove others.

### Department

- Exactly one active conversation per Department.
- Members: active Department employees, its Head(s), all Administration users, and CEO.
- Membership is system-managed from trusted role/Department data.
- A Department archive disables new messages but preserves authorized history.

### Administration

- Exactly one active Administration conversation.
- Members: all Administration users and CEO.
- Membership is system-managed.

### Direct

- Exactly two active internal users.
- Creating the same pair returns the existing conversation.
- Users cannot add a third participant or convert it to a group.

Arbitrary custom groups are outside MVP.

## Message behavior

- Plain text only, normalized line endings, 1–4,000 characters.
- Persist before publishing a realtime event.
- Client supplies UUIDv4 `clientMessageId`; retries do not create duplicates.
- Server assigns immutable message ID, sequence, and UTC creation time.
- History orders by monotonically increasing message sequence.
- A member may edit their own message within a provisional 15-minute window; editing records `editedAt` and emits an event.
- A member may soft-delete their own message within the same window; Administration/CEO do not receive universal content-deletion authority by role alone.
- Hard delete, attachments, reactions, threads, mentions, search, typing, presence, voice/video, bots, and external guests are excluded.

The edit/delete window is provisional and may be changed before implementation through [DECISIONS.md](DECISIONS.md).

## Read state

- Each membership stores `last_read_sequence`.
- Mark-read accepts a sequence visible in that conversation and only moves forward.
- Unread count is the count of visible non-deleted messages after the member's last-read sequence, capped in responses if needed.
- Per-message read receipts are not required for MVP.

## REST and SignalR split

REST is the command/history source:

- List conversations and unread counts.
- Create/get a direct conversation.
- Page message history.
- Send, edit, and soft-delete messages.
- Mark read.

SignalR is the realtime notification channel after commit:

- `message.created`
- `message.updated`
- `message.deleted`
- `read.updated`
- `conversation.membershipChanged`

Clients must recover missed events through REST. SignalR delivery is not the persistence guarantee.

## SignalR authorization

- Hub connection requires authenticated `Chat.Use` actor.
- Joining a conversation group performs a fresh membership check.
- Every command route performs its own authorization; membership established at connection time is not sufficient forever.
- On membership removal, future REST access fails and the server removes active connections from the SignalR group when possible.
- Never trust a client-supplied sender ID, role, Department, timestamp, or sequence.

## Multi-instance deployment

Without a SignalR backplane/provider, realtime fan-out is supported only for one Internal Host instance. PostgreSQL history remains correct, but clients on different instances may miss live events.

Before scaling beyond one instance, approve and configure Azure SignalR or another supported backplane, test reconnect/history recovery, and update [TECH_STACK.md](TECH_STACK.md). Sticky sessions alone do not provide cross-instance fan-out.

## Privacy and moderation

- Chat is internal business communication; users must not paste passwords, access tokens, sensitive applicant files, or unnecessary applicant/client PII.
- Message bodies are not written to application logs, telemetry, exception text, or audit summaries.
- Access is revoked on offboarding/membership removal.
- Retention duration and legal-hold/export process remain open production decisions; do not implement automatic deletion until approved.

## Acceptance criteria

- Every active user sees General.
- Department members, Administration users, and CEO see the correct Department rooms.
- Administration users and CEO see Administration; others do not.
- Repeating direct-conversation creation returns one conversation.
- Non-members cannot list, read, send, edit, delete, mark read, or join realtime groups.
- A persisted message survives restart and can be recovered after a missed realtime event.
- Duplicate client message IDs do not create duplicate messages.
- Message ordering and unread cursors are deterministic under concurrent sends.
- Unauthorized group join, stale membership, sender spoofing, stored-XSS/plain-text, duplicate send, flood limits, token expiry/reconnect, and missed-event recovery tests pass as specified in [TESTING.md](TESTING.md).
