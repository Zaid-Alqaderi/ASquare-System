# Machine Identity

Machine-to-machine authentication for external callers (e.g. Main Website Express BFF).

## Local ports

| Process | Port |
| --- | --- |
| System Host | `8080` (tunnel hostname `https://api.a-square.org`) |
| Machine Identity Worker | `8789` |
| Express BFF (`apps/api`) | `4000` |
| Next.js (`apps/web`) | `3000` |

`apps/web` (public website, separate repo) and the Human Identity frontend both default to `3000`. Run only one of them at a time, or start one on another port.

## Express BFF handshake (current)

```text
Express BFF
  POST {MACHINE_IDENTITY_BASE_URL}/machine-clients/authenticate
  Headers: X-Client-Id, X-Client-Secret
        ↓
Machine Identity Worker
  POST {BACKEND_BASE_URL}/internal-api/v1/machine-clients/authenticate
  Headers: Authorization: Bearer {WORKER_SECRET_KEY}, X-Client-Id, X-Client-Secret
        ↓
System Host → 200 { machineClientId, clientId, name }
```

Express then calls System Host public website **GETs** on `SYSTEM_API_BASE_URL` (e.g. `https://api.a-square.org`) without a bearer. Those GETs remain allowlisted on Host for this phase. Machine JWT issuance is future work.

**Do not** put `WORKER_SECRET_KEY` in Express. Only the Machine Identity Worker holds the worker secret.

## Website BFF machine client (dev seed)

System Host (Development) seeds `main-website-api` from
`IdentityWebsiteBffMachineClientSeeder` (hardcoded local secret, same pattern as employee seed).

Express `apps/api` `.env` must use the same id/secret pair:

```env
PORT=4000
SYSTEM_API_BASE_URL=https://api.a-square.org
MACHINE_IDENTITY_BASE_URL=http://127.0.0.1:8789
MACHINE_CLIENT_ID=main-website-api
MACHINE_CLIENT_SECRET=<same as IdentityWebsiteBffMachineClientSeeder.DefaultClientSecret>
```

Local Host override: `SYSTEM_API_BASE_URL=http://127.0.0.1:8080`.

## Open question: production reachability (unresolved, recorded 2026-10-05)

`wrangler.jsonc` and `../DEPLOYMENT.md` both state this Worker is "private Service Binding only; no public hostname" — correct for a caller that is itself a Cloudflare Worker. But the Express BFF handshake documented above is the Worker's only real caller, and the Main Website's Express BFF is a plain Node process outside Cloudflare, not a Worker — it structurally cannot use a Service Binding (those only resolve Worker-to-Worker within the same Cloudflare account). In local development this is masked by `MACHINE_IDENTITY_BASE_URL=http://127.0.0.1:8789` (wrangler's local dev HTTP port), but there is no production equivalent: this Worker has no `routes`/`custom_domains`, the edge gateway's `MACHINE_IDENTITY_API` Service Binding is declared but never wired into its routing logic, and no document in this repository states a production value for `MACHINE_IDENTITY_BASE_URL`.

**As configured today, the Express BFF cannot reach this Worker in production.**

This was not implemented as part of the production-readiness fixes in `docs/reviews/PRODUCTION_DEPLOYMENT_READINESS_AUDIT.md` (Blocker 12) because resolving it requires a product/domain decision this repository does not make, not a config change:

- Give this Worker its own public route/custom domain — which makes it a fifth public hostname, with its own CORS/authentication story for a non-browser caller, contradicting the "no additional public domain" intent recorded elsewhere.
- Or front it with the public `asquare-edge-gateway` Worker (wiring the already-declared `MACHINE_IDENTITY_API` binding into `edge-gateway/src/routing/handle-request.ts`) under a path on an existing public hostname — but the gateway currently only knows how to route browser traffic for `human-identity`/`mfa`, and a machine-to-machine credential endpoint on a human-facing hostname needs its own review.
- Or confirm the Express BFF integration described above is no longer the intended production path, and update this README and `DEPLOYMENT.md` accordingly.

Affected files if a direction is chosen: `infrastructure/cloudflare/zero-trust-environment/machine-identity/worker/wrangler.jsonc` (routes), `infrastructure/cloudflare/zero-trust-environment/edge-gateway/src/routing/handle-request.ts` and `wrangler.jsonc` (binding wiring), `infrastructure/cloudflare/zero-trust-environment/DEPLOYMENT.md` (hostname table), and this file. No architecture change has been made here.
