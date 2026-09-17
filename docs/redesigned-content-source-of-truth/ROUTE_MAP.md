# Approved public route map (D-20)

Authoritative redesigned routes as of WP14C. Supersedes [`SYSTEM_DESIGN.md`](../architecture/SYSTEM_DESIGN.md) §2.1 for **current public IA** only.

## Live routes

| Route                         | Page            | Purpose                                            | Production data                               |
| ----------------------------- | --------------- | -------------------------------------------------- | --------------------------------------------- |
| `/`                           | Home            | Brand, Mission/Ecosystem/GivingBack, values, CTA   | PostgreSQL via `GET /api/v1/site` (**WP14E**) |
| `/departments`                | Departments     | Three departments in order IT → Marketing → Events | PostgreSQL via departments APIs (**WP14E**)   |
| `/departments/it`             | IT              | Department detail                                  | PostgreSQL via department detail (**WP14E**)  |
| `/departments/marketing`      | Marketing       | Department detail                                  | PostgreSQL via department detail (**WP14E**)  |
| `/departments/event-planning` | Events          | Department detail                                  | PostgreSQL via department detail (**WP14E**)  |
| `/careers`                    | Careers         | Empty state when API returns zero opportunities    | PostgreSQL via careers list (**WP14E**)       |
| `/careers/{slug}/apply`       | Apply           | Only for real published/open opportunities         | Mock until WP13 gates                         |
| `/contact`                    | Contact         | Email + Instagram; no location                     | Channels from `GET /api/v1/site` (**WP14E**)  |
| `/start-project` (+ variants) | Start a project | Non-production until submission gates              | Mock/mailto                                   |
| `/documentation`              | Documentation   | Developer resource                                 | Frontend-owned                                |
| `/privacy`                    | Privacy         | Canonical privacy; static FE initially             | No legal API                                  |
| `/terms-and-conditions`       | Terms           | Static FE initially                                | No legal API                                  |
| `/policies-and-terms`         | Legacy          | Redirect → `/privacy`                              | Transitional                                  |

## Redirects (required)

| From                  | To         | Type                                                                 |
| --------------------- | ---------- | -------------------------------------------------------------------- |
| `/policies-and-terms` | `/privacy` | Permanent when `/privacy` ships                                      |
| `/careers/apply`      | `/careers` | **Permanent redirect**; never render or accept a general application |

## Merged / skipped (do not recreate)

| Former            | Disposition                                                                                        |
| ----------------- | -------------------------------------------------------------------------------------------------- |
| `/about`          | Merged into Home                                                                                   |
| `/services`       | Via Departments                                                                                    |
| `/portfolio`      | Frontend absent; backend `GET /api/v1/portfolio` may exist with zero rows — not a WP14 launch gate |
| `/careers/{slug}` | No career detail route                                                                             |

## Careers behavior (locked)

- Remove eleven placeholder careers during frontend integration
- API empty list → designed empty state **immediately**
- Placeholders do **not** remain until real roles exist
- `/careers/{slug}/apply` checks a real published/open opportunity
- No career detail route

## System routes

| Route                                     | Status                                                             |
| ----------------------------------------- | ------------------------------------------------------------------ |
| Default Next.js not-found                 | Current behavior                                                   |
| Branded `not-found` / `error` / `loading` | **Deferred** — not a WP14 requirement until separately implemented |

## Non-production surfaces

`/start-project*`, `/careers/{slug}/apply`, meeting-booking mailto remain non-production until WP13/**D-18** gates.

## Privacy / legal delivery

- `/privacy` and `/terms-and-conditions`: static/version-controlled frontend initially
- Future versioned backend legal publishing may follow **D-15**
- No initial WP14 legal API for privacy or terms

## Visual redesign

**Not authorized.** Layout/animations remain fixed; business copy only after API parity.
