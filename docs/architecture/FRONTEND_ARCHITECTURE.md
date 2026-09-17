---
title: "Frontend Architecture"
version: "1.0"
status: "Authoritative implementation baseline"
scope: "A Square public website and public API only"
source: "A_Square_Public_Website_Full_System_Design_v1.0.docx"
---

# Frontend Architecture

Next.js routes, rendering strategy, frontend structure, form states, accessibility, SEO, media, and acceptance criteria.

> **Scope:** Public website and public ASP.NET Core API only. The private operations portal, employee authentication, RBAC, reviewer tools, and internal status history are excluded.

## 5. Frontend Design & Implementation

```mermaid
flowchart TB
    R["Next.js App Router"] --> S["Server UI"]
    R --> C["Client UI"]
    R --> D["Design system"]
    S -->|Published GET requests| A["Typed API client"]
    C --> F["Form controller"]
    F -->|Validated POST requests| A
    D --> S
    D --> C
    R --> M["Media and SEO"]
```

Server Components are the default. Client Components are introduced only for forms, filters, progressive disclosure, and live status announcements. Backend rules remain authoritative.

### 5.1 Rendering and data-fetch strategy

- Use Server Components by default for Home, Departments, department detail, Careers, Contact, and legal routes (**D-20** approved IA). Former `/about`, `/services`, and live `/portfolio` routes are not recreated. Initial `/privacy` and `/terms-and-conditions` are static frontend content; `/policies-and-terms` redirects to `/privacy`. Contact must not render location; LinkedIn remains deferred.

- Use Client Components only for filters, form fields, résumé selection, progressive disclosure, and live status announcements.

- Fetch published business content through the public API with Server Component `cache: "no-store"` and **no** `next.revalidate` (**D-20**, **WP14E**). Do not use Next ISR for authoritative business content. Authoritative fetches live in `src/shared/lib/api` (server-only `PUBLIC_API_BASE_URL`; local default `http://localhost:5080` is development/test only and production fails closed without configuration). Do not duplicate business copy in frontend source files after cutover. Google site verification remains deployment configuration (**OPS**), not API content.

- Use route-level loading and error boundaries. A hidden/unpublished API resource maps to an intentional 404 or empty state. Branded not-found remains deferred until separately implemented. There is no career detail route under **D-20**.

- API/CDN responses use normative `Cache-Control: public, max-age=0, s-maxage=<endpoint TTL>, must-revalidate` (**D-20**). CDN must honor origin headers. After `s-maxage` expiry, origin failure must not return stale content — render the approved unavailable/error state. No `stale-while-revalidate` or `stale-if-error` in initial WP14. No hardcoded business-content fallback after cutover. Submission endpoints are never cached.

Authoritative route map and integration rules: [`docs/redesigned-content-source-of-truth/`](../redesigned-content-source-of-truth/README.md) (**D-20**).

### 5.2 Suggested frontend structure

| **Area**                 | **Contents**                                                                                                                               |
| ------------------------ | ------------------------------------------------------------------------------------------------------------------------------------------ |
| app/                     | Route groups, layouts, pages, loading/error/not-found, sitemap, robots, metadata                                                           |
| features/company         | Home compositions and company/contact view models                                                                                          |
| features/departments     | Department cards, detail composition, services, contextual CTA                                                                             |
| features/portfolio       | **Deferred** — no Portfolio UI in initial WP14 (**D-20**); backend catalog may exist with zero rows                                        |
| features/careers         | Opportunity **list** and empty state; opportunity-bound apply only; **no** detail route (**D-20**)                                         |
| features/service-request | Start-project form, selection logic, confirmation state                                                                                    |
| components/ui            | Accessible buttons, links, fields, alerts, cards, dialogs, skeletons                                                                       |
| lib/api                  | **WP14E implemented** at `src/shared/lib/api` and `src/shared/lib/content`: typed request functions, DTO guards, DTO-to-view-model mapping |
| lib/validation           | Client-side usability schemas that mirror—but never replace—backend rules                                                                  |
| styles/                  | Design tokens, responsive layout rules, typography, focus and motion preferences                                                           |

### 5.3 Form-state model

| **State**         | **UI behavior**                                        | **Data rule**                                             |
| ----------------- | ------------------------------------------------------ | --------------------------------------------------------- |
| Editing           | Labels, hints, required markers, preserved safe values | No PII written to browser storage by default              |
| Client validating | Focus first invalid field and summarize errors         | Convenience only; server validation remains authoritative |
| Submitting        | Disable duplicate action; announce progress            | Reuse one idempotency key for retries                     |
| Success           | Replace form with reference, timestamp, and next step  | Clear PII and rotate the key for any new attempt          |
| Recoverable error | Keep safe values and present retry guidance            | Reuse the key only for the same canonical payload/file    |
| Conflict/stale    | Explain that selection/opportunity changed             | Refresh server data before a new attempt                  |

### 5.4 Accessibility, SEO, and media

- Target WCAG 2.2 Level AA: semantic landmarks, logical headings, keyboard access, visible focus, sufficient contrast, reduced-motion support, and accessible form errors/status messages.

- Generate unique titles, descriptions, canonical URLs, Open Graph data, sitemap entries, and production robots directives.

- Use optimized responsive images and explicit dimensions to reduce layout shift. When Portfolio UI is separately approved, every informative portfolio image will require meaningful alt text; Portfolio media/alt text is **not** an initial WP14 production gate (**D-20**).

- Do not render arbitrary stored HTML. Use structured fields or an allowlisted sanitized content format.

- External links use safe rel attributes when opened in a new tab; visitor-supplied URLs are displayed as links but are never fetched by the server.

### 5.5 Frontend acceptance criteria

- All approved routes work at mobile, tablet, laptop, and desktop widths without horizontal content loss.

- Every page has a clear route to Start a Project; Careers never presents a general-application option (**D-20**: `/careers/apply` must not be publicly usable; empty catalog when no open opportunities).

- Keyboard-only completion works for both forms, including résumé selection and error recovery.

- No private API address, operations link, storage key, internal ID, or secret appears in the client bundle or rendered HTML.

- Automated accessibility checks are supplemented by manual keyboard, screen-reader, zoom, and contrast review.
