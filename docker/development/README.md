# Persistent Development PostgreSQL

Dedicated local PostgreSQL for the A Square Internal System per [D-011](../../docs/internal-system/decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md).

## Defaults

- Image: `postgres:17-alpine`
- Host bind: `localhost:5433`
- Database: `a_square_internal_dev`
- Named volume: `a_square_internal_dev_pgdata`
- Schema after migrate: `internal`

## Setup

```text
copy docker\development\.env.example docker\development\.env
```

Edit `.env` with local-only credentials. Never commit `.env`.

## Start / stop / logs

```text
docker compose -f docker/development/docker-compose.yml --env-file docker/development/.env up -d
docker compose -f docker/development/docker-compose.yml --env-file docker/development/.env down
docker compose -f docker/development/docker-compose.yml --env-file docker/development/.env down -v
docker compose -f docker/development/docker-compose.yml --env-file docker/development/.env logs -f postgres
docker compose -f docker/development/docker-compose.yml --env-file docker/development/.env --profile pgadmin up -d
```

- `down` stops containers and **keeps** the named volume.
- `down -v` is the **full-volume wipe** alternative to `bootstrap reset` (drops volume data).

## Connection

- **psql:** `psql "postgresql://a_square_dev@localhost:5433/a_square_internal_dev"`
- **DBeaver:** host `localhost`, port `5433`, database `a_square_internal_dev`, schema `internal`
- **pgAdmin:** enable the `pgadmin` profile; connect to host `postgres` (Compose network) or `localhost:5433` from the host

Set `ConnectionStrings__InternalDatabase` (or ignored `appsettings.Development.Local.json`) for Host and Bootstrap.Cli.

## Migrate

Development only (refuse Production). Prefer:

```text
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- migrate --confirm-dev-migrate
```

Or explicit EF against the central migrations assembly:

```text
dotnet ef database update --project src/Infrastructure/A.Square.InternalSystem.Persistence/A.Square.InternalSystem.Persistence.csproj --connection "Host=localhost;Port=5433;Database=a_square_internal_dev;Username=...;Password=..."
```

Host must **not** auto-migrate at startup.

## Backup / restore

Use PostgreSQL **17-compatible** `pg_dump` / `pg_restore` (Compose exec or matching client tools). Store under ignored `artifacts/dev-db-backups/`.

```text
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- backup --output artifacts/dev-db-backups/dev.dump
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- restore --input artifacts/dev-db-backups/dev.dump --target-database a_square_internal_dev --confirm-restore
```

## Reset

`bootstrap reset` opens a **maintenance connection**, verifies the target database identity, then drops/recreates **only** that Development database. Full-volume alternative: `docker compose ... down -v`.

After reset: migrate → company workforce bootstrap → optional `dev-sample-seed`.

## Inspection targets

After migrate + bootstrap, inspect `__ef_migrations_history`, catalogs (`departments`, `roles`, `organizational_groups`), employment tables, `employee_profiles`, optional `employee_identity_links`, sample calendar/meeting tables, and `shared_audit_events`.

## Development request identity (local API testing only)

Removable Host adapter under `src/A.Square.InternalSystem.Host/DevelopmentIdentity/`. It exists only until the real authentication integration replaces `IExternalRequestIdentityAccessor`.

Enable only on a local Development Host:

1. `ASPNETCORE_ENVIRONMENT` must be exactly `Development`
2. Set `DevelopmentIdentity__Enabled=true` (disabled by default)
3. Send exactly one `X-Development-Employee-Number` header whose value is an **active** `employee_number` from PostgreSQL
4. Requests must be loopback/local

Permissions are never taken from headers. Roles, department membership, Administration Committee membership, and active status come only from persisted database rows. The adapter does not create `employee_identity_links`.

Never enable this in deployed environments. Enabling it outside Development fails Host startup. When disabled, forged development headers have no effect and production remains fail-closed via `UnauthenticatedExternalRequestIdentityAccessor`.

Acceptance database (separate from the bootstrap reference DB): create/migrate/import into `a_square_internal_acceptance_test` on this Development PostgreSQL instance, point `ConnectionStrings__InternalDatabase` at that database, enable the adapter as above, then exercise Profiles / Calendar / Meeting Details with persona employee numbers from the imported workforce. Do not mutate `a_square_internal_bootstrap_test`.
