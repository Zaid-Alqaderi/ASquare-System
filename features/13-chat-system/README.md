# 13 — Chat System

**Status:** Not started

> Coordination only. Private membership authorization and the explicit CEO exception are normative.

## Purpose

Coordinate private direct and custom group conversations for active employees.

## Included scope

- Direct and group conversations with explicit membership and group owner/administrator management.
- Ordered messages, read/unread state, 15-minute sender edits and audit-safe removal tombstones.
- Private attachments using the File-storage foundation and optional real-time delivery.

## Excluded scope and boundaries

- No automatic CEO access to private content, attachments, identifiers, search or unread counts.
- No automatic company, department or Administration Committee rooms in version one.
- No employee password or external provider-subject duplication in Chat tables.

## Authorization summary

All active employees may create direct or custom group conversations. Only explicit active members may access conversation content, including CEO. Group owners and administrators manage group membership; only a sender may edit within 15 minutes or remove that sender's message from normal display.

## Data and integration boundaries

Chat owns conversations, memberships, messages, message events and attachment links. Attachments reference clean objects owned by File-storage foundation and remain private to active conversation members. Business tables use local `employee_id` only.

## Expected implementation locations

- Chat production module under `src/Modules/`.
- Membership, privacy, message and storage tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Require active-employee identity resolution and the File-storage foundation contract.
- Ratify the Chat physical model, exact constraints/indexes, sole owners and migration ordering.
- Decide the optional real-time delivery implementation without weakening persisted authorization.

## Required completion evidence

- Explicit-membership tests for all access paths, including CEO denial when not a member.
- Direct uniqueness, membership removal, read cursor, edit-window, tombstone and attachment tests.
- Private-content non-disclosure and smoke tests plus independent review approval.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md)
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [CEO privacy decision](../../docs/internal-system/decisions/D-006-CEO-AUTHORITY-AND-PRIVACY.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
