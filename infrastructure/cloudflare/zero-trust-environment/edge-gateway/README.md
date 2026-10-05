# Edge gateway

Public Cloudflare Worker that terminates browser and API traffic for Human Identity, MFA, and Machine Identity path traffic. Private Workers (`workers_dev: false`, no routes) receive traffic only through Service Bindings based on the `Host` header and path.

## Public hostnames / paths (this Worker)

| Host / path | Role |
| --- | --- |
| `human-identity.a-square.org` | Human Identity UI + API (path-split) |
| `mfa.a-square.org` | MFA UI + API (path-split) |
| `api.a-square.org/machine-clients*` | Machine Identity API via `MACHINE_IDENTITY_API` Service Binding |

DNS for these names must point at Cloudflare; only this Worker has `routes` for the identity/MFA hostnames and the Machine Identity path patterns.

## Tunnel-owned hostnames

| Host | Owner |
| --- | --- |
| `api.a-square.org` (except `/machine-clients*`) | Cloudflare Tunnel → ASP.NET Host (`asquare-backend:8080`) |
| `app.a-square.org` | Cloudflare Tunnel → main Next frontend (`asquare-frontend:3002`) |

Machine Identity (`asquare-machine-identity-api`) stays a private Worker. Production callers use `MACHINE_IDENTITY_BASE_URL=https://api.a-square.org`; the gateway matches `/machine-clients*` and forwards through the Service Binding. The Worker itself has no `workers.dev` URL and no Worker-owned public hostname.

## Deploy order

1. `asquare-human-identity-frontend`, `asquare-human-identity-api`
2. `asquare-mfa-frontend`, `asquare-mfa-api`
3. `asquare-machine-identity-api`
4. `asquare-edge-gateway` (Service Bindings require targets to exist)

## Commands

```bash
npm install
npm run dev      # wrangler dev (no zone routes locally)
npm run deploy   # production routes on a-square.org
npm test
```

## Production environment variables (downstream Workers)

Set on each private Worker at deploy time (Wrangler vars/secrets), not on the gateway:

- Human Identity API: `HUMAN_IDENTITY_FRONTEND_ORIGIN=https://human-identity.a-square.org`, `MAIN_FRONTEND_URL=https://app.a-square.org`
- MFA API: `HUMAN_IDENTITY_FRONTEND_ORIGIN`, `HUMAN_IDENTITY_LOGIN_URL`, `MFA_FRONTEND_ORIGIN`, `MAIN_FRONTEND_URL=https://app.a-square.org`, plus secrets (backend URLs, worker secret). MFA API does **not** use a frontend Service Binding; `MFA_FRONTEND_ORIGIN` is the HTTP origin for CORS/redirects.
- Frontends (build-time): `NEXT_PUBLIC_HUMAN_IDENTITY_API_URL`, `NEXT_PUBLIC_MFA_WORKER_URL`, `NEXT_PUBLIC_MFA_FRONTEND_URL`, `NEXT_PUBLIC_MFA_API_URL` — all should use the public gateway hostnames above, not `*.workers.dev`.
- Express BFF (Main Website): `MACHINE_IDENTITY_BASE_URL=https://api.a-square.org`

Local development uses `wrangler dev` and `npm run dev` on the Next.js apps with localhost URLs from each component’s `.env.example` / `.dev.vars`.
