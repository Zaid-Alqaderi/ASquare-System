---
title: "Public API Contract"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API only"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# Public API Contract

Versioned public endpoints, payload conventions, idempotency, DTO rules, caching, and safe error contracts.

> **Scope:** Public website and public ASP.NET Core API. Internal review APIs are specified only in [`INTERNAL_SUBMISSION_SYSTEM.md`](INTERNAL_SUBMISSION_SYSTEM.md) and **D-18** and must not be added to the public Host. **WP13** implements submission POST acceptance backend contracts below with fail-closed production enablement. Phone and budgetRange are omitted at launch (**D-17**). `X-ASQ-Turnstile-Token` and Siteverify are required on both POSTs (**D-17**). Service is **optional** on service requests; department is required. **D-20** extended read contracts and **normative** cache headers (`max-age=0, s-maxage=<TTL>, must-revalidate`) are in [`docs/redesigned-content-source-of-truth/PUBLIC_API_CONTRACT.md`](../redesigned-content-source-of-truth/PUBLIC_API_CONTRACT.md). Initial WP14 does **not** add a legal API for privacy or terms.

## 9. Public API Contract

### 9.1 Conventions

| **Concern**     | **Rule**                                                                                                                                                                                                                                       |
| --------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Base path       | /api/v1; breaking changes require a new major path                                                                                                                                                                                             |
| Payload         | Current endpoints use UTF-8 camelCase JSON; target submission POSTs use multipart/form-data                                                                                                                                                    |
| Time            | UTC ISO 8601                                                                                                                                                                                                                                   |
| Public identity | Slugs for current public content, including per-department Service slugs (**D-14**)                                                                                                                                                            |
| Errors          | application/problem+json with errorCode, traceId, and field errors where applicable                                                                                                                                                            |
| Idempotency     | Required on target submission POSTs via `Idempotency-Key: <UUIDv4>`; server-owned fingerprint; absent on current reads                                                                                                                         |
| Bot defense     | Target submission POSTs require exactly one `X-ASQ-Turnstile-Token` header (max 2,048 characters); multipart field is not accepted (**D-17**)                                                                                                  |
| Pagination      | page default 1; pageSize default 12 and maximum 50; stable ordering                                                                                                                                                                            |
| Caching         | **D-20** published content GETs use `Cache-Control: public, max-age=0, s-maxage=<TTL>, must-revalidate` (site 60s, departments/services 300s, careers list and detail 30s). Errors, health, and POSTs use `no-store`. No ETag in initial WP14. |

### 9.2 Current implemented endpoint catalog

| **Verb** | **Route**                           | **Purpose**                                                | **Cache** |
| -------- | ----------------------------------- | ---------------------------------------------------------- | --------- |
| GET      | /api/v1/site                        | Published company profile and contact channels             | 60 s      |
| GET      | /api/v1/departments                 | Published department cards                                 | 5 min     |
| GET      | /api/v1/departments/{slug}          | Department detail and published services                   | 5 min     |
| GET      | /api/v1/services?department={slug}  | Published services; optional department filter             | 5 min     |
| GET      | /api/v1/portfolio                   | Published portfolio page; department/featured/page filters | 5 min     |
| GET      | /api/v1/career-opportunities        | Currently open/public opportunities                        | 30 s      |
| GET      | /api/v1/career-opportunities/{slug} | Open opportunity detail and skills                         | 30 s      |
| GET      | /health/live                        | Process liveness without dependency detail                 | None      |
| GET      | /health/ready                       | Dependency readiness; restrict at edge when possible       | None      |

There is no `GET /health` route.

### 9.2.0 Submission routes (WP13 backend implemented; production enablement fail-closed)

The following routes are implemented in **WP13** with fail-closed readiness. Production configuration switches remain **false** until **D-18** launch verification; callers receive `503 ASQ-DEPENDENCY-UNAVAILABLE` when a surface is not effectively enabled. Normative field/limit/lifecycle rules: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md).

| **Verb** | **Route**                                        | **Purpose**                                                                                 |
| -------- | ------------------------------------------------ | ------------------------------------------------------------------------------------------- |
| GET      | /api/v1/submission-settings                      | Safe public limits, enablement flags, privacy-policy version                                |
| POST     | /api/v1/service-requests                         | Create a department-scoped service request (optional service), attachments, and outbox jobs |
| POST     | /api/v1/career-opportunities/{slug}/applications | Opportunity-bound application + CV workflow                                                 |

The earlier deferred route `POST /api/v1/career-applications` is **retired** and must not be reintroduced as a contradictory public target.

