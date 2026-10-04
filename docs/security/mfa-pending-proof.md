# MFA Pending Proof

Status: implemented for password verification, proof issuance, MFA-worker relay, and OTP completion.

This document is the audit record for the MFA-pending proof: what it is, who issues it, who checks it, and why nothing verifies it locally.

## 1. Decision

The MFA-pending proof is an **opaque random value that Identity remembers**, not a signed token.

Only the Identity backend ever needs to know whether a proof is real, so it stores the proof instead of proving it cryptographically. The MFA worker never verifies a signature. Every time it needs to know "is this proof real", it asks Identity. Identity is the single source of truth.

This replaces the earlier RS256 JWT for this one proof. The worker used to hold the backend's RSA public key and run `jwtVerify` locally. That key, the algorithm and the local check are gone from the worker.

Proofs that are never seen by a worker stay signed and are unchanged (section 8).

## 2. Architecture

Human login is split across four components:

- **Credential check + issuer (ASP.NET Identity backend):** verify email/password and account state, generate the proof, store its hash, return `{ mfaPendingProof }`.
- **Transport (Human Identity worker):** authenticate itself to the backend with a worker bearer secret; forward success or mapped errors to the login frontend. It does not parse, verify or inspect the proof.
- **Browser (Human Identity frontend):** on `MFA_REQUIRED`, POST the proof to the MFA Worker `/api/handoff` with `Authorization: Bearer <mfaPendingProof>`, then `window.location.assign` to `GET /challenge`.
- **Relay (MFA worker):** ask Identity to validate the proof, put it in an HttpOnly `mfa_pending` cookie, and forward it back to Identity when the code is submitted. It holds no key and does no cryptography on the proof.
- **Authority (ASP.NET Identity backend):** validate the proof, verify the OTP or recovery code, consume the proof, create the session, and issue a short-lived Human JWT plus opaque refresh token.

The Identity worker holds `WORKER_SECRET_KEY` so it can call `/internal-api`; the MFA worker holds its own. How workers authenticate to the backend is unchanged by this design.

## 3. Sequence

```mermaid
sequenceDiagram
    participant Frontend
    participant IdentityWorker
    participant Backend
    participant MfaFrontend
    participant MfaWorker
    Frontend->>IdentityWorker: POST /api/auth/login email+password
    IdentityWorker->>Backend: POST /internal-api/v1/auth/verify-credentials
    Backend->>Backend: Verify password, generate opaque proof, store its hash
    Backend-->>IdentityWorker: 200 mfaPendingProof
    IdentityWorker-->>Frontend: 200 MFA_REQUIRED plus mfaPendingProof
    Frontend->>MfaWorker: POST /api/handoff Authorization Bearer proof
    MfaWorker->>Backend: POST /internal-api/v1/mfa/pending-proofs/validate
    Backend-->>MfaWorker: 200 expiresAtUnixSeconds
    MfaWorker-->>Frontend: 204 Set-Cookie mfa_pending
    MfaFrontend->>MfaWorker: OTP (proof travels in the mfa_pending cookie)
    MfaWorker->>Backend: POST /internal-api/v1/mfa/challenges/complete proof plus code
    Backend->>Backend: Look up proof, verify OTP, consume proof
    Backend-->>MfaWorker: Session plus Human JWT and refresh token
    MfaFrontend->>Backend: POST /api/v1/session/establish
    Backend-->>MfaFrontend: Set-Cookie identity_access identity_refresh
```

Cookie names, where the cookie is set, and the public request and response shapes of the worker are unchanged. The only new call is worker to backend.

## 4. The proof

The proof is 32 random bytes from a cryptographic RNG, base64url encoded (43 characters). It has no structure, no claims and no signature; it means nothing to anyone who does not hold Identity's table.

Identity stores it in `identity_mfa_pending_proof_tokens`:

| Column | Notes |
|---|---|
| `id` | UUID primary key |
| `employee_id` | FK to `employees.id`, `RESTRICT`. The only identity the proof stands for |
| `token_hash` | SHA-256 hex of the proof. The raw value is never stored. Unique index |
| `created_at`, `expires_at` | `timestamptz`. Lifetime is five minutes (`IdentityDurations.MfaChallenge`) |
| `consumed_at` | Null until used or retired |

There is one purpose (`mfa-login`), so there is no purpose column. Rows are kept after use as history; nothing deletes them.

## 5. Endpoints

`POST /internal-api/v1/mfa/pending-proofs/validate` (worker-authenticated, under the existing `/internal-api/v1/mfa` route group)

