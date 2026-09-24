# Edge gateway

Public Cloudflare Worker that terminates browser and API traffic for Human Identity and MFA. Private Workers (`workers_dev: false`, no routes) receive traffic only through Service Bindings based on the `Host` header and path.

## Public hostnames (this Worker)

| Host | Role |
| --- | --- |
| `human-identity.a-square.org` | Human Identity UI + API (path-split) |
| `mfa.a-square.org` | MFA UI + API (path-split) |

DNS for these names must point at Cloudflare; only this Worker has `routes` for those hostnames.

## Tunnel-owned hostnames (not this Worker)

| Host | Owner |
| --- | --- |
| `api.a-square.org` | Cloudflare Tunnel → ASP.NET Host (`asquare-backend:8080`) |
| `app.a-square.org` | Cloudflare Tunnel → main Next frontend (`asquare-frontend:3002`) |

Machine Identity (`asquare-machine-identity-api`) stays private (Service Binding for the website BFF). It has no public hostname.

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

- Human Identity API: `HUMAN_IDENTITY_FRONTEND_ORIGIN=https://human-identity.a-square.org`, `MFA_WORKER_ORIGIN=https://mfa.a-square.org`
- MFA API: `HUMAN_IDENTITY_FRONTEND_ORIGIN`, `HUMAN_IDENTITY_LOGIN_URL`, `MFA_FRONTEND_ORIGIN`, `MAIN_FRONTEND_URL=https://app.a-square.org`, plus secrets (`MFA_PENDING_PUBLIC_KEY`, backend URLs, worker secret)
- Frontends (build-time): `NEXT_PUBLIC_HUMAN_IDENTITY_API_URL`, `NEXT_PUBLIC_MFA_WORKER_URL`, `NEXT_PUBLIC_MFA_FRONTEND_URL`, `NEXT_PUBLIC_MFA_API_URL` — all should use the public gateway hostnames above, not `*.workers.dev`.

Local development uses `wrangler dev` and `npm run dev` on the Next.js apps with localhost URLs from each component’s `.env.example` / `.dev.vars`.
