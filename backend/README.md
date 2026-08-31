# A Square Backend APIs

ASP.NET Core 10 public API. Current checkpoint: PostgreSQL-backed public reads for Departments list, Department Detail with embedded published services (including service `slug`), Services catalog with optional canonical department filter and service `slug`, Company Content site profile, Portfolio catalog, and Careers opportunities (`GET /api/v1/departments`, `GET /api/v1/departments/{slug}`, `GET /api/v1/services`, `GET /api/v1/site`, `GET /api/v1/portfolio`, `GET /api/v1/career-opportunities`, `GET /api/v1/career-opportunities/{slug}`). **WP14D** implemented the D-20 typed content schema, immutable history, and guarded redesigned baseline migrations. **WP14E** projects published revisions and catalogs on those public GET contracts (including typed Home blocks, `publicRouteKey`, features, and catalog order) and the Next.js site consumes them; there is no runtime hardcoded business-content fallback. **WP13** maps public submission acceptance routes fail-closed (`GET /api/v1/submission-settings`, `POST /api/v1/service-requests`, `POST /api/v1/career-opportunities/{slug}/applications`); production enablement switches remain **false**. Scan-result workers, receipt delivery, and the internal inbox remain unimplemented.

WP1 adds a separate `A.Square.InternalApi.Host` composition root. It shares
persistence and module infrastructure but does not register any Public API
controller assembly. Every non-health endpoint requires authentication, all
responses are `no-store`, Development OpenAPI is authenticated, and startup
fails unless exactly one external authentication adapter configures authenticate
and challenge schemes. The production provider integration remains intentionally
unimplemented. WP2 adds provider-neutral actor/staff-directory contracts, the
complete named business-capability matrix, exact Department-resource checks, and
separate D-18 workflow-role/Department tuple policies. Production claim and group
mapping remains the authentication owner's adapter responsibility and fails
closed when no valid normalized actor is returned.

## Prerequisites

- .NET SDK **10.0.302** or a later patch in the **10.0.3xx** feature band (pinned by root `global.json` with `rollForward: latestPatch`)
- Docker (Compose) for local PostgreSQL
- Optional for HTTPS local runs: trust the ASP.NET Core development certificate:

```bash
dotnet dev-certs https --trust
```

## Projects

