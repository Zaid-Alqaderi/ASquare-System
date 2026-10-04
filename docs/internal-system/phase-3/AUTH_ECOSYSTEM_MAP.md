# Authentication Ecosystem Map (Phase 3, Task 1)

Read-only discovery. Nothing was started or modified; this file is the only artifact. Every claim below was read from the files named next to it. Secret **values** are deliberately not reproduced (only names and locations).

- Repo: `ASquare-System`, branch `integration/internal-system`, HEAD `15bb475`, 18 pre-existing uncommitted paths (session-family work: `RefreshSessionHandler`, `EmployeeSession.FamilyStartedAt`, migration `AddSessionFamilyStartedAt`, tests). Untouched by this task.
- Sibling repo read for the machine-client path: `../ASquare-Main-Website` (Express BFF `apps/api`).
- Paths are relative to the `ASquare-System` root unless prefixed `ZT/` = `infrastructure/cloudflare/zero-trust-environment/`.

---

## 0. Findings that change the plan (read this first)

| # | Finding | Evidence | Impact |
|---|---|---|---|
| F1 | **No `.dev.vars` exists anywhere, and no worker has `node_modules`.** Only `.dev.vars.example` files (all `WORKER_SECRET_KEY=` empty). No repo-root `.env`, no `keys/` at repo root. `docker/infrastructure/postgres/.env` exists. | `find` over `ZT/`; `ls` root | Nothing has ever been set up on this machine for the worker stack. |
| F2 | **Both dev scripts copy the examples but never generate `WORKER_SECRET_KEY`.** They only print "Ensure WORKER_SECRET_KEY is set". Blank secret ⇒ Host seeder silently skips that worker ⇒ every worker→Host call is 401. | `scripts/mac-dev.sh`, `scripts/win-dev.bat`; `IdentityWorkerSeeder.DistinctSeeds` skips blank secrets | Task 2 must generate three **distinct** secrets before the Host first starts. |
| F3 | **Host cannot start in Development without an RSA key.** `MFA_PENDING_PRIVATE_KEY` (env) or `keys/mfa-pending-proof-{private,public}.pem` found by walking up from CWD/`AppContext.BaseDirectory`. Neither exists. The key now signs the human access token and activation/reset/enrollment proofs (the MFA login proof is opaque). | `IdentityInfrastructureServiceCollectionExtensions.CreateSignedProofService`; `docs/security/mfa-pending-proof.md` §8 | Scripts must generate a key pair (or set the env var). |
| F4 | **Host fails startup validation with the shipped `.env.example`.** `Resend__ApiKey=` and `Resend__FromName=` are empty and both are `ValidateOnStart`. | `Email/EmailServiceCollectionExtensions.cs`; `.env.example` | Need a dummy key + name for dev (mail then fails at send time only: see §4). |
| F5 | **`.env.example` connection string does not match the dev Postgres.** Example: `localhost:5432/a_square_internal`. Docker dev DB: `localhost:5433/a_square_internal_dev`, user `a_square_dev`. The Host does not auto-migrate. | `.env.example`; `docker/infrastructure/postgres/{README.md,.env.example,docker-compose.yml}` | Scripts must start Postgres, migrate (Bootstrap CLI `migrate --confirm-dev-migrate`), then start the Host. |
| F6 | **Data Protection key ring is CWD-relative.** `keys/data-protection` under `Directory.GetCurrentDirectory()`. A ring already exists at `src/A.Square.InternalSystem.Host/keys/data-protection/` (someone ran the Host from that folder). `mac-dev.sh` runs from the repo root, which would create a **second, empty ring**. The admin seeder stores its TOTP secret protected by the ring and never re-protects it if a verified method row exists. | `ResolveDataProtectionKeysDirectory`; `IdentityDevelopmentAdminSeeder.EnsureCredentialAndMfaAsync`; `ls` | If the DB survives but the ring changes, admin MFA silently breaks (`Unprotect` throws / code never verifies). Pin the ring path or always launch from one directory. |
| F7 | **MFA frontend's Host session call lacks the CSRF header.** `establishHostSession` in `ZT/mfa/frontend/src/features/mfa/hooks/useChallenge.tsx` sends only `Accept` + `Content-Type`. `CsrfProtectionMiddleware` rejects any non-`/internal-api`, non-`/hubs` state-changing request lacking `X-Requested-With: fetch` with **400**. Only the main frontend's `api.client.ts` and test factories add it. | grep of `X-Requested-With` across repo | Probable hard blocker for step (a) 10 below: OTP succeeds, then session establish returns 400 and the user sees "session could not be established". Not yet run-verified (no services started). |
| F8 | **Two stale/incorrect things in HI worker + docs.** (i) HI worker `getMfaChallengeUrl()` (used for `ALREADY_AUTHENTICATED` / `AUTHENTICATED` `continueUrl`) returns `MFA_WORKER_ORIGIN/challenge` = `:8788/challenge`, but the MFA worker has no `/challenge` route; the real page is the MFA **frontend** `:3001/challenge`. (ii) `ZT/mfa/README.md` still says the worker verifies the pending JWT with a backend public key; code + `docs/security/mfa-pending-proof.md` say it is opaque and validated by the Host. (iii) `docs/security/identity-infrastructure-debug-audit.md` hypotheses A–D/F describe a state the code has since moved past (tokens now returned, establish now called, challenge now goes to `:3001`); its runtime evidence table is empty. | `env.ts`, `login.controller.ts`, `session.controller.ts`; `mfa/README.md`; `complete-challenge.responses.ts` | Fix (i) in the flow work; treat (ii)/(iii) docs as untrusted. |
| F9 | **No refresh-and-retry in the main frontend.** Host has `POST /api/v1/session/refresh` (cookie-scoped, rotating, reuse detection). The frontend never calls it; `AuthGate` calls `GET /api/v1/me` once and redirects to login on any failure. Access token lifetime is 15 min. The contract (`AUTHENTICATION_HANDOFF_CONTRACT.md`) says "on 401 refresh once, retry". | `frontend/src/shared/providers/AuthProvider.tsx`; `api.client.ts`; grep `session/refresh` in `frontend/src` (no caller) | Path (d) exists only server-side; users get bounced at ~15 min. |
| F10 | **Port clashes if the sibling site is also running.** Main Website `apps/web` defaults to `:3000`, same as Human Identity frontend. Also `dev:vinext` scripts use 3001 (HI) and 3002 (MFA), inverting the normal 3000/3001/3002 map. | `ZT/machine-identity/README.md`; `package.json` scripts | Do not use `dev:vinext` locally. Run one of the two `:3000` apps at a time. |
| F11 | **Production worker rows are not seeded by any code found.** `IdentityWorkerSeeder` runs only inside `if (IsDevelopment())` in `Program.cs`. Production has a rotate endpoint (`/internal-api/v1/workers/rotate`) which requires an already-authenticated worker. No prod bootstrap of the three worker rows was found in `RENDER_SETUP.md`, D-038 or the Bootstrap CLI (`grep worker` in CLI `Program.cs` returned nothing). | `Program.cs`; `RENDER_SETUP.md`; `RotateWorkerSecretHandler` | Out of scope for Phase 3 dev work, but a real production gap. Flagging only. |