Both POST routes require headers `Idempotency-Key: <UUIDv4>` and `X-ASQ-Turnstile-Token` (exactly one value, maximum 2,048 characters; header-only; not a multipart field), use `multipart/form-data`, and on durable acceptance return `201 Created` with only `referenceCode`, `submittedAt`, and a safe receipt message. No public `Location`/lookup URL. Retries use the same UUIDv4 `Idempotency-Key` and a fresh `X-ASQ-Turnstile-Token` value.

Processing order is a **common security prefix** plus **route-specific** work (**D-17** §2.1). Common prefix: method/media-type/boundary/`Idempotency-Key`/`X-ASQ-Turnstile-Token` syntax → rate/concurrency permits → Turnstile Siteverify (no multipart-body read, Blob, or database write before successful Siteverify). Career Application then: opportunity/idempotency reads (slug is in the URL; unavailable opportunities reject without reading the body) → bounded stream → inspect/fingerprint → Blob → transaction → `201`/replay. Service Request then: optional idempotency peek (replay cannot be decided until the fingerprint exists) → bounded stream in requester-controlled part order → normalize `departmentSlug` and optional `serviceSlug` → Department/optional-Service reads → reject stale/mismatch before Blob or writes → inspect/fingerprint → Blob only when files exist → transaction → `201`/replay. Service remains optional. Zero-attachment service requests never call Blob. Production enablement remains false; adapters do not mean providers are live.

Service requests require `departmentSlug`. `serviceSlug` is optional; when omitted or whitespace-only after normalization, the request is department-scoped and persists `ServiceId = NULL`. When supplied, the service must belong to the selected department. The composite PostgreSQL FK applies when `ServiceId` is present.

Scan-result processing, receipt/email delivery workers, internal inbox, and frontend integration remain deferred. Public submissions stay disabled in production configuration until **D-18** launch verification and non-waivable prerequisites in submission requirements §14 are met.

#### `GET /api/v1/submission-settings` response (**WP13** implemented; production enablement fail-closed)

- `privacyPolicyVersion` uses `privacy-YYYY-MM-DD-vN` (**D-15**). The string `"owner-approved-version"` below remains a **placeholder schema example**, not a production version.

```json
{
  "privacyPolicyVersion": "owner-approved-version",
  "careerApplications": {
    "enabled": false,
    "allowedCvExtensions": [".pdf", ".docx"],
    "maxCvBytes": 10000000,
    "exactlyOneCvRequired": true
  },
  "serviceRequests": {
    "enabled": false,
    "allowedAttachmentExtensions": [
      ".pdf",
      ".docx",
      ".pptx",
      ".xlsx",
      ".png",
      ".jpg",
      ".jpeg"
    ],
    "maxAttachmentCount": 5,
    "maxAttachmentBytes": 20000000,
    "maxTotalAttachmentBytes": 50000000
  }
}
```

Rules:

- `Cache-Control: no-store`; no client input
- Independent enablement flags; exact decimal-MB byte constants
- Phone and budget-range omitted from the launch settings DTO (**D-17**)
- Safe public extensions only; no scanner/email/storage/identity/internal URL/retention/rate-limit/infrastructure detail
- Valid configured system → `200`
- Missing/invalid mandatory production configuration fails closed (both disabled); where a valid settings representation cannot be produced → `503 ASQ-DEPENDENCY-UNAVAILABLE`
- Frontend treats settings failure as both features unavailable; frontend validation is advisory; POSTs remain authoritative

> **NO PUBLIC LOOKUP:** A reference code is a confirmation identifier, not authentication. The public API must not expose GET-by-reference, application status, file metadata, reviewer notes, or internal IDs.

### 9.2.1 Departments list response

#### Endpoint

`GET /api/v1/departments`

#### Successful response

HTTP `200 OK` with a JSON array. Every item contains exactly:

- `publicRouteKey`
- `slug`
- `name`
- `summary`
- `displayOrder`

No database IDs, description, publication flag, timestamps, service rows, or frontend presentation fields are returned.

**WP14E compatibility:** D-20 adds `publicRouteKey` and `displayOrder` to the list item. Existing slug/name/summary remain. Frontend route keys (`it`, `marketing`, `event-planning`) are not request aliases for this endpoint; lookup still uses canonical slugs.

#### Visibility, ordering, and caching

- Only published Departments that are members of the published department catalog are returned.
- The production seed contains exactly `it-solutions`, `event-coordination`, and `marketing`.
- Results are ordered by the published department catalog (`displayOrder`), then exact stored `slug`. Catalog order is IT → Marketing → Events.
- An empty published set returns `200 OK` with `[]`.
- Successful responses use `Cache-Control: public, max-age=0, s-maxage=300, must-revalidate`.
- Slugs are stored under the database-enforced canonical lowercase kebab-case constraint; public requests are not normalized.

### 9.2.2 Department detail response

Current-slice contract for department detail with embedded published services.

#### Endpoint

`GET /api/v1/departments/{slug}`

