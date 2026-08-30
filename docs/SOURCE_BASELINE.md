# Source Baseline

## Repositories

| Purpose | Repository | Pinned inspection snapshot |
| --- | --- | --- |
| Internal-system work | `https://github.com/a2mbyd/ASquare-System.git` | `75752ebe461a06a185d9d57d0c28cf1cb6ef86e8` (`Start fresh`) |
| Public website and canonical public backend | `https://github.com/a2mbyd/ASquare-Main-Website.git` | `4804a393a689a6ddaafc8a872a3aad6d60efdd2b` |

The working branch for this effort is `ghaith`.

## Important baseline rule

The historical local commit `6d48745` contains only an early Departments-only backend scaffold. It predates the complete WP13/WP14 implementation and must not be restored wholesale as the implementation baseline.

Before coding begins, import or otherwise establish the canonical `backend/` source from the pinned `ASquare-Main-Website` snapshot. Preserve its history where practical. Do not reimplement WP13/WP14 from the old scaffold.

WP0 imported the pinned `backend/` tree, backend solution/tool manifests, and the
authoritative architecture/content records directly from Git object
`4804a393a689a6ddaafc8a872a3aad6d60efdd2b`. The obsolete `ASquare-System`
backend scaffold was not used. Historical migration files remain byte-for-byte
guarded by pinned SHA-256 checks in the PostgreSQL regression suite.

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

At the pinned snapshot, coding agents must consult these upstream paths after the backend is imported:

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

This pack adds the user-approved internal feature scope and chat design. It does not erase the public backend's locked security and data decisions.

## Existing gaps relevant to this project

At the pinned snapshot, the following are not implemented:

- Internal API Host and internal portal.
- Production employee authentication integration.
- Internal content-management endpoints.
- Career opportunity authoring endpoints.
- Service authoring endpoints.
- Career-application and service-request internal inbox endpoints.
- Mandatory D-18 workflow concurrency/audit migration and reviewer commands.
- Scan-result processing and production submission enablement gates.
- Chat domain, persistence, APIs, SignalR delivery, and membership synchronization.

The public frontend's career application and service request forms still use mock/mailto behavior and are not cut over to the public POST endpoints.
