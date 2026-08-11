# A Square Public API

ASP.NET Core 10 public API. Current checkpoint: PostgreSQL-backed Departments list read (`GET /api/v1/departments`).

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
| `src/A.Square.PublicApi.Persistence` | `PublicWebsiteDbContext`, EF model-contributor contract, migration stream (D-PERSIST) |
| `src/Modules/Departments/...Domain` | Department entity |
| `src/Modules/Departments/...Application` | List DTO and query port |
| `src/Modules/Departments/...Infrastructure` | EF configuration, model contributor, PostgreSQL query |
| `src/Modules/Departments/...Api` | `GET /api/v1/departments` |
| `tests/A.Square.PublicApi.FunctionalTests` | In-process health, Problem Details, forwarded-headers evidence |
| `tests/A.Square.PublicApi.IntegrationTests` | Real PostgreSQL (Testcontainers) migration, seed, endpoint evidence |
| `tests/A.Square.PublicApi.ArchitectureTests` | Module and Persistence dependency-boundary enforcement |

Solution file: `A.Square.PublicApi.slnx`

### Production dependency direction

```text
Departments.Domain
Departments.Application → Domain
Persistence → EF/Npgsql only
Departments.Infrastructure → Application, Domain, Persistence
Departments.Api → Application
Host → Api, Infrastructure, Persistence
```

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

The first migration creates only `departments`. The `services` table remains deferred.

## Commands

From the repository root:

```bash
dotnet restore backend/A.Square.PublicApi.slnx --locked-mode
dotnet build backend/A.Square.PublicApi.slnx --configuration Release --no-restore
dotnet test backend/A.Square.PublicApi.slnx --configuration Release --no-build
dotnet run --project backend/src/A.Square.PublicApi.Host --launch-profile http
```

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
| `GET /api/v1/departments` | Published department cards (`slug`, `name`, `summary`), ordered by `display_order` then `slug`; `Cache-Control: public, max-age=300` |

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

- Services table and Services endpoints
- Other business modules (CompanyContent, Portfolio, ServiceRequests, Careers, Notifications)
- `BuildingBlocks.SharedKernel`
- Domain unit tests (deferred until genuine domain behavior exists)
- CORS
- Frontend API integration
- Authentication / authorization
- Rate limiting
- Telemetry providers
- Submission features
- Admin CRUD