#### Successful response

HTTP `200 OK`

The following example is abbreviated and does not imply that a department returns only one service:

```json
{
  "publicRouteKey": "it",
  "slug": "it-solutions",
  "name": "IT Solutions",
  "summary": "Technology solutions that help organizations plan, build, and operate digital products.",
  "description": "IT Solutions delivers software, infrastructure, and digital product capabilities for A Square clients.",
  "tagline": "...",
  "shortDescription": null,
  "listingTitle": null,
  "listingBody": null,
  "leadershipParagraph": "We lead through clear strategy, open collaboration, and technology-driven quality—helping every team member turn ambitious ideas into dependable outcomes.",
  "displayOrder": 0,
  "features": [{ "title": "...", "description": null, "displayOrder": 0 }],
  "services": [
    {
      "slug": "web-and-mobile-development",
      "title": "Web & Mobile Development",
      "description": "High-performance web and mobile platforms engineered with Next.js, React, and TypeScript.",
      "displayOrder": 0
    }
  ]
}
```

#### Required response fields

Department detail:

- `publicRouteKey`
- `slug`
- `name`
- `summary`
- `description`
- `tagline`
- `shortDescription` (`string | null`)
- `listingTitle` (`string | null`)
- `listingBody` (`string | null`)
- `leadershipParagraph` (`string | null`)
- `displayOrder`
- `features`
- `services`

Each feature item:

- `title`
- `description` (`string | null`; do not synthesize from `title`)
- `displayOrder`

Each service item:

- `slug`
- `title`
- `description`
- `displayOrder`

#### Visibility and lookup rules

- Lookup uses the exact stored lowercase kebab-case department slug.
- The API does not support the old frontend aliases `it` or `event-planning`.
- Only a published department can be returned.
- Missing and unpublished departments are intentionally indistinguishable.
- Both return `404 application/problem+json` with:
  - `errorCode: ASQ-NOT-FOUND`
  - `traceId`
  - no sensitive detail
  - `Cache-Control: no-store`
- Only published services belonging to the published department are returned.
- A published department with no published services returns `200 OK` with `"services": []`.

#### Ordering

Embedded services are ordered by the published service catalog for that department (`displayOrder`), then `title`, then internal `id` as the final deterministic tie-breaker. Internal IDs are not returned; `displayOrder` is part of the D-20 public DTO.

#### Public-field restrictions

The response must not expose:

- Department or service database IDs
- `departmentId`
- `isPublished`
- `createdAt`
- `updatedAt`

Frontend presentation fields such as `iconName`, `color`, `accentBg`, and `stats` are not part of this contract and remain frontend concerns. **WP14E** implements the **D-20** department `features` and `leadershipParagraph` public DTO fields from [`docs/redesigned-content-source-of-truth/PUBLIC_API_CONTRACT.md`](../redesigned-content-source-of-truth/PUBLIC_API_CONTRACT.md). Feature `description` is `string | null` and must not be synthesized from `title`.

#### Caching

Successful responses use:

`Cache-Control: public, max-age=0, s-maxage=300, must-revalidate`

Error responses remain:

`Cache-Control: no-store`

#### Slice boundary

- This contract locks the department-detail slice with embedded published services.
- The standalone Services catalog is implemented at `GET /api/v1/services` with optional `department={slug}` filtering; see §9.2.3.
- No `/api/v1/departments/{slug}/services` endpoint is introduced.
- **Implemented (D-14):** embedded service items and the Services catalog expose a public `slug` field (per-department uniqueness).

### 9.2.3 Services list response

Current-slice contract for the standalone published Services catalog with optional department filter.

#### Endpoint

`GET /api/v1/services`

Optional query parameter:

`department={slug}`

No `/api/v1/departments/{slug}/services` endpoint is introduced.

#### Successful response

HTTP `200 OK`

The response body is a JSON array. The following example is abbreviated and does not imply that the catalog returns only one service:

```json
[
  {
    "slug": "web-and-mobile-development",
    "title": "Web & Mobile Development",
    "description": "High-performance web and mobile platforms engineered with Next.js, React, and TypeScript.",
    "departmentSlug": "it-solutions",
    "departmentName": "IT Solutions"
  }
]
```

#### Required response fields

Every item contains exactly:

- `slug`
- `title`
- `description`
- `departmentSlug`
- `departmentName`

#### Public-field restrictions

The response must not expose:

- Service or department database IDs
- `departmentId`
- `isPublished`
- `displayOrder`
- `createdAt`
- `updatedAt`

Frontend presentation fields such as `iconName`, `color`, `accentBg`, and `stats` are not part of this contract and remain frontend concerns. **D-20** promotes department `features` and `leadershipParagraph` (and related typed Home/contact fields) to PostgreSQL-managed public DTO fields as designed in [`docs/redesigned-content-source-of-truth/PUBLIC_API_CONTRACT.md`](../redesigned-content-source-of-truth/PUBLIC_API_CONTRACT.md); until that integration ships, the implemented DTOs above remain the live contract.