- Request: `{ "mfaPendingProof": "<value>" }`
- `200`: `{ "expiresAtUnixSeconds": 1770000300 }`. Read-only. It can be called repeatedly and does not use the proof up.
- `401` (`identity_unauthorized`): unknown, tampered, empty or already-used proof.
- `410` (`identity_expired`): the proof exists, is unused, and is past `expires_at`.

`POST /internal-api/v1/mfa/challenges/complete` is unchanged on the wire (`{ mfaPendingProof, code }`). Behind it, the proof is now looked up instead of signature-verified, and it is consumed when the code is correct.

## 6. Where the worker checks

| Call site | Behaviour |
|---|---|
| `POST /api/handoff` (`accept-handoff.ts`) | Calls `validate`. Valid: set the cookie with `Max-Age = min(remaining, 300)`. Rejected or expired: `401`, no cookie. Backend unavailable: `503`. Worker secret rejected: `502` |
| Cookie state read (`read-pending-state.ts`) | Calls `validate`. Currently unused by any route; kept converted so nothing can reintroduce a local check |
| `POST /api/mfa/challenges/complete` (`complete-challenge.use-case.ts`) | No separate pre-check. `complete` itself looks the proof up, so one call decides both the proof and the code, and there is no window between "checked" and "used" |

## 7. Single use and expiry

- **Consumption is atomic.** `complete` marks the proof used with a conditional `UPDATE ... WHERE consumed_at IS NULL AND expires_at > now` and requires exactly one row changed. Two concurrent requests carrying the same proof and a valid code cannot both create a session; the loser gets `identity_unauthorized`.
- **A wrong code does not burn the proof.** Consumption happens only after the code (or a recovery code) is verified. Repeated wrong codes are bounded by the credential lockout policy, not by the proof.
- **A new login retires the old proof.** Issuing a proof marks the employee's other outstanding proofs consumed, so at most one is live per employee.
- **Expiry is the server's clock.** There is no clock skew allowance because there is no second party comparing clocks.
- A stolen but unused proof is replayable until it is consumed or expires. That window is unchanged from before; it is now closed by use, which the signed JWT could not do.

## 8. What was not converted

Only the proof the MFA worker used to verify was converted. These stay RS256 signed tokens, issued and checked only inside the Identity backend, because no worker verifies them:

| Proof | Purpose claim | Note |
|---|---|---|
| Human access token | `human_access` | Issued on OTP success; validated by the Host |
| Employee activation proof | `employee_activation` | Backed by an activation row |
| Password reset proof | `password_reset` | Backed by a reset row |
| MFA enrollment proof | `mfa_enrollment` | Audience `mfa-worker`, but the worker only relays it and Identity validates it |

They are implemented by `RsaSignedProofService`. The RSA key files (`keys/mfa-pending-proof-private.pem`, `keys/mfa-pending-proof-public.pem`) and the `MFA_PENDING_PRIVATE_KEY` setting are therefore still required by the Host, and are no longer needed by any worker. `MFA_PENDING_PUBLIC_KEY` was removed from the MFA worker. Renaming those files and settings is a separate operational change.

## 9. Security considerations

- The worker cannot mint or vouch for a proof, and holds no verification key. A compromised worker can relay or withhold proofs, but cannot forge one.
- The trade is availability: the handoff and completion now depend on the backend being reachable. That dependency already existed for completion.
- `token_hash` is unique, so a proof cannot be confused with another.
- HTTPS between browser and worker, and between worker and backend, still protects the proof in transit. Do not put the proof in a URL. Access logs that record Authorization headers can leak proofs; that is an MFA-worker concern.
- Worker authentication to the backend is unchanged and out of scope for this design.

## 10. Physical model status

`identity_mfa_pending_proof_tokens` is a fourteenth Identity table added after D-029 ratified thirteen. It is added by migration `AddMfaPendingProofTokens` (new, additive; earlier migrations untouched). Its write owner is Identity. Per `AGENTS.md` §4 the physical model for this table (columns, constraints, indexes above) is **ratified** by the [D-029 addendum of 2026-09-25](../internal-system/decisions/D-029-IDENTITY-MODULE-RATIFICATION.md), which was recorded before the migration was applied.

Named objects: `pk_identity_mfa_pending_proof_tokens`, `fk_identity_mfa_pending_proof_tokens_employee`, `ux_identity_mfa_pending_proof_tokens_token_hash`, `ix_identity_mfa_pending_proof_tokens_employee_consumed_at`.

## 11. Future improvements

- Delete or archive consumed and expired rows on a schedule. Normal hard deletion of history is prohibited by `AGENTS.md`, so this needs a decision first.
- Rename the RSA key files and `MFA_PENDING_PRIVATE_KEY` to reflect that they now sign only Identity-internal proofs.
