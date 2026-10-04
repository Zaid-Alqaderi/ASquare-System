# MFA

Human MFA and authenticated-session establishment.

Eventually responsible for:

- TOTP verification
- recovery-code verification
- MFA enrollment
- session creation
- refresh-token lifecycle
- Human JWT issuance
- human signing keys

## Continue from Human Identity

`POST /api/handoff` transfers verified MFA-pending state into an HttpOnly Worker cookie.

The browser then opens the MFA Frontend at `/challenge` (routed by the edge gateway). The Worker no longer proxies UI.

The MFA-pending proof is opaque: the Worker never parses it and holds no key. It asks ASP.NET to validate it (`POST /internal-api/v1/mfa/pending-proofs/validate`), and ASP.NET is the final authority: it re-validates the proof, verifies the TOTP or recovery code, and creates the session. See `docs/security/mfa-pending-proof.md`.

Local origins:

- Human Identity frontend: `http://localhost:3000`
- MFA API Worker: `http://localhost:8788`
- MFA frontend: `http://localhost:3001`
- Main internal frontend: `http://localhost:3002`

After `POST /api/mfa/challenges/complete` succeeds, the MFA frontend posts the Identity-issued access and refresh tokens to the Host (`POST /api/v1/session/establish`) and then navigates to the main frontend. Access Portal is not in this path yet.

Activation enrollment uses `POST /api/enrollment/validate|setup|complete` on the MFA Worker. Local source of truth is `worker/.dev.vars` (`BACKEND_BASE_URL`, `WORKER_NAME`, `WORKER_SECRET_KEY`, origins). Do not reuse the Human Identity worker secret.

## Cloudflare deploy

This API Worker deploys as private Worker `asquare-mfa-api` (`workers_dev: false`, `preview_urls: false`, no routes, no Service Bindings to the frontend). Public traffic arrives via `asquare-edge-gateway` Service Bindings only.

```bash
cd infrastructure/cloudflare/zero-trust-environment/mfa/worker
npx wrangler secret put WORKER_SECRET_KEY
npm run deploy
```
