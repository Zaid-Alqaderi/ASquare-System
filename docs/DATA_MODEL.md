# Internal System Data Model

## Ownership and rules

This is the implemented model for the Internal Backend. PostgreSQL is canonical;
UUIDs identify aggregates and UTC `timestamptz` records time. EF Core migrations
are the only schema-change mechanism. The Internal Backend must not recreate or duplicate the
Website Backend's departments, services, careers, submissions, content,
attachments, publication, or notification-outbox roots. Obtain the Website
schema and record the cross-host API mapping before implementing integration.

Authentication/staff provisioning is externally owned. The Internal database
stores a provider-neutral active-employee projection for Chat participant checks;
it does not create a competing password or identity store.

## Internal-owned roots

The Internal database may own employee-facing authorization projections, chat,
internal audit/correlation records, and future modules explicitly added to
scope. Business data that appears on the public site remains Website-owned.

### `staff_directory_entries`

| Column | Type | Rule |
| --- | --- | --- |
| `tenant_id`, `object_id` | uuid composite PK | Immutable provider subject identity |
| `display_name` | varchar(256) | Validated presentation snapshot |
| `business_role` | varchar(32) | `Employee`, `Head`, `GlobalAdministrator`, or `CEO` |
| `department_ids` | uuid[] | Department identifiers from the approved source |
| `is_administration_committee_member` | boolean | Committee projection, default false |
| `is_active` | boolean | Only active rows may start or join Chat |
| `created_at`, `updated_at` | timestamptz | Sync timestamps |

`IStaffDirectorySynchronizer` upserts the active source set and deactivates
missing rows. The source adapter is unavailable until the identity owner supplies
its contract; deactivation preserves historical Chat snapshots.

## Chat tables

### `chat_conversations`

| Column | Type | Rule |
| --- | --- | --- |
| `id` | uuid PK | Server generated |
| `conversation_type` | varchar(16) | Exact allowlist: `Direct`, `Group` |
| `title` | varchar(160) | Required for Group; null for Direct |
| `created_by_tenant_id` | uuid | Required |
| `created_by_object_id` | uuid | Required |
| `owner_tenant_id` | uuid | Required for Group; null for Direct |
| `owner_object_id` | uuid | Required for Group; null for Direct |
| `direct_first_tenant_id` | uuid | Canonically smaller Direct participant tenant; null for Group |
| `direct_first_object_id` | uuid | Canonically smaller Direct participant; null for Group |
| `direct_second_tenant_id` | uuid | Canonically larger Direct participant tenant; null for Group |
| `direct_second_object_id` | uuid | Canonically larger Direct participant; null for Group |
| `is_active` | boolean | Default true |
| `created_at` | timestamptz | Server UTC |
| `row_version` | bigint | Default 0 |

Direct rows require both canonical participant tenant/object pairs and a unique
active pair.
Group rows require an owner and title; direct identity columns remain null.
There are no system-room rows in this scope.

### `chat_conversation_members`

| Column | Type | Rule |
| --- | --- | --- |
| `conversation_id` | uuid FK | Composite primary-key part |
| `tenant_id` | uuid | Composite primary-key part |
| `object_id` | uuid | Composite primary-key part |
| `display_name_snapshot` | varchar(200) | Presentation only |
| `membership_role` | varchar(16) | `Owner`, `Admin`, or `Member` |
| `joined_at` | timestamptz | Required |
| `left_at` | timestamptz nullable | Set when removed/deactivated |
| `is_active` | boolean | Current access flag |
| `last_read_sequence` | bigint | Default 0; monotonic |

Direct memberships are immutable. Group owners/admins may add or remove active
members. Membership removal is an authorization change, not a message delete.

### `chat_messages`

| Column | Type | Rule |
| --- | --- | --- |
| `id` | uuid PK | Server generated |
| `conversation_id` | uuid FK | Required |
| `sequence` | bigint | Monotonic per conversation |
| `sender_tenant_id` | uuid | Must be an active member at send time |
| `sender_object_id` | uuid | Must be an active member at send time |
| `sender_display_name_snapshot` | varchar(200) | Presentation only |
| `client_message_id` | uuid | Unique per conversation and sender |
| `body` | varchar(4000) nullable | Non-empty unless attachment-only/deleted |
| `created_at` | timestamptz | Server UTC |
| `edited_at` | timestamptz nullable | Server UTC |
| `deleted_at` | timestamptz nullable | Server UTC tombstone |
| `row_version` | bigint | Default 0 |

Unique `(conversation_id, sequence)` and
`(conversation_id, sender_tenant_id, sender_object_id, client_message_id)`.
History queries use `(conversation_id, sequence DESC)`.

### `chat_message_events`

Metadata-only append-only events for realtime recovery/audit: event ID,
conversation/message IDs, event type allowlist, sequence, actor identity, and
UTC timestamp. Never store message bodies or attachment bytes.

### `chat_attachments`

References a private stored object by opaque ID. `message_id` is nullable while
an upload is staged, then is set exactly once when the uploader sends a message;
the uploader tenant/object IDs prevent cross-actor claiming. Original-name
snapshot, validated content type/size, scan state, created UTC, and deletion/
tombstone metadata are persisted. Chat membership is checked for every upload,
claim, and download; only `Clean` files can be downloaded. The current provider
uses a private filesystem quarantine and can be replaced by a Blob/Defender
adapter behind the same application port.

## Cross-host mapping and migration stream

Website-owned features are mapped to committed Website public endpoints in
`WEBSITE_BACKEND_INTEGRATION.md`; no website tables are duplicated. The Internal
stream currently includes `AddChat`, `AddChatRelationships`,
`AddChatAttachmentStaging`, and `AddStaffDirectory`. Apply these reviewed migrations through EF tooling
or a migration bundle; the host does not auto-migrate on startup.
