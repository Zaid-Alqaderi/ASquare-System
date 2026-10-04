# Cloudflare Tunnel → Host + main frontend

Infrastructure for exposing the ASP.NET Internal System Host at
`https://api.a-square.org` and the main Next.js frontend at
`https://app.a-square.org` through a **remotely managed** Cloudflare Tunnel.

```text
Cloudflare (api.a-square.org / app.a-square.org)
        ↓
Cloudflare Tunnel
        ↓
cloudflared container
        ↓  Docker network `asquare-internal`
asquare-backend:8080  →  .NET Host
asquare-frontend:3002 →  main Next.js app (frontend/)
```

These hostnames belong to this Tunnel. They are **not** routed through the Edge Gateway
(`human-identity.a-square.org` / `mfa.a-square.org` are Edge Gateway only).

## Why there is no `config.yml`

Production uses a **Tunnel token** (`TUNNEL_TOKEN`) from the Cloudflare Zero Trust
dashboard. With a remotely managed tunnel:

- Ingress (hostname → origin) is configured in the dashboard
- `cloudflared tunnel run` authenticates with the token
- A checked-in `config.yml` + credentials JSON would be redundant and riskier

Locally managed tunnels (`config.yml` + UUID credentials file) are **not** used here.

### Dashboard ingress (required)

| Public hostname | Service (origin) |
| --- | --- |
| `api.a-square.org` | `http://asquare-backend:8080` |
| `app.a-square.org` | `http://asquare-frontend:3002` |

Use the Docker **service names**, not `localhost`. Cloudflare’s UI catch-all remains
the platform default; only these public hostnames should point at Tunnel origins.

## Files

| Path | Purpose |
| --- | --- |
| `docker-compose.yml` | `asquare-backend` + `asquare-frontend` + `cloudflared` |
| `docker-compose.local.yml` | Optional host port `8080` for local debugging |
| `.env.example` | Safe placeholders (`TUNNEL_TOKEN`, DB, Identity origins, frontend build args) |
| `.gitignore` | Ignores `.env`, credentials, local config |

Image builds:

| Path | Purpose |
| --- | --- |
| `src/A.Square.InternalSystem.Host/docker/Dockerfile` | Multi-stage .NET 10 image, listens on `0.0.0.0:8080` |
| `frontend/docker/Dockerfile` | Multi-stage Next.js image, listens on `0.0.0.0:3002` |
| `.dockerignore` (repo root, and `frontend/.dockerignore`) | Keeps build context small / secret-free |

## Prerequisites for `asquare-backend`

The container will not stay healthy without:

1. **PostgreSQL** reachable via `ConnectionStrings__InternalDatabase`
2. **`MACHINE_CLIENT_SECRET_PEPPER`** (machine-client hashing)
3. **Identity proof signing key** (human access token and activation, reset and enrollment proofs; the MFA login proof is opaque and unsigned) — set `MFA_PENDING_PRIVATE_KEY` (PEM) or mount
   `keys/mfa-pending-proof-private.pem` (and public) where the Host can discover
   them under `keys/` relative to the process working directory
4. **Resend** settings if email features are used
5. Correct **Identity__\*** public origins, including:
   - `Identity__InternalFrontendOrigin=https://app.a-square.org`
   - `Identity__MfaFrontendOrigin=https://mfa.a-square.org` (CORS for `session/establish`)

PostgreSQL is **not** started by this Compose file; point the connection string
at your existing database.

## Local setup

```bash
cd infrastructure/cloudflare/tunnel
cp .env.example .env
# Edit .env: TUNNEL_TOKEN, ConnectionStrings__InternalDatabase, MACHINE_CLIENT_SECRET_PEPPER, …
```

Validate Compose:

```bash
docker compose --env-file .env config
```

Build and start (no host port publish):

```bash
docker compose --env-file .env up --build -d
```

Optional local publish of the Host on the machine:

```bash
docker compose -f docker-compose.yml -f docker-compose.local.yml --env-file .env up --build -d
```

Logs:

```bash
docker compose logs -f asquare-backend asquare-frontend cloudflared
```

Stop:

```bash
docker compose down
```

## Validate ingress (CLI, optional)

If you install `cloudflared` on the host and use a *locally* managed config for
experiments, you can run `cloudflared tunnel ingress validate`. With the
token-based model used here, validate the Public Hostnames in the Zero Trust
dashboard instead.

## Cloudflare Dashboard steps

1. Zero Trust → **Networks** → **Tunnels** → **Create a tunnel** (or reuse existing)
2. Choose **Cloudflared**
3. Name it (for example `asquare-api`)
4. Copy the **tunnel token** into `infrastructure/cloudflare/tunnel/.env` as `TUNNEL_TOKEN=`
5. Under **Public Hostname**, add both:
   - `api` on `a-square.org` → `http://asquare-backend:8080`
   - `app` on `a-square.org` → `http://asquare-frontend:3002`
6. Save. Ensure DNS CNAMEs for `api` and `app` point at the tunnel (do **not** point
   these hostnames at the Edge Gateway Worker)
7. Start Compose so `cloudflared` can connect with the token

## Production Worker checklist (outside this Compose)

Deploy Workers before relying on login in production (see `../zero-trust-environment/DEPLOYMENT.md`):

1. HI FE/API → MFA FE/API → machine-identity → edge-gateway
2. Worker secrets: distinct `WORKER_SECRET_KEY`s, `BACKEND_BASE_URL=https://api.a-square.org`
3. Frontend build vars use gateway hostnames (`human-identity.a-square.org`, `mfa.a-square.org`)
4. Host workers seeded / registered with matching secrets in the database

## Security notes

- Do not commit `.env`, tunnel tokens, or PEM private keys
- Do not publish `asquare-backend` port `8080` or `asquare-frontend` port `3002` on the public host in production
- Workers call `https://api.a-square.org` (Tunnel), not a `workers.dev` Host URL
