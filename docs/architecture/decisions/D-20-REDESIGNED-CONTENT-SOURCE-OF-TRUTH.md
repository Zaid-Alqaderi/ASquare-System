---
title: "D-20 — Redesigned content source of truth"
status: "Locked architecture — WP14C content governance and integration baseline"
id: D-20
date: 2026-08-24
checkpoint: WP14C
---

# D-20: Redesigned content source of truth

## Status

Locked architecture **after** singular append-only revision lifecycle, aggregate-scoped composite revision pointers, **typed** publication-event tables with paired `published_event_id` (no polymorphic `aggregate_type` events), concrete typed schema including contact/service/department catalogs (no alternatives), corrected routes, `SystemBaseline` Migration B publication events, Entra audit-ingestion path, and enforceable cache directives (including Careers list **and** detail `s-maxage=30`). Supersedes stale public IA that describes `/about`, `/services`, live `/portfolio`, general career applications, or `/policies-and-terms` as canonical privacy.

Historical **D-01 through D-11** statuses unchanged. **D-15 through D-19** remain authoritative for privacy, submissions, providers, runtime controls, internal workflow, and PDF intake. **D-20** governs business-managed public content only; WP13 switches remain false until **D-18** gates close.

Detail: [`docs/redesigned-content-source-of-truth/`](../../redesigned-content-source-of-truth/README.md).

## Owner locks

- Company name **A Square** (never `A-SQUARE` in canonical content)
- Email `contact@a-square.org`; Instagram `https://www.instagram.com/asquare.jo/`
- LinkedIn deferred; location removed
- Department order **IT → Marketing → Events** via department catalog (`singleton_key = 1` PostgreSQL singleton)
- Home blocks Mission / Ecosystem / GivingBack / CallToAction; locked CTA title and body
- Append-only revisions: Save always inserts a new revision; never mutates draft or published revision rows
- Aggregate-scoped composite FKs for every draft/published pointer; **typed** publication-event tables; paired `published_revision_id` + `published_event_id`
- Service catalog entries cannot cross Department boundaries (composite FKs)
- Contact catalog is the sole public contact ordering authority
- Existing service `slug` remains `varchar(100)` (no Migration A widen)
- Migration B requires typed `SystemBaseline` publication events before published pointer pairs; no fake Entra UUID; immutability triggers on history
- Migration A leaves new WP14C root tables empty; Migration B inserts exactly seven new stable roots (manifest UUIDs/keys) before revisions — not legacy-row reconstruction
- `department_catalogs` is a PostgreSQL singleton (`singleton_key` CHECK + UNIQUE); contact channels use `UNIQUE (canonical_channel_key)`
- `public_route_key` stable on department root (`it` / `marketing` / `event-planning`)
- Careers CMS outside initial WP14; public careers empty; placeholders removed at FE integration
- `/careers/apply` permanent redirect to `/careers`
- Entra role membership outside the app; Event Hub audit ingestion; fail-closed internal readiness
- Next `cache: "no-store"`; API `max-age=0, s-maxage=<TTL>, must-revalidate`; Careers list+detail `s-maxage=30`; no stale-if-error
- Baseline Migration A/B with global legacy fingerprint preflight; seven new stable roots created in Migration B only
- Baseline Git tag: reference / parity / pre-cutover only — not post-cutover fallback
- Static `/privacy` and `/terms-and-conditions`; no legal API initially
- **Owner clarification (2026-08-28):** `department_feature_revisions.description` is optional. The redesigned baseline stores SQL `NULL` (never duplicated titles, empty strings, or invented prose). Non-null descriptions require separately approved content and a new immutable feature revision. Public representation is `description: string | null`; clients must not synthesize descriptions from titles; absence of a description must not suppress an otherwise valid feature.

## Locked principles

1. PostgreSQL is runtime truth for business-managed content after integration.
2. Frontend owns interface/presentation strings only.
3. `baseline/redesigned-hardcoded-ui` is reference/parity/pre-cutover recovery — not post-cutover fallback.
4. Migration strings are initialization history only.
5. Startup never overwrites content.
6. Deployments never silently overwrite internal edits.
7. Mutable content must not remain on indefinite EF `HasData`.
8. Historical migrations remain immutable.
9. Removing `HasData` must not emit `DeleteData` (Migration A tested).
10. Mutations use authenticated users, authorization, root concurrency, append-only revisions, publication events, and audit.
11. Public APIs remain read-only.
12. Placeholder/unverified content must not enter production data.
13. WP13 enablement remains independent and false.

## Approved public IA

| Route                         | Notes                                  |
| ----------------------------- | -------------------------------------- |
| `/`                           | Home                                   |
| `/departments`                | Catalog order IT → Marketing → Events  |
| `/departments/it`             | Frontend route key `it`                |
| `/departments/marketing`      | Frontend route key `marketing`         |
| `/departments/event-planning` | Frontend route key `event-planning`    |
| `/careers`                    | Empty state when zero opportunities    |
| `/careers/{slug}/apply`       | Real published/open opportunities only |
| `/contact`                    | Email + Instagram; no location         |
| `/start-project*`             | Non-production until gates             |
| `/documentation`              | FE-owned                               |
| `/privacy`                    | Static FE initially                    |
| `/terms-and-conditions`       | Static FE initially                    |
| `/policies-and-terms`         | Redirect → `/privacy`                  |
| `/careers/apply`              | Permanent redirect → `/careers`        |

Do not recreate `/about`, `/services`, Portfolio page, or `/careers/{slug}` detail. Branded not-found deferred.

## Slug contract

| `public_route_key` (stable root) | Canonical `slug`     |
| -------------------------------- | -------------------- |
| `it`                             | `it-solutions`       |
| `marketing`                      | `marketing`          |
| `event-planning`                 | `event-coordination` |

## Initialization / cache / internal

See package docs for Migration A/B, normative cache headers, Entra Event Hub audit ingestion, and CMS roles.

## Consequences

- Placeholders removed at careers integration (not retained until real roles exist).
- Post-cutover rollback preserves DB and uses last known-good API-backed release.
- Portfolio backend may exist with zero rows; Portfolio UI/media is not a WP14 launch gate.
- Careers CMS requires a future package before internal opportunity authoring.

## References

- Tag `baseline/redesigned-hardcoded-ui` → `66a7ad1`
- **D-PERSIST**, **D-14**, **D-13**, **D-15**, **D-16**, **D-18**, **D-CAREERS-DEPT**