---

## 1. Components

### 1.1 Port map (local)

| Port | Process | Notes |
|---|---|---|
| 5433 | Postgres 17 (Docker, `docker/infrastructure/postgres`) | DB `a_square_internal_dev`, schema `internal` |
| 8080 | .NET Host | scripts pass `--urls http://localhost:8080` |
| 3000 | Human Identity (HI) frontend, `next dev` | clashes with Main Website `apps/web` |
| 8787 | HI worker, `wrangler dev` | pinned in `wrangler.jsonc` `dev.port` |
| 3001 | MFA frontend, `next dev --port 3001` | |
| 8788 | MFA worker, `wrangler dev` | |
| 8789 | Machine Identity worker, `wrangler dev` | |
| 3002 | Main frontend (`frontend/`), `next dev -p 3002` | |
| 4000 | Express BFF (sibling repo) | machine-client caller |

### 1.2 Workers / services

All under `ZT/` unless noted. "Run" = how it is started for development.

| Component | What it does in auth | Run | Config files | Local secret/config it reads |
|---|---|---|---|---|
| **.NET Host** `src/A.Square.InternalSystem.Host` | Sole issuer/authority: verifies credentials, issues opaque MFA-pending proof, verifies TOTP, creates sessions, signs access JWTs, sets `identity_access`/`identity_refresh` cookies, authenticates workers by bearer secret (`WorkerAuthenticationMiddleware`, `/internal-api/*` only), enforces CSRF header + CORS. | `dotnet run --project src/A.Square.InternalSystem.Host --urls http://localhost:8080` with `ASPNETCORE_ENVIRONMENT=Development` (both scripts) | `appsettings.json` (non-secret defaults, including Chat enabled per D-030), `appsettings.Example.json` (documentation only, Host does not load it), repo-root `.env` via `LocalDotEnv` (Development only, walks up from CWD/BaseDir, does not override already-set env), env vars | `ConnectionStrings__InternalDatabase`, `Resend__*`, `Identity__*Origin`, `MFA_PENDING_PRIVATE_KEY` or `keys/*.pem`, `MACHINE_CLIENT_SECRET_PEPPER` (Dev default exists), `Turnstile__SecretKey` (optional; unset ⇒ unconfigured verifier), `FileStorage__*` (Dev relaxed) |
| **Human Identity worker** `ZT/human-identity/worker` (`asquare-human-identity-api`) | Express on `cloudflare:node`. `POST /api/auth/login` → Host `verify-credentials`; `GET /api/auth/session` and login pre-check call Host `GET /api/v1/me` with forwarded `identity_access`; forgot/reset password; activation validate/complete. Never signs or verifies proofs. Worker name `identity-worker`. | `npm run dev` (`wrangler dev`, :8787) | `wrangler.jsonc` (prod vars, `dev.port`), `.dev.vars.example` | `BACKEND_BASE_URL`, `WORKER_NAME`, `WORKER_SECRET_KEY`, `HUMAN_IDENTITY_FRONTEND_ORIGIN` (CORS allowlist + reset/forgot URLs), `MFA_WORKER_ORIGIN` |
| **MFA worker** `ZT/mfa/worker` (`asquare-mfa-api`) | `POST /api/handoff` (validate proof with Host, set HttpOnly `mfa_pending` cookie); `POST /api/mfa/challenges/complete`; `POST /api/enrollment/{validate,setup,complete}` (cookie `mfa_enrollment_proof`). Relay only, no crypto. Worker name `mfa-worker`. Only worker that calls `applyLocalEnv()` (reads `.dev.vars` itself via `node:fs`). | `npm run dev` (:8788) | `wrangler.jsonc`, `.dev.vars.example` | `BACKEND_BASE_URL`, `WORKER_NAME`, `WORKER_SECRET_KEY`, `HUMAN_IDENTITY_FRONTEND_ORIGIN` (handoff CORS), `MFA_FRONTEND_ORIGIN` (declared, not read by worker code) |
| **Machine Identity worker** `ZT/machine-identity/worker` (`asquare-machine-identity-api`) | `POST /machine-clients/authenticate` (`X-Client-Id`/`X-Client-Secret`) → Host `machine-clients/authenticate` with worker bearer. Worker name `machine-identity-worker`. No JWT issued yet. | `npm run dev` (:8789) | `wrangler.jsonc`, `.dev.vars.example` | `BACKEND_BASE_URL`, `WORKER_NAME`, `WORKER_SECRET_KEY` |
| **HI frontend** `ZT/human-identity/frontend` | Login, forgot/reset password, `/activate` pages. Next 16 (+vinext for CF deploy). Dev rewrites `/api/*` → `http://localhost:8787` (hardcoded in `next.config.ts`). After MFA_REQUIRED posts proof to MFA worker `/api/handoff` (cross-origin, `credentials: include`), then navigates to `NEXT_PUBLIC_MFA_FRONTEND_URL/challenge`. | `npm run dev` (:3000, default) | `.env.example` → `.env.local` | `NEXT_PUBLIC_HUMAN_IDENTITY_API_URL`, `NEXT_PUBLIC_MFA_WORKER_URL`, `NEXT_PUBLIC_MFA_FRONTEND_URL` |
| **MFA frontend** `ZT/mfa/frontend` | `/challenge` (TOTP/recovery), `/enrollment?token=`. Dev rewrites `/api/*` → `NEXT_PUBLIC_MFA_API_URL`. After `SIGNED_IN` calls Host `POST /api/v1/session/establish` (see F7), then goes to `NEXT_PUBLIC_MAIN_FRONTEND_URL`. Mock adapter is **on unless** `NEXT_PUBLIC_MFA_USE_MOCK=false`. | `npm run dev` = `node --env-file=.dev.vars next dev --port 3001` | `.dev.vars.example` → `.dev.vars` | `NEXT_PUBLIC_HUMAN_IDENTITY_FRONTEND_URL`, `NEXT_PUBLIC_MAIN_FRONTEND_URL`, `NEXT_PUBLIC_INTERNAL_API_URL`, `NEXT_PUBLIC_MFA_API_URL`, `NEXT_PUBLIC_MFA_USE_MOCK`, `MFA_FRONTEND_ORIGIN` |
| **Main frontend** `frontend/` | Consumer of the session: `AuthGate` → `GET {API}/api/v1/me` with `credentials: include` + `X-Requested-With: fetch`; redirect to `NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL` on failure. | `npm run dev` (`next dev -p 3002`) | `.env.example` → `.env.local` (root `frontend/`) | `NEXT_PUBLIC_INTERNAL_API_URL`, `NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL` |
| **Edge gateway** `ZT/edge-gateway` (`asquare-edge-gateway`) | **Production only.** Public Worker; Host+path routing via Service Bindings: `human-identity.a-square.org` and `mfa.a-square.org`, `/api*` → API worker, everything else → frontend worker. Has a `MACHINE_IDENTITY_API` binding but `handle-request.ts` never routes to it. `api.` / `app.` hostnames belong to the Tunnel. | `npm run dev` exists but is not part of local flow | `wrangler.jsonc` | none (no secrets) |
| **Access Portal** `ZT/access-portal` | **Scaffold only, postponed.** Not on any request path. | n/a | `wrangler.jsonc` | none |
| **Cloudflare Tunnel** `infrastructure/cloudflare/tunnel` | Production/shared: `cloudflared` → Host (`api.a-square.org`) and main frontend (`app.a-square.org`). Not involved locally. | `docker compose` | `.env.example`, `docker-compose*.yml` | `TUNNEL_TOKEN`, Host env |
| **Express BFF** `../ASquare-Main-Website/apps/api` | Machine-client caller: `POST {MACHINE_IDENTITY_BASE_URL}/machine-clients/authenticate`, then public website GETs to Host. | its own `npm run dev` | `apps/api/.env` (exists), `.env.example` | `PORT`, `SYSTEM_API_BASE_URL`, `MACHINE_IDENTITY_BASE_URL`, `MACHINE_CLIENT_ID`, `MACHINE_CLIENT_SECRET` |
| **Postgres** `docker/infrastructure/postgres` | Identity + Organization tables. | `docker compose -f docker/infrastructure/postgres/docker-compose.yml --env-file docker/infrastructure/postgres/.env up -d` | `docker/infrastructure/postgres/.env` (exists), `.env.example` | user/password/db |
| **Bootstrap CLI** `src/Tools/A.Square.InternalSystem.Bootstrap.Cli` | `migrate --confirm-dev-migrate`, `reset`, backup/restore, company bootstrap, `dev-sample-seed`, `identity-link`. | `dotnet run --project ...` | manifests in `tools/bootstrap/manifests` | connection string |

