# Identity Infrastructure — Debug Audit (Development & Production)

Status: **in progress** (instrumented; awaiting runtime reproduction)  
Branch: `integration/internal-system` @ `decfe853`  
Session: `fcecdb`  
Log file: `debug-fcecdb.log`

This document is the living audit for the human authentication path across Identity workers, MFA, ASP.NET Host, and the main internal frontend. Findings are updated only with runtime evidence.

---

## 1. Intended architecture

### 1.1 Components

| Layer | Dev | Production |
| --- | --- | --- |
| Human Identity frontend | `http://localhost:3000` | `https://human-identity.a-square.org` |
| Human Identity API worker | `http://localhost:8787` | private Worker via edge gateway |
| MFA frontend | `http://localhost:3001` | `https://mfa.a-square.org` |
| MFA API worker | `http://localhost:8788` | private Worker via edge gateway |
| ASP.NET Host | `http://localhost:8080` | `https://api.a-square.org` (Tunnel) |
| Main internal frontend | `http://localhost:3002` | `https://app.a-square.org` |
| Edge gateway | local optional | `asquare-edge-gateway` (public) |
| Access Portal | postponed | postponed (ownership stop) |

### 1.2 Contracted sequence

Source of truth: [`docs/security/mfa-pending-proof.md`](mfa-pending-proof.md), MFA README, Authentication Handoff Contract.

```text
Login UI → Human Identity Worker → Host verify-credentials
  → MFA_REQUIRED + mfaPendingProof
  → POST MFA /api/handoff (Set-Cookie mfa_pending)
  → GET MFA /challenge (UI)
  → POST MFA /api/mfa/challenges/complete
  → Host POST /api/v1/session/establish (Set-Cookie identity_*)
  → Redirect main frontend
  → AuthGate GET /api/v1/me
```

ASP.NET is the sole issuer of MFA-pending JWT and Human access tokens. Workers must not invent session cookies for the Host origin.

---

## 2. Hypotheses under test

| ID | Hypothesis | Instrumentation |
| --- | --- | --- |
| **A** | MFA frontend never calls Host `POST /api/v1/session/establish` after `SIGNED_IN`; AuthGate therefore gets 401 | `useChallenge.tsx`, `AuthProvider.tsx`, `BrowserSessionController.cs` |
| **B** | MFA worker sets `identity_access` / `identity_refresh` on the **MFA worker origin**, invisible to Host (`:8080`) and main FE (`:3002`) | `complete-challenge.controller.ts` |
| **C** | `SIGNED_IN` JSON body omits tokens; frontend parser cannot establish a Host session even if it tried | static + complete-challenge response mapping |
| **D** | If establish were called, CORS/origin rejection or token validation would fail | Host establish fail log |
| **E** | Flow fails earlier (handoff / verify-credentials / OTP) before `SIGNED_IN` | handoff + complete-challenge fail logs |
| **F** | Local post-handoff navigation targets MFA **worker** `/challenge` (`:8788`) instead of MFA **frontend** (`:3001`), causing missing UI or wrong origin | `mfa-challenge.helpers.ts` |

---

## 3. Static pre-evidence (not yet conclusive)

Do not treat these as root-cause until logs confirm.

1. **`continueAfterSignedIn`** only `window.location.assign(MAIN_FRONTEND_URL)` — no `session/establish` call ([`useChallenge.tsx`](../../infrastructure/cloudflare/zero-trust-environment/mfa/frontend/src/features/mfa/hooks/useChallenge.tsx)).
2. **`CompleteChallengeToHttpResponse`** returns `{ result: "SIGNED_IN" }` only; tokens stay in worker memory and `Set-Cookie` on MFA origin ([`complete-challenge.responses.ts`](../../infrastructure/cloudflare/zero-trust-environment/mfa/worker/src/presentation/http/responses/complete-challenge.responses.ts)).
3. **Parser** explicitly drops tokens on `SIGNED_IN` ([`complete-challenge.parse.ts`](../../infrastructure/cloudflare/zero-trust-environment/mfa/frontend/src/shared/lib/api/parsers/complete-challenge.parse.ts)).
4. **Docs conflict (local):** MFA README says navigate to MFA frontend `/challenge`; Human Identity helper navigates to `MFA_WORKER_URL/challenge`; MFA worker Express app has no `/challenge` route.
5. **Production:** edge gateway same-host routing (`mfa.a-square.org` → frontend vs `/api` → API) makes challenge + handoff same origin; local split ports do not.
6. **CORS:** Development Host allows `3000–3002` and `8788` ([`InternalFrontendOrigins.cs`](../../src/A.Square.InternalSystem.Host/Configuration/InternalFrontendOrigins.cs)) — not the primary blocker if establish is never called.

---

## 4. Runtime evidence log

| Run | Timestamp | Hypothesis | Verdict | Evidence |
| --- | --- | --- | --- | --- |
| *awaiting* | | | | |

### Verdict key

- **CONFIRMED** — log lines prove the hypothesis
- **REJECTED** — log lines contradict it
- **INCONCLUSIVE** — insufficient or missing signals

---

## 5. Development checklist (reproduction)

Required processes (restart after instrumentation):

1. ASP.NET Host (`:8080`)
2. Human Identity frontend (`:3000`) + worker (`:8787`)
3. MFA frontend (`:3001`) + worker (`:8788`)
4. Main frontend (`:3002`)
5. Postgres + seeded active employee with MFA enrolled

Flow: login → MFA challenge → OTP → land on main app.

Observe: bounce back to login, 404 on `:8788/challenge`, or stuck “Checking your session…”.

---

## 6. Production checklist (audit only until local path is fixed)

| Check | Expected | Status |
| --- | --- | --- |
| Edge gateway routes for `human-identity` / `mfa` / `app` | Service Bindings per [`DEPLOYMENT.md`](../../infrastructure/cloudflare/zero-trust-environment/DEPLOYMENT.md) | not verified this session |
| `api.a-square.org` via Tunnel only | Not an edge-gateway Worker route | not verified |
| Cookie Domain / SameSite for `identity_*` on Host | Host origin after `session/establish` | blocked by local establish gap |
| Access Portal | Not in path yet | postponed by ownership |

---

## 7. Fix plan (do not apply until runtime confirms)

Provisional only:

1. Return session tokens to MFA frontend (or have MFA worker call Host establish with a browser-visible redirect) — prefer documented path: frontend → Host `session/establish` with credentials.
2. Stop setting Host identity cookies on the MFA worker origin.
3. Navigate local challenge to `NEXT_PUBLIC_MFA_FRONTEND_URL/challenge` (align with MFA frontend README).
4. Re-verify AuthGate `me` with Host cookies after establish.

---

## 8. Out of scope

- Cloudflare Access Portal / replacing `TemporaryHumanJwtExternalRequestIdentityAccessor` (AGENTS.md ownership stop)
- Machine-identity worker (website BFF, not human login)
- Changing committed MFA-pending key material