| Project | Purpose |
| --- | --- |
| `src/A.Square.PublicApi.Host` | Composition root, middleware, health, Development OpenAPI |
| `src/A.Square.InternalApi.Authorization` | Provider-neutral actor/directory ports and named business/workflow resource policies |
| `src/A.Square.InternalApi.Host` | Separate internal composition root, fail-closed auth-adapter guard, no-store/security middleware, health, authenticated Development OpenAPI |
| `src/A.Square.PublicApi.Persistence` | `PublicWebsiteDbContext`, EF model-contributor contract, migration stream (D-PERSIST) |
| `src/Modules/Departments/...Domain` | Department and Service entities (including per-department Service slug) |
| `src/Modules/Departments/...Application` | Department and Services DTOs and query ports |
| `src/Modules/Departments/...Infrastructure` | EF configuration, model contributor, PostgreSQL queries |
| `src/Modules/Departments/...Api` | `GET /api/v1/departments`, `GET /api/v1/departments/{slug}`, `GET /api/v1/services` |
| `src/Modules/CompanyContent/...Domain` | Company profile and contact-channel entities |
| `src/Modules/CompanyContent/...Application` | Site profile DTOs and query port |
| `src/Modules/CompanyContent/...Infrastructure` | EF configuration, model contributor, seed, PostgreSQL query |
| `src/Modules/CompanyContent/...Api` | `GET /api/v1/site` |
| `src/Modules/Portfolio/...Domain` | Portfolio item and media entities |
| `src/Modules/Portfolio/...Application` | Portfolio page DTOs and query port |
| `src/Modules/Portfolio/...Infrastructure` | EF configuration, model contributor, PostgreSQL query; may reference Departments.Domain only |
| `src/Modules/Portfolio/...Api` | `GET /api/v1/portfolio` |
| `src/Modules/Careers/...Domain` | Career opportunity and opportunity skill entities |
| `src/Modules/Careers/...Application` | Careers list/detail DTOs and query ports |
| `src/Modules/Careers/...Infrastructure` | EF configuration, model contributor, PostgreSQL queries; may reference Departments.Domain only |
| `src/Modules/Careers/...Api` | `GET /api/v1/career-opportunities`, `GET /api/v1/career-opportunities/{slug}` |
| `src/Modules/Submissions/...Domain` | Career application and service request aggregates (foundation) |
| `src/Modules/Submissions/...Application` | Submission ports/DTOs and WP13 acceptance use cases (fail-closed) |
| `src/Modules/Submissions/...Infrastructure` | EF configuration, model contributor, Turnstile/Blob/limiter adapters; may reference Careers.Domain and Departments.Domain only |
| `src/Modules/Submissions/...Api` | `GET /api/v1/submission-settings`, `POST /api/v1/service-requests`, `POST /api/v1/career-opportunities/{slug}/applications` |
| `src/Modules/ContentGovernance/...Domain` | Typed publication-event and audit entities (D-20) |
| `src/Modules/ContentGovernance/...Infrastructure` | EF configuration and model contributor; may reference CompanyContent.Domain and Departments.Domain |
| `tests/A.Square.PublicApi.FunctionalTests` | In-process health, Problem Details, security-header, forwarded-header, and negative-route evidence |
| `tests/A.Square.PublicApi.IntegrationTests` | Real PostgreSQL (Testcontainers) fresh/incremental migration, constraints, seed, and endpoint evidence |
| `tests/A.Square.PublicApi.ArchitectureTests` | Module and Persistence dependency-boundary enforcement |
| `tests/A.Square.InternalApi.FunctionalTests` | Internal host/auth boundary, Problem Details, headers, health, OpenAPI, and public-route exclusion evidence |
| `tests/A.Square.InternalApi.ArchitectureTests` | Separate-host references, solution shape, and test-auth exclusion evidence |
| `tests/A.Square.InternalApi.AuthorizationTests` | Trusted-actor validation and business/workflow capability matrix tests |

Solution file: `A.Square.PublicApi.slnx`

### Production dependency direction

```text
Departments.Domain
Departments.Application → Domain
CompanyContent.Domain
CompanyContent.Application → Domain
Portfolio.Domain
Portfolio.Application → Domain
Careers.Domain
Careers.Application → Domain
Submissions.Domain
Submissions.Application → Domain
Persistence → EF/Npgsql only
Departments.Infrastructure → Application, Domain, Persistence
CompanyContent.Infrastructure → Application, Domain, Persistence
Portfolio.Infrastructure → Application, Domain, Persistence, Departments.Domain
Careers.Infrastructure → Application, Domain, Persistence, Departments.Domain
Submissions.Infrastructure → Application, Domain, Persistence, Careers.Domain, Departments.Domain
Departments.Api → Application
CompanyContent.Api → Application
Portfolio.Api → Application
Careers.Api → Application
Submissions.Api → Application
Host → Api, Infrastructure, Persistence
InternalApi.Authorization → ASP.NET Core authorization abstractions only
InternalApi.Host → InternalApi.Authorization
```

Approved cross-module edges:

- `Portfolio.Infrastructure → Departments.Domain` (**D-PORTFOLIO-DEPT**)
- `Careers.Infrastructure → Departments.Domain` (**D-CAREERS-DEPT**)
- `Submissions.Infrastructure → Careers.Domain` and `Submissions.Infrastructure → Departments.Domain` (**D-12**)

## Local PostgreSQL

From the repository root:

```bash
docker compose up -d postgres
docker compose ps
docker compose down
```

Local credentials are development-only (`asquare` / `asquare_dev`, database `asquare_public` on port `5432`). Do not use them in production.

