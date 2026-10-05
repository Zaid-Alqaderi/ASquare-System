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

## Express BFF handshake

### Local development

```text
Express BFF
  POST http://127.0.0.1:8789/machine-clients/authenticate
  Headers: X-Client-Id, X-Client-Secret
        ↓
Machine Identity Worker
  POST {BACKEND_BASE_URL}/internal-api/v1/machine-clients/authenticate
  Headers: Authorization: Bearer {WORKER_SECRET_KEY}, X-Client-Id, X-Client-Secret
        ↓
System Host → 200 { machineClientId, clientId, name }
```

### Production

```text
Express BFF
  POST https://api.a-square.org/machine-clients/authenticate
  Headers: X-Client-Id, X-Client-Secret
        ↓
asquare-edge-gateway (route: api.a-square.org/machine-clients*)
        ↓ Service Binding MACHINE_IDENTITY_API
asquare-machine-identity-api (private Worker)
  POST https://api.a-square.org/internal-api/v1/machine-clients/authenticate
        ↓
System Host (Tunnel) → 200 { machineClientId, clientId, name }
```

The Machine Identity Worker remains private (`workers_dev: false`, `preview_urls: false`, no Worker-owned routes). Public reachability is only the path-scoped gateway route on `api.a-square.org`; Tunnel continues to own all other paths on that hostname.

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

Production Express BFF:

```env
SYSTEM_API_BASE_URL=https://api.a-square.org
MACHINE_IDENTITY_BASE_URL=https://api.a-square.org
```

Local Host override: `SYSTEM_API_BASE_URL=http://127.0.0.1:8080`.
