# Cloudflare Tunnel → .NET Host

Infrastructure for exposing the ASP.NET Internal System Host at
`https://api.a-square.org` through a **remotely managed** Cloudflare Tunnel.

```text
Cloudflare (api.a-square.org)
        ↓
Cloudflare Tunnel
        ↓
cloudflared container
        ↓  Docker network `asquare-internal`
asquare-backend:8080
        ↓
.NET Host (src/A.Square.InternalSystem.Host)
```

`api.a-square.org` belongs to this Tunnel and the .NET backend.
It is **not** routed through the Edge Gateway.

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

Use the Docker **service name** `asquare-backend`, not `localhost`. Cloudflare’s
UI catch-all remains the platform default; only this public hostname should
point at the Host.

## Files

| Path | Purpose |
| --- | --- |
| `docker-compose.yml` | `asquare-backend` + `cloudflared` on `asquare-internal` |
| `docker-compose.local.yml` | Optional host port `8080` for local debugging |
| `.env.example` | Safe placeholders (`TUNNEL_TOKEN`, DB, etc.) |
| `.gitignore` | Ignores `.env`, credentials, local config |

Host image build:

| Path | Purpose |
| --- | --- |
| `src/A.Square.InternalSystem.Host/Dockerfile` | Multi-stage .NET 10 image, listens on `0.0.0.0:8080` |
| `.dockerignore` (repo root) | Keeps build context small / secret-free |

## Prerequisites for `asquare-backend`

The container will not stay healthy without:

1. **PostgreSQL** reachable via `ConnectionStrings__InternalDatabase`
2. **`MACHINE_CLIENT_SECRET_PEPPER`** (machine-client hashing)
3. **MFA pending signing key** — set `MFA_PENDING_PRIVATE_KEY` (PEM) or mount
   `keys/mfa-pending-proof-private.pem` (and public) where the Host can discover
   them under `keys/` relative to the process working directory
4. **Resend** settings if email features are used
5. Correct **Identity__\*** public origins for activation / password-reset links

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
docker compose logs -f asquare-backend cloudflared
```

Stop:

```bash
docker compose down
```

## Validate ingress (CLI, optional)

If you install `cloudflared` on the host and use a *locally* managed config for
experiments, you can run `cloudflared tunnel ingress validate`. With the
token-based model used here, validate the Public Hostname in the Zero Trust
dashboard instead (service must be `http://asquare-backend:8080`).

## Cloudflare Dashboard steps

1. Zero Trust → **Networks** → **Tunnels** → **Create a tunnel**
2. Choose **Cloudflared**
3. Name it (for example `asquare-api`)
4. Copy the **tunnel token** into `infrastructure/cloudflare/tunnel/.env` as `TUNNEL_TOKEN=`
5. Under **Public Hostname**:
   - Subdomain / domain: `api` on `a-square.org` → `api.a-square.org`
   - Type: HTTP
   - URL: `http://asquare-backend:8080`
6. Save. Ensure DNS for `api.a-square.org` is the CNAME Cloudflare creates to the tunnel (do not point this hostname at the Edge Gateway Worker)
7. Start Compose so `cloudflared` can connect with the token

## Security notes

- Do not commit `.env`, tunnel tokens, or PEM private keys
- Do not publish `asquare-backend` port `8080` on the public host in production
- Workers call `https://api.a-square.org` (Tunnel), not a `workers.dev` Host URL
