# Persistent Development PostgreSQL

Standalone PostgreSQL for the A Square Internal System per [D-011](../../../docs/internal-system/decisions/D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md).

For the full Docker development stack (Host, frontends, workers, Postgres, ClamAV), use the repo-root [`docker-compose.dev.yml`](../../../docker-compose.dev.yml) instead — see [`docs/internal-system/deployment/LOCAL_DEVELOPMENT.md`](../../../docs/internal-system/deployment/LOCAL_DEVELOPMENT.md).

## Defaults

- Image: `postgres:17-alpine`
- Host bind: `localhost:5433`
- Database: `a_square_internal_dev`
- Named volume: `a_square_internal_dev_pgdata`
- Schema after migrate: `internal`

## Setup

```sh
cp docker/infrastructure/postgres/.env.example docker/infrastructure/postgres/.env
```

Edit `.env` with local-only credentials. Never commit `.env`.

## Start / stop / logs

```sh
docker compose -f docker/infrastructure/postgres/docker-compose.yml --env-file docker/infrastructure/postgres/.env up -d
docker compose -f docker/infrastructure/postgres/docker-compose.yml --env-file docker/infrastructure/postgres/.env down
docker compose -f docker/infrastructure/postgres/docker-compose.yml --env-file docker/infrastructure/postgres/.env down -v
docker compose -f docker/infrastructure/postgres/docker-compose.yml --env-file docker/infrastructure/postgres/.env logs -f postgres
docker compose -f docker/infrastructure/postgres/docker-compose.yml --env-file docker/infrastructure/postgres/.env --profile pgadmin up -d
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

```sh
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- migrate --confirm-dev-migrate
```

Or explicit EF against the central migrations assembly:

```sh
dotnet ef database update --project src/Infrastructure/A.Square.InternalSystem.Persistence/A.Square.InternalSystem.Persistence.csproj --connection "Host=localhost;Port=5433;Database=a_square_internal_dev;Username=...;Password=..."
```

Host must **not** auto-migrate at startup.

## Backup / restore

Use PostgreSQL **17-compatible** `pg_dump` / `pg_restore` (Compose exec or matching client tools). Store under ignored `artifacts/dev-db-backups/`.

```sh
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- backup --output artifacts/dev-db-backups/dev.dump
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- restore --input artifacts/dev-db-backups/dev.dump --target-database a_square_internal_dev --confirm-restore
```

## Reset

`bootstrap reset` opens a **maintenance connection**, verifies the target database identity, then drops/recreates **only** that Development database. Full-volume alternative: `docker compose ... down -v`.

After reset: migrate → company workforce bootstrap → optional `dev-sample-seed`.

## Inspection targets

After migrate + bootstrap, inspect `__ef_migrations_history`, catalogs (`departments`, `roles`, `organizational_groups`), employment tables, `employee_profiles`, optional `employee_identity_links`, sample calendar/meeting tables, and `shared_audit_events`.

## Request identity

The Host no longer ships the removable `DevelopmentIdentity` header adapter. External request identity comes from the authentication integration (`TemporaryHumanJwtExternalRequestIdentityAccessor` and Human Identity / worker auth). See [AUTHENTICATION_HANDOFF_CONTRACT.md](../../../docs/internal-system/AUTHENTICATION_HANDOFF_CONTRACT.md).

Acceptance database (separate from the bootstrap reference DB): create/migrate/import into `a_square_internal_acceptance_test` on this Development PostgreSQL instance, point `ConnectionStrings__InternalDatabase` at that database, then exercise Profiles / Calendar / Meeting Details through the authenticated Host path. Do not mutate `a_square_internal_bootstrap_test`.