`workers_dev: false` / `preview_urls: false` on all Workers, so `wrangler dev` is the only local entry point.

---

## 2. Shared secrets and cross-component values

### 2.1 True shared secrets (must match, or must be derivable, across pieces)

| Secret | Shared between | Where the value lives today | Notes |
|---|---|---|---|
| **HI worker `WORKER_SECRET_KEY`** (worker name `identity-worker`) | HI worker ⇄ Host | (1) `ZT/human-identity/worker/.dev.vars` **(absent)**; template `.dev.vars.example` blank. (2) Host DB `internal.workers` row, stored as SHA-256 hash (`Sha256WorkerSecretHasher`), written in Development by `IdentityWorkerSeeder` from the `.dev.vars` above (`DevelopmentWorkerEnvironment` scans every `ZT/*/worker/{.env,.dev.vars}`). (3) Production: Cloudflare Worker secret (`wrangler secret put`); row creation not found (F11). | Sent as `Authorization: Bearer`. Host `WorkerRouteAccess` limits it to `/internal-api/v1/auth`, `/activation`, `/workers`. |
| **MFA worker `WORKER_SECRET_KEY`** (`mfa-worker`) | MFA worker ⇄ Host | `ZT/mfa/worker/.dev.vars` (absent); DB `internal.workers` hash; prod Cloudflare secret. | Limited to `/internal-api/v1/mfa`, `/workers`. `ZT/mfa/README.md`: "Do not reuse the Human Identity worker secret." |
| **Machine Identity worker `WORKER_SECRET_KEY`** (`machine-identity-worker`) | Machine worker ⇄ Host | `ZT/machine-identity/worker/.dev.vars` (absent); DB `internal.workers` hash; prod Cloudflare secret. | Limited to `/internal-api/v1/machine-clients`, `/workers`. |
| **Website BFF machine-client secret** (`MACHINE_CLIENT_ID=main-website-api` + `MACHINE_CLIENT_SECRET`) | Express BFF → Machine worker (forwarded) → Host | Host source constant `IdentityWebsiteBffMachineClientSeeder.DefaultClientSecret` (Development seed, hashed with the pepper into `machine_client_credentials`); sibling repo `apps/api/.env` (present; **verified byte-identical to the seeder constant**); `.env.example` blank. | Express never holds a worker secret. |
| **`MACHINE_CLIENT_SECRET_PEPPER`** | Host only (but changing it invalidates every stored machine-client hash) | Env / `.env` (`.env.example` has it blank, comment says Dev default applies); Dev fallback constant `MachineClientSecretPepper.DevelopmentDefault`; prod Render env + tunnel `.env`. | Not shared between processes, but coupled to DB contents. |
| **`MFA_PENDING_PRIVATE_KEY`** (RSA PEM) | Host only. **No worker holds any key** (public key removed from MFA worker). | Env `MFA_PENDING_PRIVATE_KEY`, or files `keys/mfa-pending-proof-private.pem` + `-public.pem` (gitignored via `/keys/*`; **absent locally**); prod Render env, tunnel `.env`. Name is a misnomer: it now signs the access JWT + activation/reset/enrollment proofs (`mfa-pending-proof.md` §8, §11). | If only the private PEM is provided, the public key is derived from it. Rotating it invalidates all outstanding access tokens and proofs. |
| **ASP.NET Data Protection key ring** | Host only, but coupled to DB (protected TOTP secrets in `mfa_methods`) | `keys/data-protection/` under the Host process **CWD** (fallback: `AppContext.BaseDirectory`, then temp dir). Existing ring: `src/A.Square.InternalSystem.Host/keys/data-protection/`. `keys/` is gitignored. See F6 and `docs/security/data-protection-key-revocation.md`. | Not a "shared secret" but the most likely silent cause of "correct TOTP rejected". |