Connection string name: `ConnectionStrings:PublicWebsite`.

- Local Development profile loads the connection string from `appsettings.Development.json`.
- Non-Development environments must supply `ConnectionStrings__PublicWebsite` (or an equivalent configuration provider). The host does not ship localhost credentials in environment-neutral `appsettings.json`.

## Migrations

Create (Persistence target, Host startup; requires local `dotnet-ef` tool from `.config/dotnet-tools.json`):

```bash
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> \
  --project backend/src/A.Square.PublicApi.Persistence/A.Square.PublicApi.Persistence.csproj \
  --startup-project backend/src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj \
  --context PublicWebsiteDbContext \
  --output-dir Migrations
```

Apply to a configured database:

```bash
dotnet tool run dotnet-ef database update \
  --project backend/src/A.Square.PublicApi.Persistence/A.Square.PublicApi.Persistence.csproj \
  --startup-project backend/src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj \
  --context PublicWebsiteDbContext
```

The current migration history includes `InitialDepartments`, `AddServices`, `AddCompanyContent`, `AddPortfolio`, `AddCareers`, `HardenPublicReadBackend`, `AddServiceSlugs`, and `AddSubmissionFoundation`. `HardenPublicReadBackend` removes only the historical test-only Department and adds canonical Department-slug, Portfolio HTTPS-URL, and type-aware ContactChannel URL checks. `AddServiceSlugs` adds the Service `slug` column with per-department unique `(department_id, slug)`, kebab-case CHECK, and candidate key `ak_services_id_department_id`. `AddSubmissionFoundation` creates the Submissions foundation tables listed below. The resulting production seed contains exactly three Departments (`it-solutions`, `event-coordination`, `marketing`), the approved Services (with reviewed per-department slugs), and the published `A Square` profile. The initial Company Content seed contains zero contact-channel rows. The initial Portfolio seed contains zero Portfolio items and zero Portfolio media rows. The initial Careers seed contains zero career opportunities and zero opportunity skills.

The PostgreSQL-backed public read endpoints currently available are `GET /api/v1/departments`, `GET /api/v1/departments/{slug}`, `GET /api/v1/services`, `GET /api/v1/site`, `GET /api/v1/portfolio`, `GET /api/v1/career-opportunities`, and `GET /api/v1/career-opportunities/{slug}`. Service `slug` is exposed on Services list and Department Detail embedded services.

**WP13** implements public submission acceptance backend routes: `GET /api/v1/submission-settings`, `POST /api/v1/service-requests`, and `POST /api/v1/career-opportunities/{slug}/applications`. Routes are registered with fail-closed readiness (production enablement switches remain **false** in `appsettings.json`). Acceptance covers Turnstile Siteverify, in-process rate/concurrency limits, streaming `multipart/form-data`, file inspection, Azure Blob quarantine staging, PostgreSQL transactional persistence, idempotency, and acceptance notification-outbox rows. Scan-result processing, receipt/email delivery workers, internal inbox, and CORS remain deferred. Service is **optional** on service requests; department-only requests persist `ServiceId = NULL`. The retired path `POST /api/v1/career-applications` must not be reintroduced.

PDF intake performs only the minimal bounded envelope checks in **D-19** (extension, byte limits, exact header, bounded terminal `%%EOF` window, SHA-256, server-assigned content type). It does not parse PDF structure and does not claim the file is unencrypted, structurally valid, or malware-free; quarantine plus `PendingScan` is not Clean.