#### Visibility

- A service is returned only when both the service and its parent department are published.
- An omitted `department` parameter returns all publicly visible services.
- One valid published canonical department slug returns only that department’s published services.
- A valid published department with no published services returns `200 OK` with `[]`.

#### Filter semantics

- The request accepts zero or one `department` query value.
- Slug matching uses the exact stored lowercase kebab-case value.
- No trimming, lowercasing, normalization, or legacy aliases are applied.
- The old frontend aliases `it` and `event-planning` are invalid.
- `IT-SOLUTIONS` is invalid.
- Unknown and unpublished departments are intentionally indistinguishable.
- Unknown, unpublished, alias, and case-variant filters return `404 application/problem+json` with:
  - `errorCode: ASQ-NOT-FOUND`
  - non-empty `traceId`
  - no sensitive detail
  - `Cache-Control: no-store`

#### Malformed filter behavior

- `department=` is invalid.
- A whitespace-only `department` value is invalid.
- Repeated `department` parameters are invalid, even if their values are identical.
- These return `400 application/problem+json` with:
  - `errorCode: ASQ-VALIDATION`
  - non-empty `traceId`
  - a field error associated with `department`
  - no sensitive detail or echo of the rejected value
  - `Cache-Control: no-store`

#### Ordering

For both filtered and unfiltered responses, services are ordered by:

1. Parent department `display_order`
2. Parent department `slug`
3. Service `display_order`
4. Service `title`
5. Internal service `id` as the final deterministic tie-breaker

Department ordering fields and internal service IDs are not returned in the public response.

For a single-department filter, the first two keys are constant for every returned item, so the effective order is service `display_order`, then `title`, then internal `id`.

#### Caching

Successful responses, including an empty array, use:

`Cache-Control: public, max-age=0, s-maxage=300, must-revalidate`

All error responses use:

`Cache-Control: no-store`

#### Pagination and slice boundary

- This controlled Services catalog is returned as one unpaginated array.
- The endpoint is owned by the existing Departments module.
- Department Detail continues embedding its own published services.
- No nested Services route is introduced.
- **WP14E** wired Departments/Services into the public frontend from these APIs.
- **Implemented (D-14):** each Services catalog item exposes a public `slug` field with uniqueness scoped per Department.

### 9.2.4 Site profile response

Current-slice contract for the published company profile with embedded values and contact channels.

#### Endpoint

`GET /api/v1/site`

Purpose:

- Returns the single published company profile.
- Embeds ordered public values.
- Embeds ordered published contact channels.
- Owned by the `CompanyContent` module.
- Unpaginated.

#### Successful response

HTTP `200 OK`

The following example is abbreviated and does not imply that the company returns only one value:

```json
{
  "name": "A Square",
  "tagline": "Bridging the Gap Between Academic Learning & Real-World Impact",
  "definition": "A Square is a student-driven startup founded at Jordan University of Science and Technology (JUST), bringing together students from technology, business, engineering, design, architecture, and media to build real-world client solutions.",
  "story": "A Square was created to provide students and recent graduates with an environment where they can apply their knowledge, collaborate across different disciplines, and gain practical experience by working on real projects that create measurable value.",
  "vision": "To bridge the gap between academic education and the professional world by empowering students to gain real-world experience, develop practical skills, and build successful careers while creating meaningful solutions for businesses and communities.",
  "homeHeroHeadline": "...",
  "homeHeroBody": "...",
  "values": [
    {
      "title": "Collaboration",
      "description": "We believe the best ideas are built together through teamwork and shared knowledge.",
      "displayOrder": 0
    }
  ],
  "homeBlocks": [
    {
      "kind": "Mission",
      "title": "...",
      "description": "...",
      "displayOrder": 0
    }
  ],
  "contactChannels": [
    {
      "channelType": "email",
      "label": "Email",
      "value": "contact@a-square.org",
      "url": "mailto:contact@a-square.org",
      "displayOrder": 0
    }
  ]
}
```

#### Required top-level response fields

Every successful response contains exactly:

- `name`
- `tagline`
- `definition`
- `story`
- `vision`
- `homeHeroHeadline`
- `homeHeroBody`
- `values`
- `homeBlocks`
- `contactChannels`

Nullability:

- `name`, `tagline`, `definition`, and `story` are non-null strings.
- `vision`, `homeHeroHeadline`, and `homeHeroBody` are always present and may be a string or `null`.
- `values`, `homeBlocks`, and `contactChannels` are always arrays.
- There is no competing top-level `mission` field; Mission copy is the Mission Home block.