### 2.2 Values that are not secret but must agree (origin/URL coupling)

| Value | Consumers that must agree | Current local default |
|---|---|---|
| HI frontend origin | HI worker `HUMAN_IDENTITY_FRONTEND_ORIGIN` (CORS); MFA worker `HUMAN_IDENTITY_FRONTEND_ORIGIN` (handoff CORS); Host `Identity__HumanIdentityFrontendOrigin` (activation link base); MFA FE `NEXT_PUBLIC_HUMAN_IDENTITY_FRONTEND_URL` (`…/login`) | `http://localhost:3000` |
| HI worker origin | Host `Identity__HumanIdentityWorkerOrigin` (password-reset link base = `…/api/reset-password/validate?token=`); HI FE rewrite target (hardcoded `:8787` in `next.config.ts`); `NEXT_PUBLIC_HUMAN_IDENTITY_API_URL` | `http://localhost:8787` |
| MFA worker origin | HI FE `NEXT_PUBLIC_MFA_WORKER_URL` (handoff); HI worker `MFA_WORKER_ORIGIN` (stale `/challenge` URL, F8); MFA FE `NEXT_PUBLIC_MFA_API_URL` + rewrite + Next CORS | `http://localhost:8788` |
| MFA frontend origin | HI FE `NEXT_PUBLIC_MFA_FRONTEND_URL`; Host `Identity__MfaFrontendOrigin` (CORS); MFA FE `MFA_FRONTEND_ORIGIN` | `http://localhost:3001` |
| Main frontend origin | MFA FE `NEXT_PUBLIC_MAIN_FRONTEND_URL`; Host `Identity__InternalFrontendOrigin` (CORS) | `http://localhost:3002` |
| Host origin | All workers `BACKEND_BASE_URL`; MFA FE `NEXT_PUBLIC_INTERNAL_API_URL`; main FE `NEXT_PUBLIC_INTERNAL_API_URL`; Express `SYSTEM_API_BASE_URL` | `http://127.0.0.1:8080` in worker examples, `http://localhost:8080` in FE examples and script `--urls` |
| Worker names | `WORKER_NAME` in each `.dev.vars` ⇄ constants `IdentityWorkers.{HumanIdentity="identity-worker", Mfa="mfa-worker", MachineIdentity="machine-identity-worker"}` (route ACL is by name) | matches in all three examples |
| Host dev CORS extras | Development adds `localhost`/`127.0.0.1` for ports 3000,3001,3002,5080,8788 (not 8787, not 4000; both are server-to-server or public-site). | n/a |

