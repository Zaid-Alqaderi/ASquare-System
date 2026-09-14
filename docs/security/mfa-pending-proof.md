# MFA Pending Proof

Status: implemented for password verification, proof issuance, MFA-worker verification, and OTP completion.

This document is the audit record for the MFA-pending JWT: why it exists, who signs it, who must not verify it, who verifies it first, and who remains the final authority.

## 1. Architecture overview

Human login is split across four components:

- **Credential check + issuer (ASP.NET Identity backend):** verify email/password and account state; sign a short-lived RS256 JWT; return `{ mfaPendingProof }`.
- **Transport (Human Identity worker):** authenticate itself to the backend with a worker bearer secret; forward success or mapped errors to the login frontend; do not verify, decode, or inspect the JWT.
- **Browser (Human Identity frontend):** on `MFA_REQUIRED`, POST the proof to the MFA Worker `/api/handoff` with `Authorization: Bearer <mfaPendingProof>`, then `window.location.assign` to `GET /challenge`.
- **First verifier (MFA worker):** verify the JWT with the backend public key, set an HttpOnly `mfa_pending` cookie, and gate `GET /challenge`.
- **Final authority (ASP.NET Identity backend):** verify the JWT again, verify the OTP or recovery code, create the session, and issue a short-lived Human JWT plus opaque refresh token. Never trust only a worker.

The Identity worker holds `WORKER_SECRET_KEY` so it can call `/internal-api`. It does not read `keys/mfa-pending-proof-private.pem` or `keys/mfa-pending-proof-public.pem`. Cryptographic verification at the Identity worker would duplicate work already guaranteed by HTTPS between worker and backend, and it would put the public key on a component that is not the JWT audience.

`aud` is `mfa-worker`, not `human-identity-worker`, because the Identity worker is not a consumer of the token.

## 2. Sequence

```mermaid
sequenceDiagram
    participant Frontend
    participant IdentityWorker
    participant Backend
    participant MfaFrontend
    participant MfaWorker
    Frontend->>IdentityWorker: POST /api/auth/login email+password
    IdentityWorker->>Backend: POST /internal-api/v1/auth/verify-credentials Bearer worker
    Backend->>Backend: Verify password and account gate
    Backend->>Backend: Sign RS256 MFA-pending JWT
    Backend-->>IdentityWorker: 200 mfaPendingProof
    IdentityWorker-->>Frontend: 200 MFA_REQUIRED plus mfaPendingProof
    Frontend->>MfaWorker: POST /api/handoff Authorization Bearer proof
    MfaWorker-->>Frontend: 204 Set-Cookie mfa_pending
    Frontend->>MfaWorker: GET /challenge
    MfaFrontend->>MfaWorker: OTP plus mfaPendingProof
    MfaWorker->>MfaWorker: Verify JWT with public key
    MfaWorker->>Backend: POST /internal-api/v1/mfa/challenges/complete
    Backend->>Backend: Verify JWT then OTP
    Backend-->>MfaWorker: Session plus Human JWT and refresh token
    MfaFrontend->>Backend: POST /api/v1/session/establish
    Backend-->>MfaFrontend: Set-Cookie identity_access identity_refresh
    MfaFrontend->>MfaFrontend: Redirect to main frontend
```

This slice implements the path from frontend login through Identity worker to `verify-credentials` and back as `MFA_REQUIRED`.

Human Identity continue is now two steps on the MFA Worker public origin (different origin from the login app, same site in production under `a-square.org`): `POST /api/handoff` transfers the verified MFA-pending JWT into an HttpOnly cookie; `GET /challenge` is the browser navigation to the MFA application. `fetch` POST is not navigation. OTP completion posts `{ mfaPendingProof, code }` to `/internal-api/v1/mfa/challenges/complete`. After success, the MFA frontend establishes Host cookies and redirects to the main frontend. Access Portal is not inserted yet.

## 3. JWT structure

Header:

```json
{
  "alg": "RS256",
  "typ": "JWT"
}
```

Payload (illustrative):

```json
{
  "sub": "40000000-0000-0000-0000-000000000001",
  "purpose": "mfa-login",
  "iss": "identity-backend",
  "aud": "mfa-worker",
  "iat": 1770000000,
  "exp": 1770000300,
  "jti": "3f2c1a0b-4d5e-6789-abcd-ef0123456789"
}
```

The compact serialization of that payload is the `mfaPendingProof` string.

## 4. Claim descriptions

- `sub`: local `employee_id` (UUID). The only identity the proof carries.
- `purpose`: must equal `mfa-login`. Prevents reuse of this token for other Identity JWTs later.
- `iss`: `identity-backend`. Only the Identity module may mint this proof.
- `aud`: `mfa-worker`. The first intended consumer. The Identity worker is not the audience and must not validate audience.
- `iat`: issued-at, UTC.
- `exp`: `iat` plus five minutes (`IdentityDurations.MfaChallenge`).
- `jti`: unique id per issuance. Not persisted in this slice, so it does not yet provide single-use semantics.

The token must not contain password, email, roles, permissions, MFA secrets, recovery codes, or other confidential attributes.

Issuer, audience, and purpose are code constants shared by the backend issuer and validator. They are not environment variables, so worker and backend cannot drift by misconfiguration of those three values.

## 5. Why RS256 (asymmetric)

- The Identity worker and MFA worker must never possess the signing secret. HS256 would require sharing a HMAC secret with every verifier.
- ASP.NET signs with `keys/mfa-pending-proof-private.pem` and validates with `keys/mfa-pending-proof-public.pem`. The MFA worker later reads only the public file.
- RS256 (2048-bit) is the clean path on `Microsoft.IdentityModel.JsonWebTokens` today. Ed25519 is viable on .NET 10 and Workers; it is not used here to avoid a less common IdentityModel configuration for the first issuance.

## 6. Key files and environment

Backend key files (repo root, gitignored `*.pem`):

- `keys/mfa-pending-proof-private.pem`: PKCS#8 private key. Used to sign. Required for the Host.
- `keys/mfa-pending-proof-public.pem`: SubjectPublicKeyInfo public key. Used to validate on the backend, and later by the MFA worker. Required for the Host.

The Host walks ancestor directories from the process working directory and `AppContext.BaseDirectory` until it finds those relative paths. Automated tests may still inject a PEM through `MFA_PENDING_PRIVATE_KEY` so they do not depend on the local `keys/` files.

Backend process environment (not the JWT key):

- `WORKER_NAME` / `WORKER_SECRET_KEY`: existing worker authentication for `/internal-api`. Copied in Development from the Identity worker env file.

Identity worker (wrangler `.dev.vars` locally):

- `BACKEND_BASE_URL`: origin of the Host, for example `http://localhost:8080`. Read per request.
- `WORKER_SECRET_KEY`: bearer presented to `/internal-api`.
- No MFA pending PEM files.

MFA worker (later):

- Reads `keys/mfa-pending-proof-public.pem` (or a deployed copy of that public key only).

Generate a local pair:

```bash
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:2048 -out keys/mfa-pending-proof-private.pem
openssl pkey -in keys/mfa-pending-proof-private.pem -pubout -out keys/mfa-pending-proof-public.pem
```

Do not commit the PEM files. Do not copy the private key into the Identity worker.

## 7. Signing flow

1. Worker `POST /internal-api/v1/auth/verify-credentials` with `{ email, password }` and `Authorization: Bearer <worker secret>`.
2. `WorkerAuthenticationMiddleware` resolves an active worker by secret hash. Failure is `401` / `identity_unauthorized`.
3. `VerifyCredentialsHandler` validates input, loads the employee, applies the account gate and lockout policy, and verifies the password hash.
4. On success it always issues a proof (`Employee.MfaEnabled` does not gate this). `IMfaPendingProofIssuer.Issue(employeeId, now)` signs RS256 with the claims above.
5. HTTP maps the internal result to `{ "mfaPendingProof": "<jwt>" }` only. `employeeId` is not returned to the worker.

