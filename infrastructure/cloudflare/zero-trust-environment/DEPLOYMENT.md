# Zero-trust Cloudflare deployment

Private Workers (`workers_dev: false`, no `routes` / `custom_domains`) plus one public [`edge-gateway/`](edge-gateway/) Worker with Service Bindings and zone routes for Human Identity, MFA, and Machine Identity path traffic. The ASP.NET Host and main internal frontend are exposed through Cloudflare Tunnel (`infrastructure/cloudflare/tunnel/`).

## Worker names and intended public hostnames

Each Worker declares its intended public hostname as Wrangler metadata (`INTENDED_PUBLIC_HOSTNAME` / `INTENDED_PUBLIC_HOSTNAMES`). Private Workers must **not** attach that hostname themselves; only the edge gateway owns the public DNS routes for identity/MFA/Machine Identity.

| Service | Wrangler `name` | Intended public hostname |
| --- | --- | --- |
| Edge gateway (public) | `asquare-edge-gateway` | `human-identity.a-square.org`, `mfa.a-square.org`, `api.a-square.org/machine-clients*` |
| Human Identity frontend | `asquare-human-identity-frontend` | `human-identity.a-square.org` |
| Human Identity API | `asquare-human-identity-api` | `human-identity.a-square.org` |
| MFA frontend | `asquare-mfa-frontend` | `mfa.a-square.org` |
| MFA API | `asquare-mfa-api` | `mfa.a-square.org` |
| Machine Identity API | `asquare-machine-identity-api` | `api.a-square.org` (path `/machine-clients*` only, via gateway Service Binding) |
| .NET Host (Docker + Tunnel) | — | `api.a-square.org` via Cloudflare Tunnel (all paths except `/machine-clients*`) |
| Main frontend (Docker + Tunnel) | — | `app.a-square.org` via Cloudflare Tunnel |

`app.a-square.org` is reserved for Cloudflare Tunnel and must **not** be attached as an Edge Gateway Worker route.

`api.a-square.org` is **path-shared**: Tunnel owns Host/API traffic; the edge gateway owns only `api.a-square.org/machine-clients` and `api.a-square.org/machine-clients/*` (Worker routes take precedence over Tunnel for those paths). Machine Identity remains a private Worker (`workers_dev: false`, no Worker-owned public hostname); callers reach it through the gateway Service Binding.

Production Machine Identity flow:

```text
Express BFF
  POST https://api.a-square.org/machine-clients/authenticate
        ↓
asquare-edge-gateway (route match)
        ↓ Service Binding MACHINE_IDENTITY_API
asquare-machine-identity-api
        ↓ HTTPS + worker bearer
.NET Host (BACKEND_BASE_URL / Tunnel)
```

## Production URLs

Use these in Cloudflare dashboard / CI Worker vars and frontend `NEXT_PUBLIC_*` build variables — never `*.workers.dev` for identity APIs. Do **not** commit secrets or environment-specific URLs in `wrangler.jsonc`; put local values in each Worker’s `.dev.vars` (see `.dev.vars.example`).

| Variable / setting | Production value |
| --- | --- |
| `NEXT_PUBLIC_HUMAN_IDENTITY_API_URL` | `https://human-identity.a-square.org` |
| `NEXT_PUBLIC_MFA_WORKER_URL` | `https://mfa.a-square.org` |
| `NEXT_PUBLIC_MFA_FRONTEND_URL` | `https://mfa.a-square.org` |
| `NEXT_PUBLIC_MFA_API_URL` | `https://mfa.a-square.org` |
| `NEXT_PUBLIC_INTERNAL_API_URL` | `https://api.a-square.org` |
| `NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL` | `https://human-identity.a-square.org/login` |
| `NEXT_PUBLIC_MAIN_FRONTEND_URL` | `https://app.a-square.org` |
| `HUMAN_IDENTITY_FRONTEND_ORIGIN` | `https://human-identity.a-square.org` |
| `HUMAN_IDENTITY_LOGIN_URL` | `https://human-identity.a-square.org/login` |
| `MFA_FRONTEND_ORIGIN` | `https://mfa.a-square.org` (MFA API CORS / redirects; MFA API has no frontend Service Binding) |
| `MAIN_FRONTEND_URL` | `https://app.a-square.org` (Human Identity API: where a visitor with a valid session is sent from login, skipping login and MFA) |
| `MACHINE_IDENTITY_BASE_URL` | `https://api.a-square.org` (Express BFF → gateway `/machine-clients*`; local dev still uses `http://127.0.0.1:8789`) |
| Host `Identity__InternalFrontendOrigin` | `https://app.a-square.org` |
| Host `Identity__MfaFrontendOrigin` | `https://mfa.a-square.org` |
| Workers `BACKEND_BASE_URL` | `https://api.a-square.org` |

`wrangler.jsonc` may only keep non-secret metadata such as `INTENDED_PUBLIC_HOSTNAME`. **Workers use `.dev.vars` only** for local secrets and origins (see each Worker’s `.dev.vars.example`). Do not use a parallel `.env` for Workers.

## Deploy order

1. Deploy private Workers: HI FE/API → MFA FE/API → machine-identity
2. Deploy `asquare-edge-gateway` (bindings require targets)
3. Start Tunnel Compose (`asquare-backend` + `asquare-frontend` + `cloudflared`) with dashboard ingress for `api` and `app`

## Local commands

| Component | Dev |
| --- | --- |
| Full local stack | `docker compose -f docker-compose.dev.yml up --build` (repo root) |
| API Workers | `npm run dev` in each `*/worker` |
| Next frontends | `npm run dev` (ports 3000 / 3001 / 3002) |
| Frontends (Worker build) | `npm run dev:vinext` / `npm run deploy` |
| Edge gateway | `npm run dev` in `edge-gateway/` |