Cookies are host-only and port-agnostic on `localhost`, which is why the split ports work locally: `mfa_pending` (set by MFA worker, SameSite=Lax, 300 s), `mfa_enrollment_proof` (900 s), `activation_proof` and `password_reset_proof` (SameSite=Strict, 600 s, set by HI worker), `identity_access` (Path=/, 15 min) and `identity_refresh` (Path=`/api/v1/session/refresh`, 14 days, 30-day absolute) set by the Host. On `localhost` `Secure` is only added when the request is HTTPS.

---

## 3. The five authentication paths

Legend: FE = frontend, W = worker. "Host" = .NET Host `:8080`.

### (a) Human login + MFA

1. Browser on HI FE `:3000/login` posts email/password. (`ZT/human-identity/frontend`, `/api/auth/login`, rewritten to `:8787`.)
2. **HI W** `presentation/http/controllers/login.controller.ts`: if a valid `identity_access` cookie is present (Host `GET /api/v1/me` succeeds) returns `ALREADY_AUTHENTICATED` with `continueUrl` (stale, F8). Else validates body, calls `verifyCredentials` → Host `POST /internal-api/v1/auth/verify-credentials` with `Bearer WORKER_SECRET_KEY`.
3. **Host** `AuthenticationController` → `VerifyCredentialsHandler`: normalized-email lookup (Organization), `AccountGate` (employee must be Active; credential not suspended/locked/lockout), PBKDF2 verify, records failed attempts, issues a 32-byte opaque proof stored as SHA-256 in `identity_mfa_pending_proof_tokens` (5 min, one live per employee) → `{mfaPendingProof}`.
4. HI W → FE: `{result:"MFA_REQUIRED", mfaPendingProof}`.
5. **HI FE** `features/auth/helpers/mfa-challenge.helpers.ts`: `POST {NEXT_PUBLIC_MFA_WORKER_URL}/api/handoff`, `Authorization: Bearer <proof>`, `credentials: include` (cross-origin :3000 → :8788; needs MFA W CORS allowlist = HI FE origin).
6. **MFA W** `accept-handoff.ts` → Host `POST /internal-api/v1/mfa/pending-proofs/validate` (read-only; 200 `expiresAtUnixSeconds` / 401 / 410) → `204` + `Set-Cookie: mfa_pending` (Max-Age = min(remaining, 300)).
7. HI FE navigates to `{NEXT_PUBLIC_MFA_FRONTEND_URL}/challenge` (`:3001`).
8. **MFA FE** `/challenge` posts code to same-origin `/api/mfa/challenges/complete` (Next rewrite → `:8788`; the `mfa_pending` cookie rides along). Uses the real worker only when `NEXT_PUBLIC_MFA_USE_MOCK=false`.
9. **MFA W** `complete-challenge.controller.ts` → Host `POST /internal-api/v1/mfa/challenges/complete` `{mfaPendingProof, code}` with the MFA worker bearer.
10. **Host** `CompleteMfaChallengeHandler`: validates proof, AccountGate, verifies TOTP (Data Protection unprotect) or a recovery code, atomically consumes the proof, creates `employee_sessions` row, audits, returns `{accessToken (RS256, 15 min), refreshToken (opaque)}`. Wrong code does not burn the proof; it counts toward lockout.
11. MFA W returns `{result:"SIGNED_IN", accessToken, refreshToken}` and clears `mfa_pending`. (Tokens transit through the browser JS: by design here.)
12. **MFA FE** `useChallenge.tsx` `establishHostSession` → Host `POST /api/v1/session/establish` `{accessToken, refreshToken}` with `credentials: include`. **Missing `X-Requested-With: fetch` ⇒ 400 (F7).** On success Host sets `identity_access` + `identity_refresh` and returns 204.
13. MFA FE `window.location.assign(NEXT_PUBLIC_MAIN_FRONTEND_URL)`.

