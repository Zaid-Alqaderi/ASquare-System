# Redesigned content source of truth (WP14C)

Authoritative design baseline for synchronizing the redesigned public website with PostgreSQL-backed business content.

**Decision record:** [`D-20`](../architecture/decisions/D-20-REDESIGNED-CONTENT-SOURCE-OF-TRUTH.md)

**Baseline tag (reference / parity / pre-cutover only):** `baseline/redesigned-hardcoded-ui` → `66a7ad1dafa23fc79750aee4228cc88c10fafb11`

## Document map

| Document                                                           | Purpose                              |
| ------------------------------------------------------------------ | ------------------------------------ |
| [ROUTE_MAP.md](ROUTE_MAP.md)                                       | Routes and redirects                 |
| [SLUG_MAPPING.md](SLUG_MAPPING.md)                                 | Route keys vs canonical slugs        |
| [CONTENT_OWNERSHIP.md](CONTENT_OWNERSHIP.md)                       | Ownership matrix                     |
| [DATA_MODEL_PROPOSAL.md](DATA_MODEL_PROPOSAL.md)                   | Append-only lifecycle + exact tables |
| [INITIALIZATION_AND_MIGRATION.md](INITIALIZATION_AND_MIGRATION.md) | Migration A/B                        |
| [PUBLIC_API_CONTRACT.md](PUBLIC_API_CONTRACT.md)                   | DTOs + normative cache               |
| [FRONTEND_INTEGRATION.md](FRONTEND_INTEGRATION.md)                 | FE fetch/rollback                    |
| [INTERNAL_SYSTEM.md](INTERNAL_SYSTEM.md)                           | CMS roles + Entra audit ingestion    |
| [TEST_AND_ROLLOUT.md](TEST_AND_ROLLOUT.md)                         | Gates                                |

## Owner locks

- Append-only revisions (Save always inserts; never mutates draft/published revision rows)
- Aggregate-scoped composite pointers; service/contact/department catalogs
- Migration A leaves new WP14C root tables empty; Migration B creates exactly seven new stable roots (manifest UUIDs) before revisions
- `department_catalogs.singleton_key` PostgreSQL singleton (`CHECK` + `UNIQUE`); contact channels `UNIQUE (canonical_channel_key)`
- Service `slug` remains `varchar(100)`; Migration B uses typed `SystemBaseline` publication events + paired `published_event_id`
- Careers CMS outside initial WP14; Careers list+detail cache `s-maxage=30`
- Department routes under `/departments/{it|marketing|event-planning}` only
- Normative `no-store` / `s-maxage` cache; Entra Event Hub assignment audit
- Contact: `contact@a-square.org` + `https://www.instagram.com/asquare.jo/` (catalog-ordered)
