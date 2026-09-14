# Zero-trust Cloudflare deployment

Private Workers (`workers_dev: false`, no `routes` / `custom_domains`) plus one public [`edge-gateway/`](edge-gateway/) Worker with Service Bindings and zone routes.

## Worker names and intended public hostnames

Each Worker declares its intended public hostname as Wrangler metadata (`INTENDED_PUBLIC_HOSTNAME` / `INTENDED_PUBLIC_HOSTNAMES`). Private Workers must **not** attach that hostname themselves; only the edge gateway owns the public DNS routes.

| Service | Wrangler `name` | Intended public hostname |
| --- | --- | --- |
| Edge gateway (public) | `asquare-edge-gateway` | `app.a-square.org`, `human-identity.a-square.org`, `mfa.a-square.org` |
| Human Identity frontend | `asquare-human-identity-frontend` | `human-identity.a-square.org` |
| Human Identity API | `asquare-human-identity-api` | `human-identity.a-square.org` |
| MFA frontend | `asquare-mfa-frontend` | `mfa.a-square.org` |
| MFA API | `asquare-mfa-api` | `mfa.a-square.org` |
| Machine Identity API | `asquare-machine-identity-api` | *(private Service Binding only; no public hostname)* |
| .NET Host (Docker + Tunnel) | — | `api.a-square.org` via Cloudflare Tunnel (`infrastructure/cloudflare/tunnel/`) |

`api.a-square.org` is reserved for the ASP.NET Host through Cloudflare Tunnel. It must **not** be attached as an Edge Gateway Worker route.

## Production URLs (via gateway)

Use these in Cloudflare dashboard / CI Worker vars and frontend `NEXT_PUBLIC_*` build variables — never `*.workers.dev` for identity APIs. Do **not** commit secrets or environment-specific URLs in `wrangler.jsonc`; put local values in each Worker’s `.dev.vars` (see `.dev.vars.example`).

| Variable / setting | Production value |
| --- | --- |
| `NEXT_PUBLIC_HUMAN_IDENTITY_API_URL` | `https://human-identity.a-square.org` |
| `NEXT_PUBLIC_MFA_WORKER_URL` | `https://mfa.a-square.org` |
| `NEXT_PUBLIC_MFA_FRONTEND_URL` | `https://mfa.a-square.org` |
| `NEXT_PUBLIC_MFA_API_URL` | `https://mfa.a-square.org` |
| `HUMAN_IDENTITY_FRONTEND_ORIGIN` | `https://human-identity.a-square.org` |
| `HUMAN_IDENTITY_LOGIN_URL` | `https://human-identity.a-square.org/login` |
| `MFA_WORKER_ORIGIN` | `https://mfa.a-square.org` |
| `MFA_FRONTEND_ORIGIN` | `https://mfa.a-square.org` (HTTP fallback; MFA API uses `MFA_FRONTEND` Service Binding in production) |
| `MAIN_FRONTEND_URL` | `https://app.a-square.org` |

`wrangler.jsonc` may only keep non-secret metadata such as `INTENDED_PUBLIC_HOSTNAME`. **Workers use `.dev.vars` only** for local secrets and origins (see each Worker’s `.dev.vars.example`). Do not use a parallel `.env` for Workers.

## Local commands

| Component | Dev |
| --- | --- |
| API Workers | `npm run dev` → `wrangler dev --env local` |
| Next frontends | `npm run dev` (ports 3000 / 3001) |
| Frontends (Worker build) | `npm run dev:vinext` / `npm run deploy` |
| Edge gateway | `npm run dev` in `edge-gateway/` |