Files (Host): `Identity.Api/Controllers/{AuthenticationController,InternalMfaPendingProofController,InternalMfaChallengeController,BrowserSessionController}.cs`, `Identity.Application/{Authentication/VerifyCredentials,Mfa/Challenge,Sessions/EstablishBrowserSession}`, `Host/CsrfProtectionMiddleware.cs`, `Host/Configuration/InternalFrontendOrigins.cs`, `Identity.Infrastructure/{Security/RsaSignedProofService,Security/MfaPendingProofKeyFiles,Mfa/MfaAdapters}.cs`.

### (b) Employee activation

Trigger and email
1. A `PendingOnboarding` employee exists (created by Organization/Employment Portal or bootstrap; **no dev seeder creates one**, see §4).
2. Someone calls Host `POST /api/v1/activation/{employeeId}` (`ActivationController`, `[AllowAnonymous][DevelopmentOnly]`, needs `X-Requested-With: fetch`; main FE `DraftEmployeesPage.tsx` calls it via `api.activation.send`). `CreateActivationHandler` builds a link `{Identity__HumanIdentityFrontendOrigin}/activate?token=…` and sends it via `ActivationEmailSender` → Resend (Development: to `Resend__DevelopmentRecipient`; resend throttle 5 min; link 15 min).

Redemption
3. HI FE `/activate?token=` → same-origin `POST /api/activation/validate` → **HI W** → Host `POST /internal-api/v1/activation/validate` → RS256 activation proof (10 min) → HI W sets HttpOnly `activation_proof` (SameSite=Strict, 600 s).
4. HI FE `/activate` password form → `POST /api/activation/complete` → HI W reads cookie → Host `POST /internal-api/v1/activation/complete` (sets the initial password, activates credential) → `MFA_ENROLLMENT_REQUIRED` + enrollment token; HI W clears `activation_proof`.
5. HI FE redirects to `{NEXT_PUBLIC_MFA_FRONTEND_URL}/enrollment?token=…`.
6. MFA FE → `/api/enrollment/validate` (MFA W → Host `internal-api/v1/mfa/enrollment/validate`, sets `mfa_enrollment_proof`, 900 s) → `/setup` (QR/secret) → `/complete` with first TOTP code (recovery codes returned, cookie cleared).
7. `useEnroll.tsx` ends with `window.location.assign(HUMAN_IDENTITY_LOGIN_URL)`: the user then logs in via path (a). No session is created by enrollment.

Files: `Identity.Api/Controllers/{ActivationController,InternalActivationController,InternalMfaEnrollmentController}.cs`, `Identity.Application/{Activation,Passwords/SetInitialPassword,Mfa/Enrollment}`, `Identity.Infrastructure/Security/{ActivationUrlBuilder,ActivationEmailSender}.cs`, HI W `application/activation/*`, `infrastructure/http/cookies.ts`, MFA W `application/enrollment/*`.

(Password reset is a sibling flow: `forgot-password` → Host mails a link to the **HI worker** origin `/api/reset-password/validate?token=` → cookie + redirect to HI FE `/reset-password`; not one of the five requested paths.)

### (c) internal-api worker→.NET calls (worker-to-Host, no human involved)

All requests: `Authorization: Bearer <WORKER_SECRET_KEY>` from `process.env` (`getWorkerSecret()` throws if blank), JSON, base URL `BACKEND_BASE_URL`.

1. Host pipeline: `UseCsrfProtection` **exempts** `/internal-api/*`; then `UseAuthentication` (HumanAccess scheme ignores the path) → `UseWorkerAuthentication` (`WorkerAuthenticationMiddleware`, active only for `/internal-api/*`).
2. Middleware: reads bearer → `AuthenticateWorkerHandler` (SHA-256 hash compare against `workers.secret_hash`, or `previous_secret_hash` while within the 15-min rotation overlap) → puts worker id/name in `HttpContext.Items` → `WorkerRouteAccess.IsAllowed(name, path)` (403 `identity_forbidden` on mismatch). No bearer / unknown secret ⇒ 401 `identity_unauthorized`.
3. Controllers carry `[Authorize(Policy = IdentityApiPolicies.Worker)]`.

Route ⇄ worker matrix:

| Worker (name) | Allowed prefixes | Calls it makes |
|---|---|---|
| HI (`identity-worker`) | `/internal-api/v1/auth`, `/activation`, `/workers` | `auth/verify-credentials`, `auth/forgot-password`, `auth/reset-password/{validate,complete}`, `activation/{validate,complete}` |
| MFA (`mfa-worker`) | `/internal-api/v1/mfa`, `/workers` | `mfa/pending-proofs/validate`, `mfa/challenges/complete`, `mfa/enrollment/{validate,setup,complete}` |
| Machine (`machine-identity-worker`) | `/internal-api/v1/machine-clients`, `/workers` | `machine-clients/authenticate` (+ `credentials/rotate|revoke` exist server-side, not called by the worker) |

Machine-client variant: Express BFF `POST :8789/machine-clients/authenticate` with `X-Client-Id` / `X-Client-Secret` → Machine W forwards those plus its worker bearer → Host `AuthenticateMachineClientHandler` verifies HMAC-SHA256(secret, pepper) → `200 {machineClientId, clientId, name}`. Express then calls Host public GET routes without a bearer (allowlisted this phase; machine JWT issuance is future work).

Additionally the HI worker makes one **cookie-based** (not worker-bearer) Host call: `GET /api/v1/me` forwarding `identity_access` (`infrastructure/host/browser-session.ts`).