**WP14E compatibility:** D-20 replaces the previous top-level `mission` field with typed `homeBlocks`. Clients must not treat `mission` as required.

A null or absent stored `values_json` is projected publicly as:

```json
"values": []
```

#### Value item shape

Every value item contains exactly:

- `title`
- `description`
- `displayOrder`

`title` and `description` are non-null strings.

Value ordering follows published revision `displayOrder`.

Value items must not expose presentation properties such as icons, colors, gradients, or animation configuration.

#### Contact-channel item shape

When contact channels exist, each item contains exactly:

- `channelType`
- `label`
- `value`
- `url`
- `displayOrder`

Rules:

- `channelType`, `label`, and `value` are non-null strings.
- `url` is always present and may be a string or `null`.
- Public output includes only the published contact-catalog members. The redesigned baseline publishes Email and Instagram; unsupported kinds are omitted.

#### Visibility and not-found behavior

- Only a published company profile can be returned.
- Only published contact channels belonging to that profile are returned.
- Missing and unpublished profiles are intentionally indistinguishable.
- Both return `404 application/problem+json` with:
  - `errorCode: ASQ-NOT-FOUND`
  - non-empty `traceId`
  - no sensitive detail
  - `Cache-Control: no-store`
- A published profile with no published contact channels returns `200 OK` with `"contactChannels": []`.
- Empty contact channels do not make the profile unavailable.

#### Singleton invariant

- The persistence model permits at most one published company profile.
- Draft or unpublished profiles may exist.
- The query expects zero or one published profile.

This persistence mechanism is not exposed in the public response.

#### Contact ordering

**WP14E:** public contact order is owned solely by the published **contact catalog** (`contact_catalog_entries.display_order`). GET `/api/v1/site` projects that catalog. See [`DATA_MODEL_PROPOSAL.md`](../redesigned-content-source-of-truth/DATA_MODEL_PROPOSAL.md).

Internal IDs are not returned. `displayOrder` is part of the D-20 public DTO.

#### Public-field restrictions

The response must not expose:

- Company-profile or contact-channel database IDs
- `companyProfileId`
- `isPublished`
- `createdAt`
- `updatedAt`
- Raw `valuesJson`
- Internal singleton, publication-event, or baseline-marker information
- Publication actors, Entra identity, or audit records

Frontend presentation fields remain frontend concerns unless a future approved data-model decision changes ownership.

#### Caching

Successful responses use:

`Cache-Control: public, max-age=0, s-maxage=60, must-revalidate`

All error responses use:

`Cache-Control: no-store`

#### Current seed boundary

- Canonical production brand is `A Square`.
- **WP14D Migration B** publishes the approved profile, values, Home blocks, and Email + Instagram contact channels.
- The ten-percent net-profit Community commitment is approved content.
- No placeholder, location, LinkedIn, or unverified contact channel is published.
- Existing frontend presentation chrome remains outside this backend contract.

#### Slice boundary

- This slice implements Company Content persistence and `GET /api/v1/site`.
- **WP14E** projects published revisions/catalogs and integrates the public frontend.
- Careers published reads are specified in §9.2.5.
- CORS remains deferred.
- No public Company Content mutation endpoints are introduced.

### 9.2.5 Portfolio list response

Current-slice contract for the paged published Portfolio catalog.

#### Endpoint

`GET /api/v1/portfolio`

Optional query parameters:

- `department={slug}`
- `featured={true|false}`
- `page` (default `1`)
- `pageSize` (default `12`, maximum `50`)

No Portfolio detail route and no Portfolio item slug are introduced.

#### Successful response

HTTP `200 OK`

```json
{
  "items": [
    {
      "title": "Example Portfolio Item",
      "summary": "Card summary for the published portfolio item.",
      "details": "Approved case or project detail for the published portfolio item.",
      "externalUrl": "https://example.com/case",
      "completedOn": "2026-01-15",
      "isFeatured": true,
      "departmentSlug": "it-solutions",
      "departmentName": "IT Solutions"
    }
  ],
  "page": 1,
  "pageSize": 12,
  "totalCount": 1,
  "totalPages": 1
}
```

The example does not imply that production currently seeds any Portfolio items. The initial production seed contains zero Portfolio items and zero Portfolio media rows.

#### Required response fields

Paged response:

- `items`
- `page`
- `pageSize`
- `totalCount`
- `totalPages`

Each item contains exactly:

- `title`
- `summary`
- `details`
- `externalUrl` (nullable)
- `completedOn` (nullable date `YYYY-MM-DD`)
- `isFeatured`
- `departmentSlug`
- `departmentName`

#### Nullability