Failure uses ProblemDetails whose `title` is an `IdentityErrorCodes` value (`identity_invalid_credentials`, `identity_locked`, `identity_pending`, and so on).

## 8. Verification flow

### Identity worker (this slice)

Not a verifier. On HTTP 200 it checks only that `mfaPendingProof` is a non-empty string (JSON envelope). It does not parse JWT segments, check `exp`, or use a public key. A missing field is treated as transport failure (`UNAVAILABLE` → frontend `SERVER_ERROR`).

ProblemDetails `title` mapping:

- `identity_invalid_credentials` → `INVALID_CREDENTIALS`
- `identity_locked` → `ACCOUNT_LOCKED`
- `identity_pending`, `identity_suspended`, `identity_disabled`, `identity_offboarded` → `ACCOUNT_INACTIVE`
- `identity_unauthorized` or HTTP 5xx → `UNAVAILABLE`

Success response to the frontend:

```json
{
  "result": "MFA_REQUIRED",
  "mfaPendingProof": "<jwt>"
}
```

### MFA worker

Verify with the public key: signature, expiration, issuer `identity-backend`, audience `mfa-worker`, purpose `mfa-login`. Use a clock skew no greater than 30 seconds. Handoff stores that verified state in an HttpOnly cookie. OTP completion posts `{ mfaPendingProof, code }` to `/internal-api/v1/mfa/challenges/complete`. The worker does not mint Human JWTs.

### ASP.NET backend (final authority)

`IMfaPendingProofValidator.Validate(token, now)` repeats the same checks before TOTP or recovery-code verification. Completing OTP then creates `identity_employee_sessions`, returns an opaque refresh token, and issues a 15-minute Human JWT (`purpose=human_access`, `aud=internal-host`). A worker saying the proof is valid is not sufficient.

## 9. Expiration strategy

Lifetime is five minutes, matching `IdentityDurations.MfaChallenge`. That is a pending-MFA window, not a session.

IdentityModel’s default clock skew is five minutes. On a five-minute token that would approximately double lifetime. Backend validation sets clock skew to 30 seconds. The MFA worker must use the same bound.

`jti` is unique per issue but not stored. A stolen proof is replayable until `exp`.

## 10. Security considerations

- HTTPS between Identity worker and backend is what protects the proof in transit on that hop. JWT verification on the Identity worker would not add a new trust boundary.
- The frontend receives the proof in JSON and sends it to the MFA Worker `/api/handoff` as `Authorization: Bearer <proof>`. Do not put the proof in the URL. HTTPS on the MFA origin is required. Access logs that record Authorization headers can still leak proofs; that is an MFA-Worker concern.
- Private key compromise lets an attacker mint proofs for any `sub`. Rotate by replacing both files under `keys/` together. Outstanding proofs die at `exp`.
- Worker bearer compromise lets an attacker call `verify-credentials` and obtain proofs for guessed passwords; it does not let them sign arbitrary JWTs.
- `ILogin` / `LoginHandler` no longer creates a session after password success. Session creation stays on the MFA-complete path.
- `AUTHENTICATION_HANDOFF_CONTRACT.md` covers Cloudflare Access → local employee resolution and forbids storing provider secrets. This JWT is an Identity-module signing key for a pending-MFA step, not an external IdP secret. Password hashes remain in Identity tables as before.

## 11. Future improvements

- Persist `jti` (database or Redis) and reject replays so a proof is single-use.
- Bind the proof to the MFA challenge row after enrollment/challenge APIs exist.
- Insert Access Portal between MFA success and the main frontend; replace the temporary Host Human JWT accessor with Cloudflare Access.
- Enrollment vs challenge for employees with `MfaEnabled = false` (including the seeded `a2mby@a-square.org` user). Password success still issues a proof; the MFA frontend must later decide enroll vs challenge.
- Consider Ed25519 if library support is standardized across Host and Workers.