### (d) Session refresh

Server side is complete; **no client calls it (F9).**
1. Browser `POST {Host}/api/v1/session/refresh` (needs `X-Requested-With: fetch`; the `identity_refresh` cookie is only sent to that exact path).
2. `BrowserSessionController.RefreshAsync` → `RefreshSessionHandler`: hash lookup; unknown ⇒ `identity_expired` (HTTP status mapping not checked); already-rotated token ⇒ **revoke the whole family** + audit; expired or past 30-day absolute lifetime (`FamilyStartedAt`, uncommitted work in tree) ⇒ expired; re-checks employee Active + credential state + auth version; rotates: revokes current, links `ReplacedBySessionId`, issues new refresh + new access.
3. Host `AppendSessionCookies` (both cookies) → 204. Any failure deletes both cookies.
4. Logout: `POST /api/v1/session/logout` (ends sessions by refresh token and/or employee id from the access cookie, expires cookies).

Files: `Identity.Api/Controllers/BrowserSessionController.cs`, `Identity.Application/Sessions/{RefreshSession,EndBrowserSession}`, `Identity.Application/Policies/IdentityDurations.cs`, tests `tests/…FunctionalTests/BrowserSessionRefreshTests.cs`. Legacy body-token route `POST /api/v1/sessions/refresh` is `NotExposed`.

### (e) General authenticated API call after login

1. Main FE `frontend/src/shared/lib/api/client/api.client.ts`: `fetch(Host + path, {credentials:"include", headers:{"X-Requested-With":"fetch"}})`. Browser sends `identity_access` (host-only cookie).
2. Host pipeline order (`Program.cs`): `UseForwardedHeaders` → `UseExceptionHandler` → `UseRouting` → `UseCors` (allowlist: `Identity__InternalFrontendOrigin`, `Identity__MfaFrontendOrigin`, + dev localhost ports; `/api/v1/cms/*` additionally `Cors__PublicSiteOrigin`; credentials allowed) → `UseCsrfProtection` → `UseAuthentication` (`HumanAccessAuthenticationHandler`: cookie, else Bearer, else Chat hub token; RS256 validate) → `UseWorkerAuthentication` (no-op off `/internal-api`) → `UseChatEmployeeIdentity` → rate limiter → `UseAuthorization`.
3. `HumanAccessExternalRequestIdentityAccessor` produces the identity (`sub` = `employees.id`); `ICurrentEmployeeContextResolver` then loads employee (must be Active), roles, department, org groups from the DB. Authorization policies: `InternalAuthorizationPolicies.AuthenticatedInternalUser`, role/scope handlers, `CmsContentAuthorizationFilter`, `ChatAuthorization.Use`.
4. 401 handling: `AuthGate` calls `GET /api/v1/me` once at mount; any error ⇒ `window.location.replace(NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL)`. No refresh/retry (F9). After 15 min the next API call 401s with no recovery except a full page reload → `/me` fails → login.

---

## 4. Existing dev seeders (login-relevant)

`DevelopmentSeeding.SeedAsync` runs only when `IsDevelopment()`, in this order, at Host startup (after the DB is migrated; Host never auto-migrates):

| Seeder | Creates | Enough for a real login test? |
|---|---|---|
| `IdentityEmployeeSeeder` | Active employee `a2mby@a-square.org` / `12345678` (id `40000000-…-0001`, role `Employee`) via Organization's provisioning service + an identity link + a **password credential with no MFA** | **No.** Password step succeeds (`MFA_REQUIRED` + proof), but `mfa_methods` has no row, so `CompleteMfaChallengeHandler` cannot verify any code (no TOTP, no recovery codes) ⇒ `identity_mfa_failed` forever. The scripts' own hint says "MFA enrollment required before challenge succeeds". Useful only as the target of the activation/enrollment path **if** it were `PendingOnboarding`, which it is not (it is seeded Active). |
| `IdentityDevelopmentAdminSeeder` | Active employee `admin@a-square.org` (id `40000000-…-0000000000A1`, role `Administration`) with fixed password (`AdminPass1234!`), `MfaEnabled=true`, and a verified TOTP method whose secret is the documented RFC test secret `JBSWY3DPEHPK3PXP` (protected with Data Protection). Logs the email, password and TOTP secret at Warning. Re-runs reset the password hash and re-assert MfaEnabled. | **Yes for path (a), (d), (e)**, subject to F6 (ring must be the one that protected the stored secret; if the DB row pre-exists under a different ring the seeder will not repair it) and F7. Role is `Administration` only, so it does not exercise `HeadOfDepartment`/`Employee`/CEO paths. |
| `IdentityWorkerSeeder` | Worker rows from every `ZT/*/worker/{.env,.dev.vars}` that has both `WORKER_NAME` and non-blank `WORKER_SECRET_KEY` (first hit wins per name; `.env` before `.dev.vars`). Upserts hash; clears previous-secret overlap. | Yes for path (c), **only if** `.dev.vars` exist with secrets **before** Host startup (F1, F2). A later `.dev.vars` edit needs a Host restart (no file watcher). |
| `IdentityWebsiteBffMachineClientSeeder` | Machine client `main-website-api` with the hardcoded dev secret; rotates credential if the pepper changed. | Yes for the machine path; already consistent with Express `apps/api/.env`. |
| Others (`WebsitePublishedContentDevelopmentSeeder`, `ServicesDevelopmentSeeder`, `CareersDevelopmentSeeder`) | public-site content | Not auth-related. |

