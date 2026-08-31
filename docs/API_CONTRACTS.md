# Internal API Contracts

## Boundary and base path

These routes belong to the separate Internal API Host. Within that Host, use `/api/v1/...`. Do not add them to the Public Host or expose them under the public website origin.

Existing public routes in [SOURCE_BASELINE.md](SOURCE_BASELINE.md) remain unchanged.

## Common protocol rules

All endpoint implementations must satisfy the overposting, resource-authorization, injection, replay, caching, error, and resource-bound rules in [SECURE_CODING.md](SECURE_CODING.md).

- JSON uses the existing ASP.NET Core camelCase convention.
- All internal JSON, errors, and file responses set `Cache-Control: no-store`.
- Errors use RFC 9457-style Problem Details with stable `errorCode` and `traceId` extensions.
- Validation errors return `400`; unauthenticated `401`; authenticated but unauthorized `403`; hidden cross-scope resources may return `404`; stale versions return `409`; rate limiting returns `429`; dependency/readiness failures return `503`.
- List endpoints use `page` (default 1) and `pageSize` (default 25, maximum 100) unless a later decision standardizes cursor pagination before implementation.
- Sort/filter values use exact allowlists. Duplicate query parameters and whitespace-padded values are rejected.
- Mutable commands include `expectedVersion` where documented.
- Retriable commands include UUIDv4 `operationId` or `clientMessageId`.
- Server derives actor identity, role/capability, Department scope, timestamps, and audit fields. Clients cannot submit them.

## Content management

| Method and route | Capability | Behavior |
| --- | --- | --- |
| `GET /api/v1/content/site` | `Content.ReadInternal` | Stable root, active draft, published revision, row version |
| `GET /api/v1/content/site/history` | `Content.ReadInternal` | Paginated revision/publication metadata |
| `POST /api/v1/content/site/drafts` | `Content.Manage` | Insert immutable draft and move active pointer |
| `POST /api/v1/content/site/restores` | `Content.Manage` | Copy a historical revision into a new immutable draft |
| `POST /api/v1/content/site/publish` | `Content.Manage` | Publish selected draft with expected version |
| `POST /api/v1/content/site/unpublish` | `Content.Manage` | Clear published pointer pair |
| `GET /api/v1/content/departments/{id}` | `Content.ReadInternal` | Department root/draft/published detail |
| `POST /api/v1/content/departments/{id}/drafts` | `Content.Manage` | Save new typed Department draft |
| `POST /api/v1/content/departments/{id}/restores` | `Content.Manage` | Copy owned history into a new Department draft |
| `POST /api/v1/content/departments/{id}/publish` | `Content.Manage` | Publish Department draft |
| `POST /api/v1/content/departments/{id}/unpublish` | `Content.Manage` | Clear the Department published pointer pair |
| `GET /api/v1/content/catalogs/{catalogType}` | `Content.ReadInternal` | Current draft/published catalog |
| `POST /api/v1/content/catalogs/{catalogType}/drafts` | `Content.Manage` | Save reordered immutable catalog draft |
| `POST /api/v1/content/catalogs/{catalogType}/publish` | `Content.Manage` | Publish selected catalog draft |

`catalogType` is the exact allowlist `departments` or `contacts`, backed by typed
handlers; never route arbitrary table/entity names. Their approved published
orders remain IT → Marketing → Events and Email → Instagram. Saving a draft does
not expose it publicly; publish revalidates the locked order.

Draft command shape:

```json
{
  "expectedVersion": 3,
  "content": {}
}
```

Publish command shape:

```json
{
  "revisionId": "00000000-0000-0000-0000-000000000000",
  "expectedVersion": 4
}
```

Typed `content` payloads must be documented in OpenAPI from concrete DTOs. Do not use `JsonDocument`, dictionary payloads, or a generic CMS command.

Content mutations also require the provider-neutral audit-readiness adapter. The
default production registration is unavailable and returns `503`; the
authentication/infrastructure owner must provide the reviewed Entra audit
ingestion integration before production writes can succeed.

## Career opportunity management

| Method and route | Capability | Behavior |
| --- | --- | --- |
| `GET /api/v1/career-opportunities` | `CareerOpportunity.Manage` | Internal paginated list including all statuses |
| `POST /api/v1/career-opportunities` | `CareerOpportunity.Manage` | Create Draft; returns `201` |
| `GET /api/v1/career-opportunities/{id}` | `CareerOpportunity.Manage` | Internal detail and row version |
| `PUT /api/v1/career-opportunities/{id}` | `CareerOpportunity.Manage` | Replace editable fields with expected version |
| `POST /api/v1/career-opportunities/{id}/open` | `CareerOpportunity.Manage` | Validate and publish/open |
| `POST /api/v1/career-opportunities/{id}/close` | `CareerOpportunity.Manage` | Close Open opportunity |
| `POST /api/v1/career-opportunities/{id}/archive` | `CareerOpportunity.Manage` | Archive non-Open opportunity |

