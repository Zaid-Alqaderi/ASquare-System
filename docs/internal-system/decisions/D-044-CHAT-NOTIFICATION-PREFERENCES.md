# D-044 — Chat Desktop-Notification Preference

- Status: **Accepted / owner-directed**
- Date: 2026-10-01
- Owner: Chat
- Related: [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-OWNERSHIP.md), [D-030](D-030-CHAT-MODULE-RATIFICATION.md), [D-033](D-033-MIGRATION-HISTORY-REGENERATION.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md)

## Context

The Profile UI exposes an employee-level Chat notification switch, while the existing `muted_at` value is scoped to one conversation. A durable global preference must not be stored on the Organization-owned employee row or inferred from client storage.

## Decision

Chat owns `internal.chat_notification_preferences` and the authenticated `GET`/`PUT /api/internal/v1/chat/preferences/notifications` contract.

| Column | PostgreSQL definition | Rule |
|---|---|---|
| `employee_id` | `uuid` | Primary key and FK to `internal.employees(id)` with `RESTRICT`. |
| `desktop_notifications_enabled` | `boolean NOT NULL DEFAULT false` | Explicit opt-in; browser permission remains independently required. |
| `updated_at` | `timestamptz NOT NULL` | Server-generated UTC update time. |
| `row_version` | `uuid NOT NULL` | Optimistic-concurrency token. |

There are no secondary indexes: the primary-key lookup is the only access path. A missing row reads as disabled with a null row version. The first `PUT` creates the row; later writes must submit the current row version and stale writes return `409 Conflict`. The employee can read and update only their own preference, derived from authenticated request identity.

Migration `AddChatNotificationPreferences` is additive and follows `AddCommitteePermissions` in the single central `InternalSystemDbContext` migration stream. It does not overlap public-site data or alter any existing Chat table.

## Consequences

- D-030's five-table inventory is extended by this preference table only.
- The preference gates browser desktop notifications globally; per-conversation mute remains independent.
- No database-generated or server-derived fields are accepted as user form inputs.
