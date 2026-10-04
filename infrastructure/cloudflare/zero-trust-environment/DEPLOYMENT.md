# Zero-trust Cloudflare deployment

Private Workers (`workers_dev: false`, no `routes` / `custom_domains`) plus one public [`edge-gateway/`](edge-gateway/) Worker with Service Bindings and zone routes for Human Identity and MFA. The ASP.NET Host and main internal frontend are exposed through Cloudflare Tunnel (`infrastructure/cloudflare/tunnel/`).

## Worker names and intended public hostnames

Each Worker declares its intended public hostname as Wrangler metadata (`INTENDED_PUBLIC_HOSTNAME` / `INTENDED_PUBLIC_HOSTNAMES`). Private Workers must **not** attach that hostname themselves; only the edge gateway owns the public DNS routes for identity/MFA.

| Service | Wrangler `name` | Intended public hostname |
| --- | --- | --- |
| Edge gateway (public) | `asquare-edge-gateway` | `human-identity.a-square.org`, `mfa.a-square.org` |
| Human Identity frontend | `asquare-human-identity-frontend` | `human-identity.a-square.org` |
| Human Identity API | `asquare-human-identity-api` | `human-identity.a-square.org` |
| MFA frontend | `asquare-mfa-frontend` | `mfa.a-square.org` |
| MFA API | `asquare-mfa-api` | `mfa.a-square.org` |
| Machine Identity API | `asquare-machine-identity-api` | *(private Service Binding only; no public hostname)* |
| .NET Host (Docker + Tunnel) | — | `api.a-square.org` via Cloudflare Tunnel |
| Main frontend (Docker + Tunnel) | — | `app.a-square.org` via Cloudflare Tunnel |

`api.a-square.org` and `app.a-square.org` are reserved for Cloudflare Tunnel. They must **not** be attached as Edge Gateway Worker routes.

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
| `MFA_FRONTEND_ORIGIN` | `https://mfa.a-square.org` (MFA API: HTTP fallback; it uses the `MFA_FRONTEND` Service Binding in production) |
| `MAIN_FRONTEND_URL` | `https://app.a-square.org` (Human Identity API: where a visitor with a valid session is sent from login, skipping login and MFA) |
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