- `externalUrl` may be `null` when no approved HTTPS link is stored.
- `completedOn` may be `null` when no completion date is stored.
- `title`, `summary`, `details`, `departmentSlug`, and `departmentName` are always non-null strings for returned items.
- `isFeatured` is always a boolean.
- `items` is always an array (possibly empty).
- `page`, `pageSize`, `totalCount`, and `totalPages` are always non-negative integers.
- When `totalCount` is `0`, `totalPages` is `0`.

#### Public-field restrictions

The response must not expose:

- Portfolio item or department database IDs
- `departmentId`
- `isPublished`
- `displayOrder`
- `createdAt`
- `updatedAt`
- Client names
- Technologies, tags, metrics, or internal status values
- Raw `portfolio_media` rows, storage keys, media types, or generated media URLs
- Frontend presentation fields

#### Visibility

- A Portfolio item is returned only when both the item and its owning department are published.
- Unpublished items and items owned by unpublished departments are invisible.
- Valid filters with no matching published items return `200 OK` with `"items": []` and correct paging metadata.
- A requested page beyond available results returns `200 OK` with an empty `items` array while preserving `page`, `pageSize`, `totalCount`, and `totalPages`.

#### Filter semantics

- The request accepts zero or one `department` query value.
- Department slug matching uses the exact stored lowercase kebab-case value.
- No trimming, lowercasing, normalization, or legacy aliases are applied.
- The old frontend aliases `it` and `event-planning` are invalid.
- `IT-SOLUTIONS` is invalid.
- Unknown and unpublished departments are intentionally indistinguishable.
- Unknown, unpublished, alias, and case-variant department filters return `404 application/problem+json` with:
  - `errorCode: ASQ-NOT-FOUND`
  - non-empty `traceId`
  - no sensitive detail
  - `Cache-Control: no-store`
- The request accepts zero or one `featured` query value.
- Only the exact lowercase literals `true` and `false` are accepted.
- `featured=true` returns only featured published items.
- `featured=false` returns only non-featured published items.
- Omitted `featured` returns both featured and non-featured published items.
- Case variants such as `True` or `FALSE`, and alternate forms such as `1` / `0`, are invalid.

#### Pagination semantics

- Omitted `page` defaults to `1`.
- Omitted `pageSize` defaults to `12`.
- `page` and `pageSize` must be positive integers.
- `pageSize` may not exceed `50`.
- `totalCount` is calculated before `Skip`/`Take`.
- `totalPages` is `0` when `totalCount` is `0`; otherwise it is the ceiling of `totalCount / pageSize`.

#### Malformed filter behavior

The following return `400 application/problem+json` with `errorCode: ASQ-VALIDATION`, non-empty `traceId`, field errors, no sensitive detail, and `Cache-Control: no-store`:

- Empty, whitespace-only, or repeated `department` values
- Empty, whitespace-only, repeated, or non-boolean `featured` values
- Empty, whitespace-only, repeated, non-integer, non-positive, or out-of-range `page` / `pageSize` values
- `pageSize` greater than `50`

#### Ordering

Published Portfolio items are ordered by:

1. Portfolio item `display_order`
2. Parent department `display_order`
3. Parent department `slug`
4. Portfolio item `title`
5. Internal Portfolio item `id` as the final deterministic tie-breaker

Ordering fields and internal IDs are not returned in the public response.

#### Caching

Successful responses, including empty pages, use:

`Cache-Control: public, max-age=300`

All error responses use:

`Cache-Control: no-store`

#### Current seed boundary

- The initial production seed contains zero `portfolio_items` rows.
- The initial production seed contains zero `portfolio_media` rows.
- Frontend mock projects are not production seed data.
- Approved Portfolio content may be introduced later through a separately reviewed data update.

#### Slice boundary

- This slice implements Portfolio persistence (`portfolio_items`, `portfolio_media`) and `GET /api/v1/portfolio`.
- `portfolio_media` exists physically but is not exposed by the public DTO in this slice.
- Blob upload, signed URLs, and media URL generation remain deferred.
- No Portfolio detail route, item slug, mutation endpoint, admin surface, CORS, or frontend integration is introduced.

### 9.2.6 Careers public-read responses

Current-slice contract for publicly visible career opportunities.

#### Endpoints

`GET /api/v1/career-opportunities`

Optional query parameters:

- `department={slug}`
- `engagementType={internship|full-time|part-time|contract}`
- `page` (default `1`)
- `pageSize` (default `12`, maximum `50`)

`GET /api/v1/career-opportunities/{slug}`

No public Careers POST, PUT, PATCH, or DELETE routes are introduced on the Careers module. **WP13** implements `POST /api/v1/career-opportunities/{slug}/applications` under Submissions with fail-closed production enablement. There is no spontaneous/general application workflow.

#### Successful list response

HTTP `200 OK`

