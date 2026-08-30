# Data Model

## General rules

- PostgreSQL is canonical.
- UUIDs identify aggregates; UTC `timestamptz` records time.
- Table/column naming remains lowercase snake_case.
- Important allowlists, maximum lengths, uniqueness, ownership, and state compatibility are enforced in the database as well as Application code.
- Foreign-key delete behavior defaults to `RESTRICT`/`NO ACTION` for business and audit history.
- Historical migrations are immutable.

## Existing tables to preserve

The pinned upstream migration stream already owns:

- Departments, Services, Company Content, Portfolio, and Careers roots.
- D-20 content revisions, immutable children, typed publication events, and catalogs.
- `career_applications`, `cv_files`, `career_application_status_history`.
- `service_requests`, `service_request_attachments`, `service_request_status_history`.
- `notification_outbox`.

Do not recreate these under new names.

## Required career authoring additions

Incrementally add to `career_opportunities`:

| Column | Type | Rule |
| --- | --- | --- |
| `row_version` | bigint | NOT NULL default 0; increment once per successful management command |

Add `career_opportunity_audit_events`:

| Column | Type | Rule |
| --- | --- | --- |
| `id` | uuid PK | Server generated |
| `career_opportunity_id` | uuid FK | RESTRICT |
| `operation` | varchar(40) | Exact allowlist such as `Created`, `Updated`, `Opened`, `Closed`, `Archived` |
| `actor_tenant_id` | uuid | Required for human action |
| `actor_object_id` | uuid | Required for human action |
| `version_before` | bigint | Nonnegative |
| `version_after` | bigint | Exactly `version_before + 1` |
| `correlation_id` | uuid/varchar per existing convention | Required |
| `occurred_at` | timestamptz | Required |

Audit rows are append-only. Do not store full opportunity descriptions redundantly unless a later audit requirement approves it.

## Required D-18 submission additions

Add `workflow_version bigint NOT NULL DEFAULT 0` to both submission aggregates.

Add these target fields to both concrete status-history tables:

```text
actor_type
actor_tenant_id
actor_object_id
actor_application_role
actor_scope_group_id
actor_department_id
actor_display_name_snapshot
reason_code
reason_note
operation_id
version_before
version_after
```

Rules:

- `actor_type` exact allowlist: `User`, `System`.
- User rows require tenant/object/application-role/scope-group/Department IDs.
- `reason_note` normalized plain text, maximum 500 characters.
- `operation_id` UUIDv4 and unique per aggregate.
- `version_after = version_before + 1`.
- Aggregate status update and history insert occur in one transaction.
- Existing foundation reviewer snapshot columns may remain for old rows; new human writes use target fields.

## Chat tables

### `chat_conversations`

| Column | Type | Rule |
| --- | --- | --- |
| `id` | uuid PK | Server generated |
| `conversation_type` | varchar(24) | `Direct`, `Department`, `Administration`, `General` |
| `title` | varchar(160) | Required for system rooms; null for Direct |
| `department_id` | uuid FK nullable | Required only for Department |
| `direct_tenant_id` | uuid nullable | Required only for Direct |
| `direct_first_object_id` | uuid nullable | Canonically smaller Direct participant |
| `direct_second_object_id` | uuid nullable | Canonically larger Direct participant |
| `is_active` | boolean | NOT NULL default true |
| `created_at` | timestamptz | Required |
| `created_by_tenant_id` | uuid nullable | Null for system bootstrap |
| `created_by_object_id` | uuid nullable | Null for system bootstrap |

Constraints/indexes:

- One active General conversation.
- One active Administration conversation.
- One active Department conversation per Department.
- Direct rows require all three direct identity columns, `first < second`, and a unique tuple.
- Non-Direct rows require direct identity columns null.
- Department ID is required only for Department conversations.

### `chat_conversation_members`

| Column | Type | Rule |
| --- | --- | --- |
| `conversation_id` | uuid FK | Composite PK part |
| `tenant_id` | uuid | Composite PK part |
| `object_id` | uuid | Composite PK part |
| `display_name_snapshot` | varchar(200) | Presentation snapshot, not authority |
| `membership_source` | varchar(24) | `General`, `Department`, `Administration`, `Direct` |
| `is_active` | boolean | Current access flag |
| `joined_at` | timestamptz | Required |
| `left_at` | timestamptz nullable | Required when inactive |
| `last_read_sequence` | bigint | NOT NULL default 0; monotonic |

The authoritative role/Department membership remains external. This table is the Chat module's synchronized access projection.

### `chat_messages`

| Column | Type | Rule |
| --- | --- | --- |
| `id` | uuid PK | Server generated |
| `sequence` | bigint identity | Monotonic ordering token |
| `conversation_id` | uuid FK | Required |
| `sender_tenant_id` | uuid | Composite FK to active/historical membership identity |
| `sender_object_id` | uuid | Composite FK to membership identity |
| `sender_display_name_snapshot` | varchar(200) | Presentation snapshot |
| `client_message_id` | uuid | Idempotency key supplied by sender |
| `body` | varchar(4000) nullable | Nonempty unless soft-deleted |
| `created_at` | timestamptz | Server UTC |
| `edited_at` | timestamptz nullable | Server UTC |
| `deleted_at` | timestamptz nullable | Server UTC |
| `row_version` | bigint | NOT NULL default 0 |

Constraints/indexes:

- Unique `(conversation_id, sequence)`.
- Unique `(conversation_id, sender_tenant_id, sender_object_id, client_message_id)`.
- Sender identity must have a membership row for the conversation.
- Live body is normalized and nonempty; deleted body is null or a fixed non-sensitive tombstone representation.
- Index `(conversation_id, sequence DESC)` for history/unread access.

## File-download audit

Add a concrete append-only audit table rather than logging file access only to text logs:

```text
submission_file_access_audit
  id
  aggregate_kind            -- exact CareerApplication/ServiceRequest allowlist
  aggregate_id
  file_id
  actor_tenant_id
  actor_object_id
  actor_application_role
  actor_scope_group_id
  actor_department_id
  correlation_id
  accessed_at
  outcome                    -- exact Succeeded/Denied/NotClean/NotFound allowlist
```

Do not store file bytes, Blob URLs, storage keys, applicant emails, or message bodies in audit rows.

## Staff-directory dependency

Authentication/staff provisioning is externally owned. Chat requires a provider that can supply active users, business roles, and Department memberships. Do not create a competing password/account store. If the authentication owner supplies a local staff projection, Chat consumes it through an Application port; otherwise a dedicated synchronization adapter must populate `chat_conversation_members`.