No internal physical DELETE route.

## Service management

| Method and route | Capability | Behavior |
| --- | --- | --- |
| `GET /api/v1/services` | `Service.Manage` | Internal list by Department/status |
| `POST /api/v1/services` | `Service.Manage` | Create stable Service root and first draft |
| `GET /api/v1/services/{id}` | `Service.Manage` | Root/draft/published detail and row version |
| `POST /api/v1/services/{id}/drafts` | `Service.Manage` | Insert new immutable Service draft |
| `POST /api/v1/services/{id}/publish` | `Service.Manage` | Publish selected draft |
| `POST /api/v1/services/{id}/unpublish` | `Service.Manage` | Unpublish while preserving history |
| `POST /api/v1/services/{id}/archive` | `Service.Manage` | Archive root |

Service order is changed through the typed Service catalog endpoints, not by a standalone mutable `displayOrder` update.

## Career application inbox

| Method and route | Capability | Behavior |
| --- | --- | --- |
| `GET /api/v1/career-applications` | `CareerApplication.Read` + Department scope | Page/filter Clean applications |
| `GET /api/v1/career-applications/{id}` | Same | Normalized detail, history, Clean CV metadata |
| `GET /api/v1/career-applications/{id}/cv` | Same + download authority | Audited mediated Clean CV stream |
| `POST /api/v1/career-applications/{id}/transitions` | D-18 transition capability | Atomic status/history transition |

Transition shape:

```json
{
  "toStatus": "UnderReview",
  "reasonCode": null,
  "reasonNote": null,
  "expectedVersion": 0,
  "operationId": "00000000-0000-4000-8000-000000000000"
}
```

## Service request inbox

| Method and route | Capability | Behavior |
| --- | --- | --- |
| `GET /api/v1/service-requests` | `ServiceRequest.Read` + Department scope | Page/filter Clean requests |
| `GET /api/v1/service-requests/{id}` | Same | Normalized detail, history, attachment metadata |
| `GET /api/v1/service-requests/{id}/attachments/{attachmentId}` | Same + download authority | Audited mediated Clean stream |
| `POST /api/v1/service-requests/{id}/transitions` | D-18 transition capability | Atomic status/history transition |

## Chat REST API

| Method and route | Capability | Behavior |
| --- | --- | --- |
| `GET /api/v1/chat/conversations` | `Chat.Use` | Member conversations with last message/unread count |
| `POST /api/v1/chat/direct-conversations` | `Chat.Use` | Get-or-create direct conversation with one active user |
| `GET /api/v1/chat/conversations/{id}/messages` | `Chat.Use` + member | History before optional sequence, bounded page size |
| `POST /api/v1/chat/conversations/{id}/messages` | `Chat.Use` + member | Persist text message idempotently |
| `PUT /api/v1/chat/conversations/{id}/messages/{messageId}` | `Chat.Use` + author | Edit within allowed window/version |
| `DELETE /api/v1/chat/conversations/{id}/messages/{messageId}` | `Chat.Use` + author | Soft-delete within allowed window/version |
| `PUT /api/v1/chat/conversations/{id}/read` | `Chat.Use` + member | Move last-read sequence forward |

Send shape:

```json
{
  "clientMessageId": "00000000-0000-4000-8000-000000000000",
  "body": "Message text"
}
```

History uses keyset pagination:

```text
GET .../messages?beforeSequence=12345&limit=50
```

Default `limit` is 50; maximum 100. Results are returned oldest-to-newest within the selected page so clients can render directly.

## SignalR

- Hub path: `/hubs/chat`
- The authenticated connection joins only authorized conversation groups.
- Server-to-client events are typed and versioned. Initial event names are listed in [CHAT.md](CHAT.md).
- Event payloads use persisted IDs/sequences/timestamps and never carry credentials, raw claims, or storage data.

## File response headers

Mediated downloads use:

```text
Cache-Control: no-store
X-Content-Type-Options: nosniff
Content-Disposition: attachment; filename="sanitized-name.ext"
```

The server sets content type from validated stored metadata. It does not reflect an arbitrary request or original upload header.