Transient uploads spool under `Submissions:TempSpool:RootPath` (default: a `asquare-submission-spool` directory under the system temp path). The module creates a private `wp13-spool-v2` root there containing `spool.db` (a `Microsoft.Data.Sqlite` ledger), the fixed-size `spool-locks` slot registry, and `data/` for opaque spool directories. Each spool owns one lock slot fenced by an operating-system byte-range lock, so slot ownership is released even on abnormal process exit. Reconciliation is bounded per cycle. Unknown or unregistered data-root entries are preserved, public readiness fails closed, and operator action is required; they are never adopted or deleted automatically. Known ledger-backed abandoned spools remain eligible for bounded cleanup after the abandonment cutoff. Pre-existing empty `spool.db` files and canonical schema or identity mismatches are preserved unchanged and fail readiness closed. Generic Linux filesystem/OFD validation runs in CI or developer Linux runtimes; exact Azure mount/runtime behavior remains a staging gate. The spool fails readiness closed when the root, ledger, or registry cannot be created with restricted permissions, the ledger fails its integrity check, capacity ceilings are already exceeded, or the volume is under the free-space floor. Point `RootPath` at a private local volume; do not share it with another workload or place it inside a web root.

## Forwarded headers and security headers

No proxy or private network is trusted by default. Deployment must configure the actual ingress addresses without inventing ranges:

- `ForwardedHeaders__KnownProxies__0=<ip-address>` for an exact proxy IP.
- `ForwardedHeaders__KnownNetworks__0=<canonical-cidr>` for an approved narrow CIDR (IPv4 `/24` or narrower; IPv6 `/64` or narrower).

Azure and Nginx deployments must use those application-owned hierarchical settings for their reviewed ingress IPs or networks. `ASPNETCORE_FORWARDEDHEADERS_ENABLED` must not be enabled: the Host rejects that framework switch before builder creation because it would bypass the explicit allowlist policy. Remove the variable or set it to `false`; do not combine it with the application settings.

Malformed, legacy, noncanonical, or overly broad proxy configuration fails startup. Explicit IPv4 values must use four-octet canonical dotted-decimal notation; shorthand, hexadecimal, signed, and leading-zero forms are rejected. Configured IPv4-mapped IPv6 addresses and every IPv6 CIDR overlapping `::ffff:0:0/96` are rejected rather than normalized into IPv4 trust. Canonical IPv4 entries internally cover only their equivalent IPv4-mapped runtime address/range. `ForwardLimit` remains `1`, and empty allowlists disable forwarded-header processing so Development works without a proxy. No broad or automatically trusted proxy configuration is permitted.

The API adds `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`, and a restrictive `Permissions-Policy` to API, Problem Details, health, and Development OpenAPI responses. HSTS and HTTPS redirection remain in place. CSP belongs to the future frontend/edge integration layer so ownership is not duplicated.

## Commands

From the repository root:

```bash
dotnet restore backend/A.Square.PublicApi.slnx --locked-mode
dotnet build backend/A.Square.PublicApi.slnx --configuration Release --no-restore
dotnet test backend/A.Square.PublicApi.slnx --configuration Release --no-build
dotnet run --project backend/src/A.Square.PublicApi.Host --launch-profile http
```

The Internal Host has no development authentication fallback. It starts only
when an authentication-owner integration registers one
`IInternalAuthenticationAdapter` and configures default authenticate/challenge
schemes. The same adapter must normalize provider claims into `InternalActor`;
missing/malformed claims, group overage, unknown groups, and unmapped tuples return
no actor and therefore fail authorization. Functional tests supply their adapter
exclusively through test-host service overrides; the test scheme and headers are
absent from production source.

WP3 adds typed Content Governance endpoints to the Internal Host for Company/Home
and Department read, draft, restore, publish, and unpublish operations plus the
Department and Contact catalogs. They reuse the D-20 immutable revision/event
model and expected-version concurrency; no migration was required. All responses
are `no-store`, unknown JSON members are rejected, and stored markup remains plain
JSON text with the default safe encoder. Content mutations additionally return
`503` until an authentication/infrastructure-owned `IContentMutationReadiness`
adapter confirms the external Entra audit-ingestion dependency is available.

Launch profiles set `ASPNETCORE_ENVIRONMENT=Development`, which loads `appsettings.Development.json` for the local PostgreSQL connection string. For a non-Development run, set `ConnectionStrings__PublicWebsite` explicitly.

