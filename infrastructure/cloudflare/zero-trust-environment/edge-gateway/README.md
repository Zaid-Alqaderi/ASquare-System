# Edge gateway

Public Cloudflare Worker that terminates browser and API traffic for the zero-trust identity stack. All Human Identity, MFA, and Machine Identity Workers are private (`workers_dev: false`, no routes); this gateway forwards requests through Service Bindings based on the `Host` header and path.

## Public hostnames

| Host | Role |
| --- | --- |
| `human-identity.a-square.org` | Human Identity UI + API (path-split) |
| `mfa.a-square.org` | MFA UI + API (path-split) |
| `api.a-square.org` | Machine Identity API |
| `app.a-square.org` | Main application (stub until main app is wired) |

DNS for these names must point at Cloudflare; only this Worker has `routes` for the zone.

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
- MFA API: `HUMAN_IDENTITY_FRONTEND_ORIGIN`, `HUMAN_IDENTITY_LOGIN_URL`, `MFA_FRONTEND_ORIGIN`, `MAIN_FRONTEND_URL`, plus secrets (`MFA_PENDING_PUBLIC_KEY`, backend URLs, worker secret)
- Frontends (build-time): `NEXT_PUBLIC_HUMAN_IDENTITY_API_URL`, `NEXT_PUBLIC_MFA_WORKER_URL`, `NEXT_PUBLIC_MFA_FRONTEND_URL`, `NEXT_PUBLIC_MFA_API_URL` — all should use the public gateway hostnames above, not `*.workers.dev`.

Local development uses `wrangler dev` (no `env.local`) and `npm run dev` on the Next.js apps with localhost URLs from each component’s `.env.example` / `.dev.vars`.