```json
{
  "items": [
    {
      "title": "Example Opportunity",
      "slug": "example-opportunity",
      "summary": "Card summary for the published opportunity.",
      "engagementType": "internship",
      "deadline": "2026-12-31T23:59:59+00:00",
      "departmentSlug": "it-solutions",
      "departmentName": "IT Solutions"
    }
  ],
  "page": 1,
  "pageSize": 12,
  "totalCount": 1,
  "totalPages": 1
}
```

The example does not imply that production currently seeds any opportunities. The initial production seed contains zero career opportunities and zero opportunity skills.

#### Successful detail response

HTTP `200 OK`

```json
{
  "title": "Example Opportunity",
  "slug": "example-opportunity",
  "summary": "Card summary for the published opportunity.",
  "description": "Full approved opportunity description.",
  "engagementType": "internship",
  "deadline": null,
  "departmentSlug": "it-solutions",
  "departmentName": "IT Solutions",
  "skills": ["C#", "PostgreSQL"]
}
```

#### Required list response fields

Paged response:

- `items`
- `page`
- `pageSize`
- `totalCount`
- `totalPages`

Each list item contains exactly:

- `title`
- `slug`
- `summary`
- `engagementType`
- `deadline` (nullable timestamptz, ISO-8601)
- `departmentSlug`
- `departmentName`

#### Required detail response fields

Exactly:

- `title`
- `slug`
- `summary`
- `description`
- `engagementType`
- `deadline` (nullable timestamptz, ISO-8601)
- `departmentSlug`
- `departmentName`
- `skills` (ordered string array; empty array when none)

#### Nullability

- `deadline` may be `null` when no deadline is stored.
- `skills` is always an array (possibly empty).
- All other returned string fields are non-null for visible opportunities.
- When list `totalCount` is `0`, `totalPages` is `0`.

#### Public-field restrictions

The response must not expose:

- Opportunity, department, or skill database IDs
- `status`
- `publishedAt`
- `displayOrder`
- `createdAt`
- `updatedAt`
- Application or applicant data
- Frontend presentation fields

#### Visibility

An opportunity is publicly visible only when all are true for one captured UTC instant:

- Internal `status` is `Open`
- `published_at` is non-null and `<=` the captured UTC instant
- `deadline` is null or `>=` the captured UTC instant
- Owning Department is published

Unknown slug, case-variant slug, Draft, Closed, Archived, future-published, expired, and unpublished-parent opportunities are intentionally indistinguishable through the detail endpoint and return `404 application/problem+json` with `errorCode: ASQ-NOT-FOUND`, non-empty `traceId`, no sensitive detail, and `Cache-Control: no-store`.

Valid filters with no matching visible opportunities return `200 OK` with `"items": []` and correct paging metadata. A requested page beyond available results returns `200 OK` with an empty `items` array while preserving `page`, `pageSize`, `totalCount`, and `totalPages`.

#### Filter semantics

- The request accepts zero or one `department` query value.
- Department slug matching uses the exact stored lowercase kebab-case value.
- No trimming, lowercasing, normalization, or legacy aliases are applied.
- Unknown, unpublished, alias, and case-variant department filters return `404 ASQ-NOT-FOUND` with `Cache-Control: no-store`.
- The request accepts zero or one `engagementType` query value.
- Only the exact lowercase allowlist values `internship`, `full-time`, `part-time`, and `contract` are accepted.
- Case variants and unknown engagement types return `400 ASQ-VALIDATION`.

#### Pagination semantics

- Omitted `page` defaults to `1`.
- Omitted `pageSize` defaults to `12`.
- `page` and `pageSize` must be positive ASCII-decimal integers (digits only).
- `pageSize` may not exceed `50`.
- `totalCount` is calculated before `Skip`/`Take`.
- Pagination arithmetic must not overflow.
- `totalPages` is `0` when `totalCount` is `0`; otherwise it is the ceiling of `totalCount / pageSize`.

#### Malformed filter behavior

The following return `400 application/problem+json` with `errorCode: ASQ-VALIDATION`, non-empty `traceId`, field errors, no sensitive detail, and `Cache-Control: no-store`:

- Empty, whitespace-only, or repeated `department` values
- Empty, whitespace-only, repeated, unknown, or case-variant `engagementType` values
- Empty, whitespace-only, repeated, non-integer, non-positive, signed, decimal, overflow, or out-of-range `page` / `pageSize` values
- `pageSize` greater than `50`

#### Ordering

Visible opportunities are ordered by:

1. Opportunity `display_order`
2. Parent department `display_order`
3. Parent department `slug`
4. Opportunity `title`
5. Internal opportunity `id` as the final deterministic tie-breaker

Skills are ordered by:

1. Skill `display_order`
2. Skill `skill_name`
3. Internal skill `id`

Ordering fields and internal IDs are not returned in the public response.

#### Caching

