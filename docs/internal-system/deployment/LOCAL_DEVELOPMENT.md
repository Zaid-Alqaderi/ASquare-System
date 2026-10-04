# Docker Compose development (Internal System)

Application development containers (`dotnet run`, `npm run dev`, `wrangler dev`) with bind-mounted source and hot reload.

Each project owns its own Docker configuration under its own `docker/` directory
(`docker/Dockerfile.dev` for local development, `docker/Dockerfile` for
production). This Compose file is the **only** full-stack orchestrator and is
development-only — there is no production `docker-compose.yml`; production
images are built and deployed independently per project.

| Path | Role |
|---|---|
| `src/A.Square.InternalSystem.Host/docker/` | Backend Host Dockerfiles |
| `frontend/docker/` | Internal frontend Dockerfiles |
| `infrastructure/cloudflare/zero-trust-environment/*/frontend/docker/`, `*/worker/docker/` | Identity/MFA/Machine-identity Dockerfiles |
| [`docker/infrastructure/postgres/`](../../../docker/infrastructure/postgres/) | Standalone Postgres (also used by the full stack) |
| [`docker-compose.dev.yml`](../../../docker-compose.dev.yml) | Full stack: apps + Postgres + ClamAV |

## Prerequisite

- [Docker Desktop](https://www.docker.com/products/docker-desktop/) for Mac (Apple Silicon supported)
- Docker daemon running

## First-time setup

From the repository root:

```sh
cp docker/infrastructure/postgres/.env.example docker/infrastructure/postgres/.env
# Set POSTGRES_USER / POSTGRES_PASSWORD / POSTGRES_DB

cp .env.example .env
# Set Resend__* and align ConnectionStrings password with postgres/.env
# (Compose overrides Host/Port to postgres:5432 inside the backend container)

cp frontend/.env.example frontend/.env.local
cp infrastructure/cloudflare/zero-trust-environment/human-identity/frontend/.env.example \
  infrastructure/cloudflare/zero-trust-environment/human-identity/frontend/.env.local
cp infrastructure/cloudflare/zero-trust-environment/mfa/frontend/.dev.vars.example \
  infrastructure/cloudflare/zero-trust-environment/mfa/frontend/.dev.vars

# Workers — set a distinct non-blank WORKER_SECRET_KEY in each file before first Host start
cp infrastructure/cloudflare/zero-trust-environment/human-identity/worker/.dev.vars.example \
  infrastructure/cloudflare/zero-trust-environment/human-identity/worker/.dev.vars
cp infrastructure/cloudflare/zero-trust-environment/mfa/worker/.dev.vars.example \
  infrastructure/cloudflare/zero-trust-environment/mfa/worker/.dev.vars
cp infrastructure/cloudflare/zero-trust-environment/machine-identity/worker/.dev.vars.example \
  infrastructure/cloudflare/zero-trust-environment/machine-identity/worker/.dev.vars
```

Fill secrets before first start (`Resend__*`, distinct non-blank `WORKER_SECRET_KEY` in each worker `.dev.vars`, Postgres password).

### Migrate the database

The Host does **not** auto-migrate. After Postgres is healthy:

```sh
docker compose -f docker-compose.dev.yml up -d postgres
docker compose -f docker-compose.dev.yml run --rm backend \
  dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- migrate --confirm-dev-migrate
```

## Start / stop

```sh
./scripts/run-on-development.sh            # macOS / Linux
scripts\run-on-development.cmd             # Windows
# equivalent:
docker compose -f docker-compose.dev.yml up --build

# Single service:
docker compose -f docker-compose.dev.yml up --build backend

# Detached:
./scripts/run-on-development.sh -d

docker compose -f docker-compose.dev.yml down
```

`down` keeps named volumes (Postgres data, ClamAV signatures, node_modules caches).

## Logs

```sh
docker compose -f docker-compose.dev.yml logs -f
docker compose -f docker-compose.dev.yml logs -f backend
```

Host-side URL poll (same ports as native):

```sh
SKIP_WAIT=1 ./scripts/dev-status.sh
```

## Service URLs (browser / host)

| Service | URL |
|---|---|
| Backend (.NET) | http://localhost:8080 |
| Human-identity frontend | http://localhost:3000 |
| MFA frontend | http://localhost:3001 |
| Internal frontend | http://localhost:3002 |
| Human-identity worker | http://localhost:8787 |
| MFA worker | http://localhost:8788 |
| Machine-identity worker | http://localhost:8789 |
| Postgres (host tools) | localhost:5433 |
| ClamAV | localhost:3310 |

## Rebuild when dependencies change

After editing `package.json` / lockfiles or .NET project references:

```sh
docker compose -f docker-compose.dev.yml build --no-cache
docker compose -f docker-compose.dev.yml up
```

To refresh a single Node service's `node_modules` volume:

```sh
docker compose -f docker-compose.dev.yml run --rm frontend npm ci
# or remove the volume and let the entrypoint re-seed from the image:
docker volume rm asquare-dev_frontend_node_modules
```

## Environment notes

| Concern | Behavior |
|---|---|
| Browser-facing URLs | Stay `http://localhost:…` (`NEXT_PUBLIC_*`, `Identity__*Origin`) |
| Worker → Host | Compose forces `BACKEND_BASE_URL=http://backend:8080` (does not rewrite your host `.dev.vars`) |
| Next `/api` rewrites | `HUMAN_IDENTITY_API_REWRITE_URL` / `MFA_API_REWRITE_URL` point at Compose worker DNS |
| Backend → Postgres | Entrypoint sets `Host=postgres;Port=5432` from `docker/infrastructure/postgres/.env` |
| Backend → ClamAV | `FileStorage__Scanner__Host=clamav` |
| Secrets | Never baked into images; use bind-mounted `.env` / `.dev.vars` |

## Troubleshooting

- **Port already in use** — stop anything on 8080/3000–3002/8787–8789/5433/3310 (`docker compose -f docker-compose.dev.yml down` if a previous stack is still up).
- **Hot reload not picking up edits** — polling is enabled (`WATCHPACK_POLLING` / `DOTNET_USE_POLLING_FILE_WATCHER`). Ensure the file is under a bind-mounted path.
- **ClamAV slow / uploads 503** — first start downloads signatures (minutes). Image is `linux/amd64` (emulated on Apple Silicon). Uploads fail closed until clamd is ready.
- **Worker 401 to Host** — set distinct non-blank `WORKER_SECRET_KEY` in each worker `.dev.vars`, then restart `backend` so it re-seeds.
- **Wrangler / Node** — workers require Node ≥ 22 (each worker's `docker/Dockerfile.dev` uses Node 22).

## Intentionally outside this stack

- ASquare Main Website (`ASquare-Main-Website`)
- Cloudflare tunnel / production Dockerfiles (see each project's own `docker/Dockerfile` and `infrastructure/cloudflare/tunnel/`)
- pgAdmin (still available via `docker/infrastructure/postgres` `--profile pgadmin`)