NuGet lock files are tracked for executable and test entry projects (and package-bearing libraries that restore with lock files). Locked restore is enabled automatically when `ContinuousIntegrationBuild` is `true`; use `--locked-mode` locally to verify the committed dependency graph without changing it. Do not delete or routinely regenerate lock files.

## Intentional dependency updates

Use this workflow only after intentionally changing a direct package version or dependency declaration:

1. Run `dotnet restore backend/A.Square.PublicApi.slnx` to regenerate the affected lock files.
2. Carefully review the package declaration changes and corresponding `packages.lock.json` diffs.
3. Run `dotnet list backend/A.Square.PublicApi.slnx package --vulnerable --include-transitive --no-restore`.
4. Run `dotnet restore backend/A.Square.PublicApi.slnx --locked-mode` to verify the updated dependency graph.
5. Commit the dependency declarations and corresponding `packages.lock.json` files together.

## Local URLs

| Profile | URLs |
| --- | --- |
| `http` | `http://localhost:5080` |
| `https` | `https://localhost:7080` and `http://localhost:5080` |

## Public API (this checkpoint)

| Endpoint | Behavior |
| --- | --- |
| `GET /api/v1/departments` | Published department cards (`publicRouteKey`, `slug`, `name`, `summary`, `displayOrder`) from the published department catalog (IT → Marketing → Events); `Cache-Control: public, max-age=0, s-maxage=300, must-revalidate` |
| `GET /api/v1/departments/{slug}` | Published department detail with features, leadership paragraph, and catalog-ordered services (including service `slug`); missing/unpublished → safe `ASQ-NOT-FOUND`; `Cache-Control: public, max-age=0, s-maxage=300, must-revalidate` |
| `GET /api/v1/services` | Published services catalog with service `slug` and optional canonical `department` filter; catalog membership and order; `Cache-Control: public, max-age=0, s-maxage=300, must-revalidate` |
| `GET /api/v1/site` | Published `A Square` company profile from the published revision, typed Home blocks, ordered values, and contact catalog (Email then Instagram); missing/unpublished → safe `ASQ-NOT-FOUND`; `Cache-Control: public, max-age=0, s-maxage=60, must-revalidate` |
| `GET /api/v1/portfolio` | Paged published Portfolio catalog with optional exact `department` and `featured` filters; empty production seed; media not exposed; missing/unpublished department filter → safe `ASQ-NOT-FOUND`; `Cache-Control: public, max-age=300` |
| `GET /api/v1/career-opportunities` | Paged publicly visible career opportunities with optional exact `department` and `engagementType` filters; empty production seed; missing/unpublished department filter → safe `ASQ-NOT-FOUND`; `Cache-Control: public, max-age=0, s-maxage=30, must-revalidate` |
| `GET /api/v1/career-opportunities/{slug}` | Publicly visible opportunity detail with ordered skills; missing/hidden → safe `ASQ-NOT-FOUND`; `Cache-Control: public, max-age=0, s-maxage=30, must-revalidate` |

## Health

| Endpoint | Meaning in this checkpoint |
| --- | --- |
| `GET /health/live` | Process liveness (no dependency checks) |
| `GET /health/ready` | Includes the PostgreSQL `"ready"`-tagged DbContext check |

Default framework plaintext body: `Healthy` / `Unhealthy`

## OpenAPI

Development only:

- JSON document: `GET /openapi/v1.json`

Swagger UI is not included.

## Intentionally absent (this checkpoint)

- Scan-result processing, the isolated post-upload structural/policy validator (**D-19**), receipt/email delivery workers, and internal portal (WP13 implements acceptance routes and outbox row creation only)
- Spontaneous/general applications
- Portfolio detail route, item slugs, mutations, and Blob/media delivery
- `BuildingBlocks.SharedKernel`
- Domain unit tests (deferred until genuine domain behavior exists)
- CORS
- Authentication / authorization
- Telemetry providers
- Admin CRUD
