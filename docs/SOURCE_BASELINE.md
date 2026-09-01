# Source Baseline

## Repositories

| Purpose | Repository | Pinned inspection snapshot |
| --- | --- | --- |
| Internal-system work | `https://github.com/a2mbyd/ASquare-System.git` | `75752ebe461a06a185d9d57d0c28cf1cb6ef86e8` (`Start fresh`) |
| Public website and canonical public backend | `https://github.com/a2mbyd/ASquare-Main-Website.git` | `4804a393a689a6ddaafc8a872a3aad6d60efdd2b` |

The working branch for this effort is `ghaith`.

## Important baseline rule

The historical local commit `6d48745` contains only an early Departments-only backend scaffold. It predates the complete WP13/WP14 implementation and must not be restored wholesale as the implementation baseline.

The Website snapshot is an external contract and source reference only. Do not
import its backend projects, entities, migrations, or database context into the
Internal repository. The Internal repository contains only
`A.Square.InternalApi.slnx`; the Website repository remains authoritative for
public API behavior and its own migration stream. Historical imported Website
backend files were removed during the architecture correction.

## Existing public backend at the pinned snapshot

The upstream backend already contains:

- ASP.NET Core 10 Host and centralized Problem Details.
- `PublicWebsiteDbContext`, Npgsql, EF migrations, health checks, and PostgreSQL integration tests.
- Departments and Services public reads.
- Company/Home content, typed append-only revisions, catalogs, and publication events.
- Portfolio public reads.
- Career opportunity public list/detail reads.
- Submission foundation and public acceptance endpoints for career applications and service requests.
- Streaming multipart parsing, Turnstile verification, idempotency, rate/concurrency controls, local SQLite spool bookkeeping, Blob quarantine staging, bounded PDF/OOXML/image inspection, and reconciliation.
- Architecture, functional, and Testcontainers PostgreSQL tests.

Existing public endpoints include:

```text
GET  /api/v1/site
GET  /api/v1/departments
GET  /api/v1/departments/{canonicalSlug}
GET  /api/v1/services
GET  /api/v1/career-opportunities
GET  /api/v1/career-opportunities/{slug}
GET  /api/v1/submission-settings
POST /api/v1/career-opportunities/{slug}/applications
POST /api/v1/service-requests
```

The public frontend reads the Public API base from server-side `PUBLIC_API_BASE_URL`. Development defaults to `http://localhost:5080`; production fails closed when the variable is missing or invalid.

## Upstream architecture records that remain authoritative

At the pinned snapshot, coding agents may consult these upstream paths for
Website-owned requirements and API behavior; they are not Internal source files
or Internal migration instructions:

- `docs/architecture/decisions/D-13-INTERNAL-BOUNDARY.md`
- `docs/architecture/decisions/D-15-PRIVACY-RETENTION.md`
- `docs/architecture/decisions/D-16-SUBMISSION-PROVIDERS-IDENTITY-NETWORK.md`
- `docs/architecture/decisions/D-17-SUBMISSION-RUNTIME-CONTROLS.md`
- `docs/architecture/decisions/D-18-INTERNAL-WORKFLOW-PERMISSIONS.md`
- `docs/architecture/decisions/D-19-PDF-INTAKE-BOUNDARY.md`
- `docs/architecture/decisions/D-20-REDESIGNED-CONTENT-SOURCE-OF-TRUTH.md`
- `docs/redesigned-content-source-of-truth/INTERNAL_SYSTEM.md`
- `docs/redesigned-content-source-of-truth/PUBLIC_API_CONTRACT.md`
- `docs/architecture/INTERNAL_SUBMISSION_SYSTEM.md`

This pack adds the user-approved internal feature scope, role matrix, and chat
design recorded as INT-19. It does not erase the public backend's locked
security and data decisions. The historical D-18 reviewer/decision-manager
model remains in the upstream record for provenance but is not the active
Internal System mutation model.
The durable architecture record for this rebaseline is
[`D-21-INTERNAL-PRODUCT-BASELINE.md`](architecture/decisions/D-21-INTERNAL-PRODUCT-BASELINE.md).

## Existing gaps relevant to this project

At the pinned snapshot, the following were not implemented; the current
working tree now supplies the Internal-side pieces noted below. The Website
repository remains authoritative for its committed public API; no Website
backend routes are added from this repository:

- Internal API Host and independent `/internal` portal.
- Production employee authentication integration.
- Typed Internal clients and an authorized Internal facade for the Website
  public GET routes.
- Website content/career/service authoring and submission inbox/workflow routes
  are present on the Website working branch as protected integration APIs;
  Internal clients proxy them without copying Website persistence.
- Scan-result state processing and receipt/outbox worker loops (live scanner/email providers and production submission enablement remain gates).
- Chat domain, persistence, APIs, post-commit SignalR delivery, staged private
  attachments, migration-backed staff-directory persistence, and source-driven
  membership synchronization.

The public frontend's career application and service request forms now use
same-origin route-handler proxies to the public POST endpoints, with policy
version lookup, Turnstile, idempotency keys, and accepted receipts. Production
submission switches remain fail-closed until provider/identity evidence exists.