## 12. Files modified

- `docs/security/mfa-pending-proof.md` (this file)
- `docs` / human-identity README
- `.env.example`
- `Directory.Packages.props`
- Identity Application ports, constants, `VerifyCredentialsHandler`, `LoginHandler`
- Identity Infrastructure RSA issuer/validator and DI
- Identity API `AuthenticationController`, `IdentityHttp`, `VerifyCredentialsResponse`
- Host is unchanged except env example consumption via existing `LocalDotEnv`
- Functional and PostgreSQL tests
- Human Identity worker mapping, config, responses, `.dev.vars.example`, tests

## 13. Public APIs changed

`POST /internal-api/v1/auth/verify-credentials`

- Success 200 body was `{ employeeId, mfaRequired }`.
- Success 200 body is now `{ mfaPendingProof }`.
- Failures remain ProblemDetails with `title` equal to Identity error codes.

`POST /api/auth/login` on the Identity worker

- Success 200 body is `{ result: "MFA_REQUIRED", mfaPendingProof }`.
- It no longer returns `{ result: "SUCCESS" }`.

Frontend `login.service.ts` / `parseLoginResponse` are unchanged; they already require `MFA_REQUIRED` plus proof.

## 14. Example requests and responses

Worker → backend, valid password:

```http
POST /internal-api/v1/auth/verify-credentials
Authorization: Bearer <worker-secret>
Content-Type: application/json

{"email":"a2mby@a-square.org","password":"12345678"}
```

```http
HTTP/1.1 200 OK
Content-Type: application/json

{"mfaPendingProof":"eyJhbGciOiJSUzI1NiIsInR5cCI6IkpXVCJ9..."}
```

Worker → frontend:

```http
HTTP/1.1 200 OK
Content-Type: application/json

{"result":"MFA_REQUIRED","mfaPendingProof":"eyJhbGciOiJSUzI1NiIsInR5cCI6IkpXVCJ9..."}
```

Invalid password (backend):

```http
HTTP/1.1 401 Unauthorized
Content-Type: application/problem+json

{"title":"identity_invalid_credentials","status":401,"detail":"Email or password is incorrect."}
```

Identity worker maps that to:

```json
{"result":"INVALID_CREDENTIALS","message":"Invalid email or password."}
```

## 15. Design decisions

1. **Identity worker does not verify the JWT.** The token arrives from the backend over HTTPS. Verification belongs to the audience (MFA worker) and to the issuer (backend) before session creation.
2. **Audience is `mfa-worker`.** Putting `human-identity-worker` in `aud` would describe a consumer that is forbidden from consuming the token.
3. **Backend still has a validator in this slice.** OTP HTTP is later, but issuance without a tested validation contract would be unverifiable. Tests cover claims, wrong audience, wrong purpose, expiry, bad signature, and 30-second skew.
4. **Always issue a proof after a valid password.** MFA is always required at this boundary. `Employee.MfaEnabled` is not a login gate.
5. **Do not call `ILogin` from HTTP.** That handler previously created sessions when MFA was off. It now only forwards the pending proof and remains unused by controllers.
6. **No `jose` on the Identity worker.** That dependency belongs on the MFA worker later.
7. **Envelope check is not JWT inspection.** Requiring a non-empty `mfaPendingProof` string on 200 is JSON-shape mapping so the frontend never receives `SUCCESS` or an empty proof.
8. **No migration.** The proof is not stored.
9. **Constants in code.** `iss` / `aud` / `purpose` are not configurable, to prevent a worker from “validating” a token minted for a different audience by changing env.
10. **Private key only on the Host.** `DevelopmentWorkerEnvironment` still copies only `WORKER_NAME` and `WORKER_SECRET_KEY` from the worker env file.