**WP14E:** successful list and detail responses, including empty pages, use `Cache-Control: public, max-age=0, s-maxage=30, must-revalidate` with no `stale-while-revalidate` / `stale-if-error`. See [`PUBLIC_API_CONTRACT.md`](../redesigned-content-source-of-truth/PUBLIC_API_CONTRACT.md). Published/open filtering and existing not-found behavior remain authoritative.

All validation and not-found responses use:

`Cache-Control: no-store`

#### Current seed boundary

- The initial production seed contains zero `career_opportunities` rows.
- The initial production seed contains zero `opportunity_skills` rows.
- Frontend mock Careers listings are not production seed data.
- Approved opportunity content may be introduced later through a separately reviewed data update.

#### Slice boundary

- This slice implements Careers persistence (`career_opportunities`, `opportunity_skills`) and the two GET routes above.
- Career Application public POST, CV metadata persistence, private Blob quarantine intake, consent capture on the acceptance routes, and acceptance outbox rows are **implemented but disabled in WP13** (`GET /api/v1/submission-settings` and the Career/Service public POSTs; production switches remain false). Malware scanning, scan-result processing, general retention/DSR tooling, spontaneous/general applications, and frontend forms remain unimplemented (**D-12**, **D-15**, **D-16**).
- No Careers mutation endpoint, admin surface, CORS, or frontend integration is introduced by this public-read slice.

### 9.3 Submission DTO contract (**WP13** implemented; production enablement fail-closed)

Authoritative field lists, bounds, shared normalization (§3), idempotency, and lifecycle: [`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md). Summary only:

| **DTO**                | **Required fields**                                                                                                                                                                            | **Conditional/optional fields**                                                                                                   |
| ---------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------------------------------------------------------------------------------------------- |
| ServiceRequestInput    | `Idempotency-Key` header (UUIDv4); `X-ASQ-Turnstile-Token` header (exactly one value, max 2,048); requesterName; email; departmentSlug; requestTitle; detailedDescription; privacyConsent=true | organization; serviceSlug; preferredTimeline; attachments (≤5). Phone and budgetRange **omitted at launch** (**D-17**)            |
| CareerApplicationInput | `Idempotency-Key` header (UUIDv4); `X-ASQ-Turnstile-Token` header (exactly one value, max 2,048); opportunity slug from route; fullName; email; exactly one CV; privacyConsent=true            | coverNote. Phone **omitted at launch** (**D-17**)                                                                                 |
| SubmissionAccepted     | referenceCode (`ASQ-XXXX-XXXX-XXXX-XXXX`); submittedAt; safe receipt message                                                                                                                   | Never contains entity ID, Location/lookup URL, status history, checksum, storage key, private URL, scan details, or reviewer data |

Public forms identify Department/Service/Opportunity by slugs, never internal IDs. Service selection uses `departmentSlug` + optional `serviceSlug` (**D-14** per-department uniqueness).

Exact byte limits: CV `10000000`; attachment `20000000`; total attachments `50000000`. Shared scalar trim/blank-to-null/no-truncation rules apply to both submission types ([`SUBMISSION_REQUIREMENTS.md`](SUBMISSION_REQUIREMENTS.md) §3).

Do not include LinkedIn, portfolio URL, salary, address, date of birth, national ID, or photo fields.

### 9.4 Submission error-code catalog

**WP13 implemented routes** exercise the submission-specific codes below when acceptance is effectively enabled in non-production test configuration. Production enablement switches remain false; disabled routes return `503 ASQ-DEPENDENCY-UNAVAILABLE`. Blob scan-result processing, receipt/email workers, and internal portal surfaces remain deferred (**D-16**/**D-18**).

| **HTTP** | **errorCode**              | **Meaning**                                         |
| -------- | -------------------------- | --------------------------------------------------- |
| 400      | ASQ-VALIDATION             | Invalid fields, consent, or `X-ASQ-Turnstile-Token` |
| 404      | ASQ-NOT-FOUND              | Published resource absent/hidden                    |
| 409      | ASQ-SELECTION-STALE        | Service/department changed or mismatched            |
| 409      | ASQ-OPPORTUNITY-CLOSED     | Opportunity unavailable at server time              |
| 409      | ASQ-IDEMPOTENCY-CONFLICT   | Same key reused for different canonical content     |
| 413      | ASQ-FILE-TOO-LARGE         | Configured maximum exceeded                         |
| 415      | ASQ-FILE-TYPE              | Unsupported, mismatched, or unsafe file             |
| 429      | ASQ-RATE-LIMITED           | Retry-After supplied                                |
| 500      | ASQ-UNEXPECTED             | Generic error and trace ID only                     |
| 503      | ASQ-DEPENDENCY-UNAVAILABLE | Required dependency temporarily unavailable         |
