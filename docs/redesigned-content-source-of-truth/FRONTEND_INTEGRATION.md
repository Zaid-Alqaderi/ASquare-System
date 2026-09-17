# Frontend integration contract (D-20)

**WP14E implemented** the typed public-read fetch boundary, DTO mapping, Home/Department/Service/contact cutover, Careers empty-state cutover, and removal of runtime hardcoded business-content fallbacks. Service presentation icons resolve from canonical Service slugs; contact Instagram channels require structurally valid HTTPS Instagram URLs with no hardcoded handle allowlist. Production requires server-only `PUBLIC_API_BASE_URL`; localhost defaults are development/test only. Visual redesign remains forbidden. Content-management UI remains later.

Integrate the approved redesigned UI with public read APIs **without visual change**.

## Fetching and cache (normative)

| Rule                                         | Value                                        |
| -------------------------------------------- | -------------------------------------------- |
| Authoritative business fetches               | `cache: "no-store"`                          |
| `next.revalidate` / ISR                      | Forbidden for authoritative business content |
| After CDN `s-maxage` expiry + origin failure | Approved unavailable/error UI                |
| `Age` beyond endpoint TTL                    | Do not serve                                 |
| Hardcoded business fallback after cutover    | Forbidden                                    |

Endpoint TTLs match [`PUBLIC_API_CONTRACT.md`](PUBLIC_API_CONTRACT.md) (`s-maxage` 60 / 300 / 30).

## Component mapping

| UI                                | Source                                                             |
| --------------------------------- | ------------------------------------------------------------------ |
| Home hero / blocks / values / CTA | `GET /api/v1/site`                                                 |
| Departments                       | departments APIs + catalog order                                   |
| Features / leadership paragraph   | detail DTO (PG)                                                    |
| Leadership chrome                 | FE-owned                                                           |
| Statistics                        | Hidden                                                             |
| Careers                           | Empty API → empty state; remove eleven placeholders at integration |
| `/careers/apply`                  | Permanent redirect → `/careers`                                    |
| Contact                           | site channels only                                                 |
| Privacy / terms                   | Static FE                                                          |
| Google verification               | OPS config                                                         |

## Rollback after cutover

Use last known-good **database-backed** application release; preserve DB/migrations; keep API fetching enabled. Never restore obsolete hardcoded careers, statistics, emails, location, LinkedIn, or `A-SQUARE`. Never disable the API path to expose baseline hardcoded content.

Baseline tag `baseline/redesigned-hardcoded-ui` is reference / parity / pre-cutover only.

## Forms

Remain disabled until WP13 + **D-18** gates.