Gaps for a full-ecosystem login test:
- No seeded **`PendingOnboarding`** employee, so path (b) (activation → password → enrollment) cannot be exercised end-to-end without creating one through Organization/Employment Portal, or the Bootstrap CLI `dev-sample-seed` / manifest (not inspected in depth). Sending the mail also needs a working Resend key (`ResendEmailSender` in Development redirects to `Resend__DevelopmentRecipient`); with a dummy key the Host starts but the send throws (`ThrowExceptions = true`).
- No seeded non-admin employee **with** MFA (a2mby has none). Extending is one small change: give a2mby a verified TOTP method the same way the admin seeder does (or share its secret), plus optionally a HeadOfDepartment / CEO seed for authorization coverage.
- Admin TOTP secret is a constant: fine for local, must never reach shared environments (`ASPNETCORE_ENVIRONMENT=Development` gate is the only protection; the Render blueprint sets Production).

---

## 5. Existing dev startup scripts vs. what is missing

### 5.1 What they do (identical logic; mac uses `osascript` Terminal windows, win uses `start cmd /k`)

1. Copy `mfa/frontend/.dev.vars.example` → `.dev.vars`, `human-identity/frontend/.env.example` → `.env.local`, and the three worker `.dev.vars.example` → `.dev.vars`, **only if the target is absent**.
2. Print a reminder about `WORKER_SECRET_KEY` and the a2mby login.
3. Start, in separate terminals: Host (`--urls` `http://localhost:8080`; win also `127.0.0.1:8080`), then after a fixed 2 s delay HI worker, MFA frontend, MFA worker, Machine worker, HI frontend, main frontend (`npm run dev` in each).

Not started: Postgres, Express BFF / Main Website, edge gateway (correctly, prod only). The main frontend `.env.local` is **not** created by the scripts (its `.env.example` defaults match anyway because code has the same fallbacks).

### 5.2 What is missing

| Gap | Consequence | Ref |
|---|---|---|
| Generate three distinct `WORKER_SECRET_KEY`s into the three worker `.dev.vars` (and keep them out of git: `.dev.vars` is ignored by each worker's `.gitignore`) | All worker→Host calls 401 | F1/F2 |
| Generate/provide RSA key (`MFA_PENDING_PRIVATE_KEY` or `keys/*.pem`) | Host throws when first resolving the proof service (first login/`/me`) | F3 |
| Repo-root `.env` (or exported env) with valid `ConnectionStrings__InternalDatabase` (5433 dev DB), `Resend__ApiKey`/`FromName` dummies, `ASPNETCORE_ENVIRONMENT=Development` | Host fails `ValidateOnStart` | F4/F5 |
| Start Postgres and migrate before the Host | Host cannot seed | F5 |
| `npm install`/`npm ci` in 3 workers, 2 ZT frontends (main `frontend/` has `node_modules`) | `npm run dev` fails | F1 |
| Readiness waiting instead of `delay 2` (Host must have migrated + seeded before workers make calls; seeder must run **after** `.dev.vars` are written) | Race / first-request 401s | |
| Pin a single Data Protection ring path / single launch CWD | Silent TOTP failures after a re-launch from another directory | F6 |
| Set `NEXT_PUBLIC_MFA_USE_MOCK=false` in MFA FE `.dev.vars` | The shipped example already sets it; only matters if someone deletes the file and the default (mock **on**) applies | |
| Fix F7 (CSRF header on `session/establish`) and F8(i) stale continue URL | Real login can't complete / already-authenticated redirect 404s | code changes, not script |
| Windows `--urls` differs from mac (`127.0.0.1` also bound on Windows); worker examples use `127.0.0.1:8080`, FE examples use `localhost:8080` | Works today because cookies are host-scoped and the Host binds both; mixing `127.0.0.1` and `localhost` for the **browser-facing** URL would split cookies | pick one for browser-facing URLs |
| Machine/BFF stack (Express `apps/api`, `apps/web`) is not started and `apps/web` shares `:3000` | Cannot test machine path end-to-end from the scripts | F10 |
| Health/status check script (curl `/health/ready`, `/api/health` on 8787/8788/8789, TCP for the Next apps) | No fast "is everything up" signal | |

---

## 6. Pieces for Tasks 2–5 to rely on

- Secrets to generate per machine: 3 worker secrets (distinct), 1 RSA key pair, (optional) pepper; everything else is either a dev constant or an origin.
- Seed logins available today: `admin@a-square.org` (full MFA-capable) and `a2mby@a-square.org` (password only). Values are in `IdentityDevelopmentAdminSeeder` / `IdentityEmployeeSeeder` (dev-only constants committed to the repo).
- Ordering constraint: Postgres up → migrate → write `.dev.vars` → start Host (seeds workers from those files) → start workers/frontends.
- Verified vs. inferred: everything above is from reading code and config. **Nothing was executed**, so F7 (CSRF 400 on session establish) and F6 (ring mismatch) are static findings that need a run to confirm. The existing `identity-infrastructure-debug-audit.md` runtime log is empty and offers no confirmation either.
