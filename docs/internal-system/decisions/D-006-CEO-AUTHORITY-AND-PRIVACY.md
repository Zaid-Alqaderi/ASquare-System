# D-006 — CEO Authority and Explicit Privacy Exception

- Status: Locked
- Date: 2026-08-31
- Owners: Authorization foundation and Chat

## Decision

The CEO has the highest business authority and receives the global business-operation override.

The override does not grant automatic access to private Chat content. Conversation content, attachments, identifiers, searches and unread counts require explicit active membership.

## Consequences

- Authentication, validation, constraints, concurrency and auditing always apply to CEO actions.
- Business modules implement the CEO override unless an explicit policy excludes it.
- Chat enforces membership for the CEO exactly as it does for other employees.
- Security metadata may be audited without exposing message content.
