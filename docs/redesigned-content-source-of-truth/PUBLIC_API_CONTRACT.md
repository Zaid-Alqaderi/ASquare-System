# Public API contract (D-20)

Typed **read-only** public contracts under `/api/v1`. Extends [`API_CONTRACT.md`](../architecture/API_CONTRACT.md). **WP14E implemented** the public-read projection and cache headers below. Mutations remain internal-only.

## General rules

- Read-only; mutations internal-only
- Published revision payloads only
- No editor/audit/revision/pointer fields
- Home block kinds: `Mission`, `Ecosystem`, `GivingBack`, `CallToAction` only
- Mission authority: Mission Home block (not legacy `mission` column)
- Department list order: published department catalog (IT → Marketing → Events)

## Cache enforcement (normative — initial WP14)

### Next.js Server Components

For authoritative business content fetches:

- `cache: "no-store"`
- **no** `next.revalidate`
- **no** ISR

### Public API / CDN response headers

Normative success headers (not suggestions):

| Endpoint                                  | `Cache-Control`                                    |
| ----------------------------------------- | -------------------------------------------------- |
| `GET /api/v1/site`                        | `public, max-age=0, s-maxage=60, must-revalidate`  |
| `GET /api/v1/departments`                 | `public, max-age=0, s-maxage=300, must-revalidate` |
| `GET /api/v1/departments/{slug}`          | `public, max-age=0, s-maxage=300, must-revalidate` |
| `GET /api/v1/services`                    | `public, max-age=0, s-maxage=300, must-revalidate` |
| `GET /api/v1/career-opportunities`        | `public, max-age=0, s-maxage=30, must-revalidate`  |
| `GET /api/v1/career-opportunities/{slug}` | `public, max-age=0, s-maxage=30, must-revalidate`  |
| Contact channels (embedded in site)       | Inherit site; order from published contact catalog |

Rules:

- **No** `stale-while-revalidate`
- **No** `stale-if-error` in initial WP14
- CDN configuration **must** honor origin cache headers
- After `s-maxage` expiry, cache must revalidate / contact origin
- Origin failure after expiry **must not** return stale content
- Next renders the approved unavailable/error state
- Responses with `Age` beyond the endpoint TTL are rejected / not served
- Cache directives and CDN policy are deployment/readiness tested
- A later bounded `stale-if-error` policy requires a **separate** decision

Error responses: `Cache-Control: no-store`

## Department DTOs

### List item

```json
{
  "publicRouteKey": "it",
  "slug": "it-solutions",
  "name": "...",
  "summary": "...",
  "displayOrder": 0
}
```

Required fields as shown. No stats. Order from department catalog.

### Detail

```json
{
  "publicRouteKey": "it",
  "slug": "it-solutions",
  "name": "...",
  "summary": "...",
  "description": "...",
  "tagline": "...",
  "shortDescription": null,
  "listingTitle": null,
  "listingBody": null,
  "leadershipParagraph": "We lead through clear strategy, open collaboration, and technology-driven quality—helping every team member turn ambitious ideas into dependable outcomes.",
  "displayOrder": 0,
  "features": [{ "title": "...", "description": null, "displayOrder": 0 }],
  "services": [
    {
      "slug": "...",
      "title": "...",
      "description": "...",
      "displayOrder": 0
    }
  ]
}
```

`features` and `leadershipParagraph` are PostgreSQL-managed. Service order from published service catalog for that department.

**Owner clarification (2026-08-28):** Each feature `description` is `string | null`. The redesigned baseline has no approved feature descriptions, so the value is `null`. Clients must not synthesize a description from `title`. A missing description must not suppress an otherwise valid feature.

## Site DTO

```json
{
  "name": "A Square",
  "tagline": "...",
  "definition": "...",
  "story": "...",
  "vision": "...",
  "homeHeroHeadline": "...",
  "homeHeroBody": "...",
  "values": [{ "title": "...", "description": "...", "displayOrder": 0 }],
  "homeBlocks": [
    {
      "kind": "Mission",
      "title": "...",
      "description": "...",
      "displayOrder": 0
    },
    {
      "kind": "Ecosystem",
      "title": "...",
      "description": "...",
      "displayOrder": 1
    },
    {
      "kind": "GivingBack",
      "title": "...",
      "description": "...",
      "displayOrder": 2
    },
    {
      "kind": "CallToAction",
      "title": "Ready to Build With A Square?",
      "description": "Collaborate with A Square student teams for software engineering, growth marketing, or event planning.",
      "displayOrder": 3
    }
  ],
  "contactChannels": [
    {
      "channelType": "email",
      "label": "Email",
      "value": "contact@a-square.org",
      "url": "mailto:contact@a-square.org",
      "displayOrder": 0
    },
    {
      "channelType": "social",
      "label": "Instagram",
      "value": "asquare.jo",
      "url": "https://www.instagram.com/asquare.jo/",
      "displayOrder": 1
    }
  ]
}
```

No top-level competing `mission` field. Never expose location, LinkedIn, or superseded emails.

## Careers

Empty list is HTTP 200. Frontend removes placeholders at integration. No general-application endpoint. No frontend career detail route under D-20.

Implemented endpoint `GET /api/v1/career-opportunities/{slug}` remains authoritative for public-read detail (published/open filtering and existing not-found behavior). Normative cache for **both** list and detail:

`Cache-Control: public, max-age=0, s-maxage=30, must-revalidate`

Same no-store consumer / expiry / no-stale-after-failure rules as other D-20 reads.

## Unavailable backend

| Condition                     | Behavior                               |
| ----------------------------- | -------------------------------------- |
| Within `s-maxage`             | CDN may serve                          |
| After expiry + origin failure | Unavailable/error UI                   |
| After cutover                 | No hardcoded business-content fallback |

## Legal API

No initial WP14 legal API for privacy or terms. Static FE pages only.
