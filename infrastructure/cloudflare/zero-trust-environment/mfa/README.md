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

The Worker verifies the MFA-pending JWT locally with the backend public key. ASP.NET is not called during handoff; it remains the final authority when OTP completion is implemented.

Local origins:

- Human Identity frontend: `http://localhost:3000`
- MFA Worker public origin: `http://localhost:8788`
- MFA Next.js private upstream: `http://localhost:3001`

Activation enrollment uses `POST /enrollment/validate|setup|complete` on the MFA Worker. Set `BACKEND_BASE_URL` and a **distinct** `WORKER_SECRET_KEY` for `WORKER_NAME=mfa-worker`. Do not reuse the Human Identity worker secret.
