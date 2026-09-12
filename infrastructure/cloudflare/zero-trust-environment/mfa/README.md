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

`GET /challenge` is the actual browser navigation to the MFA application. The Worker re-checks the cookie, then proxies the Next.js UI. Invalid or missing state redirects to Human Identity login.

The Worker verifies the MFA-pending JWT locally with the backend public key. ASP.NET is the final authority: it re-validates the proof, verifies the TOTP or recovery code, and creates the session.

Local origins:

- Human Identity frontend: `http://localhost:3000`
- MFA Worker public origin: `http://localhost:8788`
- MFA Next.js private upstream: `http://localhost:3001`
- Main internal frontend: `http://localhost:3002`

After `POST /mfa/challenges/complete` succeeds, the MFA frontend posts the Identity-issued access and refresh tokens to the Host (`POST /api/v1/session/establish`) and then navigates to the main frontend. Access Portal is not in this path yet.

Activation enrollment uses `POST /enrollment/validate|setup|complete` on the MFA Worker. Local source of truth is `worker/.env` (`BACKEND_BASE_URL`, `WORKER_NAME`, `WORKER_SECRET_KEY`). Wrangler `.dev.vars` is not used. Do not reuse the Human Identity worker secret.
