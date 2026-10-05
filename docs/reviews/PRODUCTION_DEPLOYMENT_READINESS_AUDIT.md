# ASquare-System — Production Deployment Readiness & Architecture Audit

> **Status update, 2026-10-05:** the code-level fixes this audit called for have since been implemented —
> Blocker 1 (Data Protection key persistence: now `PersistKeysToDbContext` + certificate outside Development,
> `Program.cs`), Blocker 5 (Access Portal `workers_dev`/`preview_urls` lockdown), the `output: "standalone"` and
> Docker `HEALTHCHECK` items, the `SslMode=Require` connection-string guidance, and the D-038 `/storage` doc
> drift. Blocker 12 (Machine Identity production routing) was deliberately **not** implemented — it needs a
> product decision the repository doesn't resolve; see `infrastructure/cloudflare/zero-trust-environment/machine-identity/README.md`'s
> "Open question" section. Everything else below (infrastructure provisioning, the 4-vs-2-domain question,
> account setup) is unchanged and still describes the real current state. The analysis itself is left as
> originally written — this note only marks what moved.

- Scope: **ASquare-System repository only.** The Main Website repository was not inspected and is not referenced.
- Method: direct inspection of source, config, Dockerfiles, `wrangler.jsonc`, `render.yaml`, and the repository's own decision records (`docs/internal-system/decisions/`) and audit docs (`docs/security/`). Every claim below cites a file path (and line, where it matters). Nothing here was implemented or modified — this is read-only analysis.
- Headline finding: **this is not a greenfield audit.** The team has already written most of the target architecture down (`docs/internal-system/decisions/D-038-PRODUCTION-DEPLOYMENT-BOOTSTRAP-AND-MIGRATIONS.md`, `docs/internal-system/deployment/RENDER_SETUP.md`, `infrastructure/cloudflare/zero-trust-environment/DEPLOYMENT.md`, `infrastructure/cloudflare/tunnel/README.md`, `docs/internal-system/AUTHENTICATION_HANDOFF_CONTRACT.md`, `docs/security/mfa-pending-proof.md`) and the code mostly matches those docs. `render.yaml` itself is explicitly marked **"PREPARED, NOT YET APPLIED"** (`render.yaml:1`). This audit verifies that claim against the actual code and lists what is still missing.

---

## 1. Executive Summary

The system is **architecturally close** to production-ready and **operationally not deployed**. Nothing has been created in Render or Cloudflare yet (`docs/internal-system/deployment/RENDER_SETUP.md:3`, `infrastructure/cloudflare/tunnel/README.md` assumes a fresh tunnel). The backend, the Cloudflare Workers, and the Docker images are each individually in good shape; what's missing is almost entirely **infrastructure provisioning and two pieces of unwritten code**, not a redesign.

**What's genuinely solid:**
- File storage is already B2-only with no local-disk fallback (`src/Modules/FileStorage/.../BackblazeB2ObjectStore.cs`) — the "files must not be stored locally" requirement is already met in code, not just planned.
- ClamAV fails **closed** (any error, timeout, or non-`OK` reply → `FileScanVerdict.Failed`, never silently `Clean`) — `FileScanners.cs:56-61`.
- Workers already use `workers_dev: false` / `preview_urls: false` and Cloudflare **Service Bindings** (not public HTTP) for worker-to-worker calls — `edge-gateway/wrangler.jsonc:7-37`.
- The backend is deny-by-default (every endpoint requires auth unless explicitly `[AllowAnonymous]`) — `InternalAuthorization.cs:68-81`.
- `/internal-api/*` (the surface Workers call) is bearer-token-gated and per-worker route-restricted, not just "any valid worker can call anything" — `WorkerAuthenticationMiddleware.cs:38`.
- The backend's Dockerfile is a clean multi-stage, non-root build (`USER $APP_UID`) listening on `8080` — `src/A.Square.InternalSystem.Host/docker/Dockerfile`.
- Migrations are **not** run automatically at Host startup (no `Database.MigrateAsync()` call anywhere in `Program.cs` or Host startup path) — avoids the classic "two instances race to migrate" failure mode, though it does mean migrations are a manual/runbook step (by design, per D-038).

**What's genuinely missing (the real blockers):**
1. **Data Protection keys are not durable.** The Host still calls `FileSystemXmlRepository` (`IdentityInfrastructureServiceCollectionExtensions.cs:83-87`), i.e. `PersistKeysToFileSystem`-equivalent, not the `PersistKeysToDbContext` that D-038 requires. On Render, the container filesystem does not survive a redeploy — every redeploy would silently invalidate every encrypted MFA TOTP secret. **Do not enable real MFA enrollment before this is fixed.** This is code that does not exist yet, not a config value. (`render.yaml:98-100` explicitly documents this gap.)
2. **Render's private-network CIDR is unknown and cannot be known until the Render private network already exists.** `Edge__TrustedProxyNetworks__0` defaults to an unsourced `10.0.0.0/8` guess (`EdgeServiceCollectionExtensions.cs:17`). This value gates which peer is trusted for `CF-Connecting-IP` (used by the rate limiter and, more importantly, anything inferring the real client address). Wrong in one direction = IP spoofing is possible from other Render tenants; wrong the other direction = the real proxy is untrusted.
3. **Nothing is actually deployed.** No Cloudflare tunnel exists, no Render Blueprint has been applied, no Workers have been published, no DNS points anywhere. This is a "turn the crank" blocker, not a design blocker, but it means **zero** of this can be smoke-tested until infrastructure accounts are created.
4. **The target architecture in this prompt (only `app.a-square.org` + `api.a-square.org` public) does not match what the repository actually implements.** The repo deliberately exposes **four** public hostnames: `app.a-square.org`, `api.a-square.org`, `human-identity.a-square.org`, and `mfa.a-square.org` (`infrastructure/cloudflare/zero-trust-environment/DEPLOYMENT.md:9-18`). This is a real architectural decision already made and partly built, not an oversight — see §4 for the exact tension and what each option costs.
5. **No automated deploy pipeline.** CI (`​.github/workflows/internal-foundation.yml`) builds and tests the backend and generates frontend API types; it does **not** deploy anything to Render or run `wrangler deploy`. All deploys are manual, per the runbooks.

**Verdict in one line:** code-level security posture is good; the gap is almost entirely "this has never been turned on," plus one real code gap (Data Protection persistence) that must be closed before MFA can be trusted in production.

---

## 2. Repository Deployment Inventory

| Area | Path | Notes |
|---|---|---|
| .NET Host | `src/A.Square.InternalSystem.Host/` | ASP.NET Core 10, single deployable, owns all business modules |
| Business modules | `src/Modules/*` | Identity, FileStorage, Chat, Projects, FilesRepository, EmploymentPortal, etc. — all in-process, not separate services |
| Internal frontend | `frontend/` | Next.js app, the main internal UI (`app.a-square.org`) |
| Edge Gateway Worker | `infrastructure/cloudflare/zero-trust-environment/edge-gateway/` | Sole public Worker; routes `human-identity.a-square.org` and `mfa.a-square.org` via Service Bindings |
| Human Identity Worker + frontend | `infrastructure/cloudflare/zero-trust-environment/human-identity/{worker,frontend}/` | Login, activation, password reset |
| MFA Worker + frontend | `infrastructure/cloudflare/zero-trust-environment/mfa/{worker,frontend}/` | TOTP enroll/challenge, pending-proof relay |
| Machine Identity Worker | `infrastructure/cloudflare/zero-trust-environment/machine-identity/worker/` | Machine-client credential exchange; **no public hostname, Service Binding only** |
| Access Portal Worker | `infrastructure/cloudflare/zero-trust-environment/access-portal/worker/` | **Scaffold, postponed, not on the live path** (`access-portal/README.md:3-5`) |
| Cloudflare Tunnel | `infrastructure/cloudflare/tunnel/` | Token-based remotely-managed tunnel compose for backend + main frontend |
| Render blueprint | `render.yaml` | Prepared, not applied; declares Host, ClamAV, cloudflared, Postgres only — **no frontends yet** |
| Dev stack | `docker-compose.dev.yml` | The only full-stack compose file; local-dev only |
| Standalone infra composes | `docker/infrastructure/{postgres,clamav}/docker-compose.yml` | Dev convenience, not production |
| Decision records | `docs/internal-system/decisions/D-*.md` | Authoritative source of "what was decided and why"; D-037 and D-038 are the two load-bearing ones for this audit |
| Deployment docs | `docs/internal-system/deployment/{RENDER_SETUP,LOCAL_DEVELOPMENT}.md` | First-party runbooks, already largely correct |
| Security audit docs | `docs/security/{mfa-pending-proof,data-protection-key-revocation,identity-infrastructure-debug-audit}.md` | Record real incidents and their current status |

No separate "api/edge gateway" Worker exists for `api.a-square.org` traffic — that hostname is **entirely owned by the Cloudflare Tunnel**, not by any Worker (see §9/§10).

---

## 3. Current Architecture (as implemented, not as intended)

```text
Browser
  │
  ├── app.a-square.org ───────────────► Cloudflare Tunnel ──► asquare-frontend:3002 (Next.js)
  │                                                                      │
  ├── api.a-square.org ───────────────► Cloudflare Tunnel ──► asquare-backend:8080 (.NET Host)
  │                                                                      ▲
  ├── human-identity.a-square.org ────► Edge Gateway Worker             │  /internal-api/* (bearer worker secret)
  │                                       │  Service Binding            │
  │                                       ├─► asquare-human-identity-frontend (private Worker)
  │                                       └─► asquare-human-identity-api (private Worker) ──────┘
  │
  └── mfa.a-square.org ───────────────► Edge Gateway Worker
                                          │  Service Binding
                                          ├─► asquare-mfa-frontend (private Worker)
                                          └─► asquare-mfa-api (private Worker) ──────► /internal-api/* ──┘

asquare-machine-identity-api (private Worker) ──► /internal-api/* ──► backend
  (reachable only via Service Binding from the edge gateway / other trusted Workers — no public hostname)
```

Four public hostnames exist today by design: `app`, `api`, `human-identity`, `mfa` (`DEPLOYMENT.md:9-18`). `api.a-square.org` and `app.a-square.org` are **reserved for Cloudflare Tunnel** and explicitly must never be attached as Edge Gateway routes (`DEPLOYMENT.md:20`); `human-identity.a-square.org` and `mfa.a-square.org` are explicitly **not** routed through the tunnel (`infrastructure/cloudflare/tunnel/README.md:18-19`). The two paths (Workers vs. Tunnel) are cleanly separated and do not overlap — this is good hygiene, but it is a 4-hostname model, not a 2-hostname model.

---

## 4. Intended Production Architecture — and the conflict with the brief

The brief's target is exactly two public application domains: `app.a-square.org` and `api.a-square.org`, with Human Identity, MFA, and Machine Identity staying non-public and reached only through those two entry points.

The repository's actual, already-partially-built target (`DEPLOYMENT.md`, `AUTHENTICATION_HANDOFF_CONTRACT.md`) is **four** public hostnames, with a documented rationale:

- `api.a-square.org` / `app.a-square.org` — Cloudflare Tunnel → .NET Host / main frontend. Matches the brief exactly.
- `human-identity.a-square.org` / `mfa.a-square.org` — a single public Worker (`asquare-edge-gateway`) that owns both DNS routes and **internally** forwards to four *private* Workers (`asquare-human-identity-frontend`, `asquare-human-identity-api`, `asquare-mfa-frontend`, `asquare-mfa-api`) via Service Bindings. None of those four private Workers is independently public (each has `workers_dev: false`, `preview_urls: false`, no `routes` — `human-identity/worker/wrangler.jsonc:8-9`, `human-identity/frontend/wrangler.jsonc:6-7`, `mfa/worker/wrangler.jsonc:8-9`, `mfa/frontend/wrangler.jsonc:6-7`).

This **does** satisfy the brief's narrower rule — *"Human Identity, MFA, and Machine Identity should NOT become independently public Workers"* — at the Worker level: only `asquare-edge-gateway` is public; the four auth Workers are private and reachable only via its Service Bindings. Machine Identity additionally has **no public hostname at all**, public or gatewayed (`machine-identity/worker/wrangler.jsonc` — no `routes` block, not referenced in `edge-gateway/src/routing/*`).

What it does **not** satisfy is the brief's stricter rule of *exactly two* public domains. `human-identity.a-square.org` and `mfa.a-square.org` are public DNS names a browser navigates to directly (login page, TOTP challenge page) — they are user-facing pages, not backend APIs, so collapsing them under `app.a-square.org` would mean either (a) reverse-proxying `/login` and `/mfa` paths on `app.a-square.org` back to these Workers via more Service Bindings (architecturally fine, but requires rewriting the edge gateway's routing and every `NEXT_PUBLIC_*` URL that currently points at `human-identity.a-square.org` / `mfa.a-square.org` across both the Next.js apps and the Workers — a real, multi-file change, not a config flip), or (b) accepting the 4-hostname model as-is.

**This is a product decision, not a code defect.** The current implementation is internally consistent and already tested (`tests/A.Square.InternalSystem.FunctionalTests/WorkerAuthenticationTests.cs`, `edge-gateway/tests/*.spec.ts`). I have not changed anything; flagging this tension is the point of this audit. If the two-domain rule is non-negotiable, treat it as a scoped follow-up change, not part of the current go-live.

```text
Target per the brief (2 public domains):          Target as actually built (4 public domains):
Internet                                           Internet
  │                                                   │
  ├─ app.a-square.org ─► Edge/Human Identity          ├─ app.a-square.org ─► Tunnel ─► frontend
  └─ api.a-square.org ─► API/Machine Identity         ├─ api.a-square.org ─► Tunnel ─► backend
       │                     │                        ├─ human-identity.a-square.org ─► Edge Gateway ─► private Workers
       └────────┬────────────┘                        └─ mfa.a-square.org ───────────► Edge Gateway ─► private Workers
            Cloudflare Tunnel                               (machine-identity: no public hostname, Service Binding only)
                 │
          Private Render network
                 │
            .NET System Host
```

---

## 5. Worker-by-Worker Analysis

| Worker | `name` | Public? | `workers_dev` | `preview_urls` | Routes | Service Bindings (→) | Backend auth |
|---|---|---|---|---|---|---|---|
| Edge Gateway | `asquare-edge-gateway` | **Public** (sole public Worker) | `false` | `false` | `human-identity.a-square.org/*`, `mfa.a-square.org/*` (`edge-gateway/wrangler.jsonc:39-48`) | `HUMAN_IDENTITY_FRONTEND`, `HUMAN_IDENTITY_API`, `MFA_FRONTEND`, `MFA_API`, `MACHINE_IDENTITY_API` (`edge-gateway/wrangler.jsonc:17-38`) | None directly — pure router (`forward.ts:1-3` just calls `worker.fetch(request)`) |
| Human Identity API | `asquare-human-identity-api` | Private | `false` | `false` | none | n/a (called *by* edge gateway) | Bearer `WORKER_SECRET_KEY` to `/internal-api/v1/auth/*`, `/internal-api/v1/activation/*` (`human-identity/worker/src/infrastructure/internal-api/worker-secret.ts:1-8`, `internal-api.config.ts:5-13`) |
| Human Identity Frontend | `asquare-human-identity-frontend` | Private | `false` | `false` | none | n/a | N/A (static/SSR Worker, no backend bearer) |
| MFA API | `asquare-mfa-api` | Private | `false` | `false` | none | n/a | Bearer `WORKER_SECRET_KEY` to `/internal-api/v1/mfa/*` |
| MFA Frontend | `asquare-mfa-frontend` | Private | `false` | `false` | none | n/a | N/A |
| Machine Identity API | `asquare-machine-identity-api` | **Fully private — no public hostname even via the gateway** | `false` | `false` | none | n/a | Bearer `WORKER_SECRET_KEY` to `/internal-api/v1/machine-clients/authenticate` (`machine-identity/worker/src/infrastructure/internal-api/internal-api.client.ts:11-28`) |
| Access Portal | `asquare-access-portal` | **Scaffold, not deployed, not on the live path** (`access-portal/README.md:3`) | **unset** (no `workers_dev`/`preview_urls` key at all — `access-portal/worker/wrangler.jsonc`) | **unset** | none | none | None — only a `/health` stub (`access-portal/worker/src/presentation/http/app.ts:8-14`) |

**Worker-to-worker and worker-to-backend mechanism:** the edge gateway calls private Workers exclusively through Cloudflare **Service Bindings** (`Fetcher` interfaces bound in `wrangler.jsonc`, invoked as `worker.fetch(request)` — `handle-request.ts:21,33`, `forward.ts:1-3`). This never touches the public internet. Each private Worker then calls the .NET backend over plain `fetch()` to `BACKEND_BASE_URL` (`https://api.a-square.org` in production), authenticated with a per-worker `Authorization: Bearer <WORKER_SECRET_KEY>` header read from `process.env` (never from a `vars` block, so it never ships in the built Worker's visible config — `worker-secret.ts`). This is a public-internet hop (to the Tunnel's hostname), but it is bearer-token-gated and the comment in `AUTHENTICATION_HANDOFF_CONTRACT.md:10` is explicit that this is accepted for launch ("mTLS deferred, not rejected").

**Findings:**
- The "Human Identity/MFA/Machine Identity must not be independently public" rule **is satisfied** at the Worker level. Evidence: every one of the five backing Workers has `workers_dev: false` + `preview_urls: false` + no `routes`, confirmed by direct read of each `wrangler.jsonc`.
- **`asquare-access-portal`'s `wrangler.jsonc` sets neither `workers_dev` nor `preview_urls`.** Wrangler's default for `workers_dev` when omitted is effectively "on" — if anyone runs `wrangler deploy` from that directory without first adding these keys, it would get a `*.workers.dev` URL. It is currently a `/health`-only Express stub with zero auth logic (`access-portal/worker/src/presentation/http/app.ts`), so the blast radius today is low, but this is the one Worker config in the repo that does not follow the "every Worker sets `workers_dev:false`/`preview_urls:false` explicitly" pattern the rest of the codebase uses consistently. **Fix before anyone deploys it, even as a scaffold.**
- The edge gateway declares a `MACHINE_IDENTITY_API` Service Binding (`edge-gateway/wrangler.jsonc:34-37`) that is never referenced in its routing code (`handle-request.ts` only branches on `human-identity`/`mfa` hosts). This is a dead/unused binding — not a security problem (an unused binding grants no new reachability by itself), but worth removing or wiring up intentionally so the config doesn't imply a routing path that doesn't exist.
- **Machine Identity Worker has no externally reachable entry point at all today, which is likely a real blocker, not just unused config.** Per `machine-identity/README.md`, its documented production caller is the Main Website's Express BFF — a plain Node process outside Cloudflare, which structurally cannot use a Service Binding (those only resolve between Workers on the same Cloudflare account). With no `routes`, no `custom_domains`, and the dead edge-gateway binding above, there is currently **no HTTPS path for that external, non-Worker caller to reach `asquare-machine-identity-api` in production at all**. `DEPLOYMENT.md`'s hostname table also has no production value for `MACHINE_IDENTITY_BASE_URL`. If the Main Website is still expected to call this Worker directly, it needs either a dedicated route/custom domain (which would be a 5th public hostname, with its own auth story) or a different integration path — this is an open decision, not a one-line config fix. See Blocker 12.
- No worker trusts Cloudflare- or caller-supplied headers for identity. `AUTHENTICATION_HANDOFF_CONTRACT.md:9` states explicitly: *"Cloudflare is not an identity source... No `Cf-Access-*` header is trusted."* Confirmed nothing in the Worker or backend code reads `Cf-Access-*`.

---

## 6. Frontend Deployment Analysis (internal `frontend/` app)

- **Build model:** standard Next.js server (`next start`), not a standalone/static export — `next.config.mjs` sets no `output: "standalone"`. The Dockerfile instead copies the full `node_modules` tree into the final stage (`frontend/docker/Dockerfile:33-37`), which works but produces a larger image than the standalone mode D-038 called for (`D-038:25` lists "Next.js `output: "standalone"` for both frontends" as a required artifact that doesn't exist yet). **Not a blocker — `next start` is a supported production mode — but it's a known, named gap versus the decision record.**
- **Dockerfile is production-ready otherwise:** multi-stage (`deps` → `build` → `final`), runs as `USER node` (non-root), `EXPOSE 3002`, binds `0.0.0.0:3002`, build args for the two `NEXT_PUBLIC_*` values baked in at build time (`frontend/docker/Dockerfile:1-41`).
- **API base URL:** the frontend calls the API directly cross-origin (`NEXT_PUBLIC_INTERNAL_API_URL`, default `https://api.a-square.org` — `frontend/docker/Dockerfile:18`), with `credentials: "include"`, matching `AUTHENTICATION_HANDOFF_CONTRACT.md:31` ("Browsers call the API host directly... there is no same-origin `/api` rewrite"). No same-origin reverse proxy is assumed.
- **No secret leakage to the browser found.** Only two `NEXT_PUBLIC_*` variables are referenced in `src/` (`NEXT_PUBLIC_INTERNAL_API_URL`, `NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL`), both are non-secret URLs, and both have safe localhost fallbacks for dev only (`frontend/src/shared/lib/api/api.config.ts:1`, `frontend/src/shared/config/auth.config.ts:3`).
- **Auth gating:** there is **no `middleware.ts`** in `frontend/src/` — route gating is not done at the Next.js edge layer. The app relies on cookie-based session calls to the API (`/api/v1/me`) and client-side redirect to `NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL` on 401, consistent with the documented "on a 401, refresh once, retry, else redirect to human-identity login" flow (`AUTHENTICATION_HANDOFF_CONTRACT.md:35`).
- **Hardcoded localhost found only in intended fallback positions** — `DEFAULT_LOCAL_INTERNAL_API_BASE_URL = "http://localhost:8080"` (`api.config.ts:1`) and `"http://localhost:3000/login"` (`auth.config.ts:3`) — both are `??` fallbacks behind the `NEXT_PUBLIC_*` env vars, not unconditional. `.env.example` itself correctly documents these as local-only (`frontend/.env.example:2-3`).
- This frontend sits behind `app.a-square.org` via the Cloudflare Tunnel (§10), **not** behind a Worker — confirmed by `infrastructure/cloudflare/tunnel/README.md:34-37` and `docker-compose.yml:40-57` (`asquare-frontend` service built from `frontend/docker/Dockerfile`, exposed only to the Docker network, no host port published).

**Verdict: NEARLY READY.** Works as-is; `output: "standalone"` is a real but non-blocking optimization gap against D-038.

---

## 7. .NET Backend Deployment Analysis

**Startup pipeline order** (`Program.cs:92-117`, comment confirms this is intentional): `UseForwardedHeaders()` → HSTS (non-Development only) → exception handler → routing → CORS → CSRF → chat-bearer-redaction → authentication → worker-authentication → chat-employee-identity → rate limiting → authorization → chat operational limits → health checks → controllers.

- **CORS** is config-driven, not hardcoded or wildcard. `InternalCorsPolicyProvider` (`InternalCorsPolicyProvider.cs:22-43`) builds two named policies: the internal-app origin set gets every route; the internal-app origins **plus** `Cors:PublicSiteOrigin` get `/api/v1/cms/*` only. Origins resolve from `Identity:InternalFrontendOrigin` / `Identity:MfaFrontendOrigin` config, with a hardcoded localhost dev-only fallback list (`InternalFrontendOrigins.cs:15-25`). `Cors:PublicSiteOrigin` has **no default** — unset grants the public site nothing (`InternalFrontendOrigins.cs:34-39`). `AllowCredentials()` is set, matching cookie-based auth.
- **Cookies** are host-only, never `.a-square.org` (`AUTHENTICATION_HANDOFF_CONTRACT.md:30`, confirmed by `BrowserSessionController.cs:138-146` — no `Domain` is ever set on `CreateCookieOptions`). `HttpOnly = true`, `SameSite = Lax`, `Secure` is true whenever not in Development or the request is already HTTPS (`BrowserSessionController.cs:120`) — correct behind a TLS-terminating proxy (Render + Tunnel), since `Request.IsHttps` is false there by itself. Access cookie path `/`, refresh cookie path-scoped to the refresh route only.
- **CSRF**: every state-changing request must send `X-Requested-With: fetch` (a non-simple header forcing a CORS preflight) plus `Content-Type: application/json` (or `multipart/form-data` only on an explicit upload-route allowlist) — `CsrfProtectionMiddleware.cs:12-110`. `/internal-api/*` and `/hubs/*` are exempt by design, since those authenticate with bearer tokens, not cookies (`CsrfProtectionMiddleware.cs:51-57`).
- **Forwarded headers / trusted proxy**: configured (`EdgeServiceCollectionExtensions.cs`), trusts only `Edge:TrustedProxyNetworks` (default `10.0.0.0/8`), reads the client IP from `CF-Connecting-IP` specifically (not a generic `X-Forwarded-For` chain) — correct intent for a Cloudflare-fronted, Render-hosted service, but **the default CIDR is an unverified guess** and the real Render private-network range is only knowable after the Render private network exists (see Blocker list). An empty value makes the Host **refuse to start** (`EdgeServiceCollectionExtensions.cs:53-59`, `59`) — a safe failure mode, not silent.
- **Data Protection**: `services.AddDataProtection()` + a custom `FileSystemXmlRepository` pointed at `keys/data-protection` relative to the content root or a pinned directory (`IdentityInfrastructureServiceCollectionExtensions.cs:65-87`, `240-253`). **This is filesystem persistence, and Render's container filesystem is not durable across redeploys** unless a persistent disk is mounted at that exact path — and `render.yaml` declares **no disk** for `asquare-host` (confirmed: no `disk:` key anywhere in `render.yaml`). D-038 specifies replacing this with `PersistKeysToDbContext` + a Render secret-file certificate; **that code does not exist in this repository today.**
- **Health checks**: `/health/live` (always-true liveness, `AllowAnonymous`) and `/health/ready` (checks only health checks tagged `ReadyHealthCheckTag`, i.e. dependency checks — DB) — `HealthCheckEndpointExtensions.cs:10-19`. Render private services don't support `healthCheckPath`, so these must be checked by hand per `RENDER_SETUP.md:24`.
- **SignalR**: `AddSignalR()` with **no backplane** (no Redis/Azure SignalR reference anywhere in `src/`) — `ChatApiServiceCollectionExtensions.cs:11`. Single-instance only; this is accepted for launch per D-038 ("SignalR has no backplane") and is consistent with the single-instance Render private-service model already chosen.
- **Hosted/background services found**: `ChatAttachmentReconciliation`, `NotificationOutboxBackgroundService`, `AttachmentScanBackgroundService` (all under `src/Modules/Chat/...Infrastructure` and `src/Modules/Website/Submissions/...Infrastructure`). None reference a local filesystem path; all operate against the database/B2.
- **Migrations**: the Host **never** calls `Database.MigrateAsync()` at startup. Only `Bootstrap.Cli migrate` does (`src/Tools/A.Square.InternalSystem.Bootstrap.Cli/Program.cs:160`), and that command is Development-only-guarded per D-038. Production migrations are an explicit, idempotent `dotnet ef migrations script --idempotent` run by hand by the named maintainer (Amby), with a mandatory manual backup first (`D-038` decision table). This avoids the "two instances race to auto-migrate" failure class entirely, by design.
- **Deny-by-default authorization**: confirmed — any endpoint without explicit `[Authorize]`/`[AllowAnonymous]` metadata falls back to `AuthenticatedInternalUser`, and an unauthenticated hit on an *unmapped* route returns 404 instead of leaking a 401 (`InternalAuthorization.cs:36-59`, `68-80`).
- **`/internal-api/*` gate**: `WorkerAuthenticationMiddleware` requires a valid worker bearer token for every `/internal-api/*` path and **additionally checks a per-worker route allowlist** (`WorkerRouteAccess.IsAllowed(workerName, path)` — `WorkerAuthenticationMiddleware.cs:38`), so even a valid, non-compromised worker secret for (say) the MFA worker cannot call machine-client routes. This is a real least-privilege boundary, not just "any worker can call anything."

**Verdict: NEARLY READY.** The only hard blocker here is Data Protection persistence (§Blockers #1). Everything else is config-correct and only needs real values.

---

## 8. Render Architecture

`render.yaml` (`render.yaml:1-130`) declares exactly four resources, explicitly scoped: *"Host, cloudflared, clamd and Postgres only... the two frontends... are deliberately not declared yet"* (`render.yaml:7-8`).

| Service | `type` | Public? | Port | Dockerfile / image | Health check | Key env vars (names only) |
|---|---|---|---|---|---|---|
| `asquare-host` | `pserv` | **Private** — no public Render URL | 8080 | `src/A.Square.InternalSystem.Host/docker/Dockerfile`, context `.` | manual `/health/live`, `/health/ready` (private services can't use `healthCheckPath`) | `ConnectionStrings__InternalDatabase`, `Identity__CeoBootstrap__*`, `Edge__TrustedProxyNetworks__0`, `FileStorage__Scanner__*`, `FileStorage__BackblazeB2__*`, `Chat__*`, `Resend__*`, `Turnstile__SecretKey`, `Identity__*Origin`, `Cors__PublicSiteOrigin`, `MACHINE_CLIENT_SECRET_PEPPER`, `MFA_PENDING_PRIVATE_KEY` |
| `asquare-clamd` | `pserv` | Private | 3310 (implicit, clamd default) | image `clamav/clamav:stable` | none declared | none (no secrets needed) |
| `asquare-cloudflared` | `worker` (no port, no public URL) | N/A — outbound-only | — | image `cloudflare/cloudflared:latest`, command `tunnel --no-autoupdate run` | n/a | `TUNNEL_TOKEN` |
| `asquare-internal-db` | managed Postgres | Private (`ipAllowList: []` blocks all external connections) | 5432 | — | Render-managed | credentials exposed to `asquare-host` via `fromService`/manual |

**Backend port exposure: confirmed never public.** `asquare-host` is `type: pserv` (private service — Render does not assign it a public URL at all, by design of the `pserv` type), and the companion Tunnel compose file explicitly notes *"Intentionally not publishing host ports... reachable only on the Docker network"* (`infrastructure/cloudflare/tunnel/docker-compose.yml:33-37`, `expose: ["8080"]` not `ports:`).

**Tunnel wiring**: `asquare-cloudflared` is `type: worker` (background worker, no port) running `dockerCommand: tunnel --no-autoupdate run` with only `TUNNEL_TOKEN` as config — this is the **remotely-managed, token-based tunnel model** requested, with ingress (`api.a-square.org → http://asquare-host:8080`) configured in the Cloudflare dashboard, not in a checked-in `config.yml` (`render.yaml:150-158` comment block; confirmed no `config.yml` exists anywhere in `infrastructure/cloudflare/tunnel/`, only `.env.example`). One caveat the repo itself flags: *"Whether Render appends \[`dockerCommand`\] to the image ENTRYPOINT the same way \[as Compose's `command:`\] is unverified: check the worker's first-start logs"* (`render.yaml:157-158`) — worth a smoke test on first deploy, not a design flaw.

**Target hostname mismatch to fix during setup, not in code**: the local Docker-Compose Tunnel setup uses `asquare-backend:8080` as the origin hostname (`infrastructure/cloudflare/tunnel/docker-compose.yml:13`, Docker Compose service name), but on Render the equivalent private-service hostname is `asquare-host:8080` (the Render service's own `name:`). `RENDER_SETUP.md:21` already calls this out explicitly: *"The existing compose file uses `asquare-backend:8080`; that name does not exist on Render."* **Action item for the dashboard tunnel-ingress step, not a code change.**

**ClamAV**: never given a public port anywhere (`render.yaml` `asquare-clamd` has no `routes`/exposed port declaration beyond the implicit private-network reachability; `docker-compose.dev.yml` only publishes `3310` to the host for local dev convenience, not in any production file).

**Docker architecture pattern**: confirmed **no single root Dockerfile**. Each deployable owns its own: `src/A.Square.InternalSystem.Host/docker/{Dockerfile,Dockerfile.dev}`, `frontend/docker/{Dockerfile,Dockerfile.dev}`, and each Worker/Worker-frontend under `infrastructure/cloudflare/zero-trust-environment/*/{worker,frontend}/docker/`. `docker-compose.dev.yml` itself documents this explicitly: *"there is no production docker-compose.yml... Production images... are built and deployed independently of this file and of each other"* (`docker-compose.dev.yml:9-14`). This matches the "no giant root Dockerfile" requirement.

**Startup ordering**: in `docker-compose.dev.yml`, `backend` depends on `postgres` with `condition: service_healthy` (`docker-compose.dev.yml:72-74`); ClamAV has its own healthcheck but nothing explicitly waits on it before starting (the backend treats ClamAV as a runtime dependency, not a startup gate — consistent with "fail closed per-request" rather than "refuse to boot," which is the right call since ClamAV signature download can take minutes on first start). On Render, `asquare-host` has no declared `dependsOn`/ordering against `asquare-clamd` or the database either — acceptable given the fail-closed scanner and the Host's own `/health/ready` gate, but worth confirming during the first real deploy.

**Verdict: NEARLY READY.** The Blueprint is well-designed and internally consistent; it just hasn't been applied, and three `sync: false` values genuinely cannot be filled in before the Render account/private network exist.

---

## 9. Cloudflare Architecture

Already covered in detail in §5. Summary of what's config-complete vs. what's pending:

**Already correct in `wrangler.jsonc` across the board:**
- `workers_dev: false` + `preview_urls: false` on every real (non-scaffold) Worker.
- `compatibility_date` pinned, not floating.
- Secrets (`WORKER_SECRET_KEY`) deliberately kept out of `vars` — "use Cloudflare Secrets in production and `.dev.vars` locally" is a repeated comment across every worker config (`mfa/worker/wrangler.jsonc`, `human-identity/worker/wrangler.jsonc`, `machine-identity/worker/wrangler.jsonc`).
- Service Bindings used for all worker-to-worker calls; the only Workers with `routes` are the edge gateway (for `human-identity`/`mfa`).

**Still pending (infrastructure, not code):**
- No Worker has actually been deployed (`npm run deploy` never run against a real account per the repo's own status).
- DNS has not been created.
- The deploy order is documented (`DEPLOYMENT.md:45-48`, `tunnel/README.md:138-141`: private Workers → edge gateway → Tunnel compose) but has never been executed.
- `asquare-access-portal`'s `wrangler.jsonc` needs `workers_dev: false` / `preview_urls: false` added before anyone runs `wrangler deploy` in that directory, even though it's a scaffold with no live traffic intended (§5 finding).

---

## 10. Tunnel Architecture

Confirmed clean separation of concerns:

```text
api.a-square.org / app.a-square.org   (DNS, Cloudflare dashboard ingress — not in this repo)
          │
   Cloudflare Tunnel (remotely managed, TUNNEL_TOKEN)
          │
     cloudflared container  (no port, outbound-only, `tunnel --no-autoupdate run`)
          │
   Render private network (or `asquare-internal` Docker network in the standalone Compose form)
          │
   ┌──────┴──────┐
   │             │
asquare-host   asquare-frontend
  :8080           :3002
```

- **No `config.yml` exists anywhere in the repo**, confirmed by directory listing of `infrastructure/cloudflare/tunnel/` — only `.env.example`, `.gitignore`, two compose files, and `README.md`. This matches "remotely-managed tunnel using a tunnel token" exactly; `tunnel/README.md:21-30` explains the choice directly ("A checked-in `config.yml` + credentials JSON would be redundant and riskier").
- Expected private target is `http://asquare-backend:8080` in the **local/standalone Compose form** (`docker-compose.yml:13`) but must become `http://asquare-host:8080` on Render, since Render names the private service `asquare-host`, not `asquare-backend` — this is a dashboard-ingress detail to get right during setup, already flagged in the repo's own docs (`RENDER_SETUP.md:21`).
- Backend port is never published to the host in any production-path compose/Render file (`expose: ["8080"]`, not `ports:` — `tunnel/docker-compose.yml:35-36`; `pserv` type on Render has no public port at all).
- `docker-compose.local.yml` exists specifically to **optionally** publish port 8080 for local debugging (`tunnel/README.md:47,96-99`) — clearly separated from the production compose file, not accidentally mixed in.
- Health checks: no explicit healthcheck wired into the Tunnel compose for `asquare-backend` beyond Docker's implicit process liveness; `cloudflared`'s `depends_on: condition: service_started` (not `service_healthy`) means cloudflared can start connecting before the backend is actually ready to serve (`tunnel/docker-compose.yml:66-70`). Low-severity — Cloudflare retries failed origin connections — but worth a `service_healthy` + an actual `HEALTHCHECK` on the backend container if first-request reliability during a cold start matters.

**Verdict: READY**, pending the one hostname correction above and first-deploy verification of whether Render appends `dockerCommand` to the cloudflared image's entrypoint correctly (already flagged by the repo itself).

---

## 11. Identity / Auth Deployment Flow

This is the best-documented part of the repository (`AUTHENTICATION_HANDOFF_CONTRACT.md`, `docs/security/mfa-pending-proof.md`). The actual sequence, verified against code:

```text
1. Browser → Human Identity frontend (human-identity.a-square.org, via Edge Gateway)
2. POST credentials → Human Identity Worker → Backend /internal-api/v1/auth/verify-credentials
     (Worker authenticates itself with its own WORKER_SECRET_KEY bearer token)
3. Backend verifies password + account state, issues an OPAQUE mfaPendingProof (32 random bytes,
   stored as a SHA-256 hash in identity_mfa_pending_proof_tokens, 5-minute lifetime)
4. Browser → MFA frontend (mfa.a-square.org, via Edge Gateway), POSTs the proof to
   MFA Worker /api/handoff with Authorization: Bearer <proof>
5. MFA Worker → Backend /internal-api/v1/mfa/pending-proofs/validate (worker-authenticated;
   the proof itself is opaque to the Worker — it never verifies it locally)
6. MFA Worker sets an HttpOnly `mfa_pending` cookie, browser submits the OTP
7. MFA Worker → Backend /internal-api/v1/mfa/challenges/complete (proof + code).
   Backend looks up the proof, verifies OTP, consumes the proof atomically
   (conditional UPDATE … WHERE consumed_at IS NULL AND expires_at > now — prevents replay/race)
8. Backend issues a short-lived signed Human JWT + opaque refresh token
9. Browser → Backend POST /api/v1/session/establish → Set-Cookie identity_access (HttpOnly,
   host-only, SameSite=Lax, Secure outside dev), identity_refresh (same, path-scoped to /refresh)
10. All subsequent browser → api.a-square.org calls carry the cookie directly, cross-origin,
    with credentials: "include" and the X-Requested-With: fetch CSRF header
```

**Can the backend be reached and "authenticated" while skipping the Workers entirely?** No for the two worker-authenticated internal-API bearer paths — those require a `WORKER_SECRET_KEY` only the Workers hold server-side and which never reaches a browser. **Yes, by design**, for the public `/api/v1/*` surface once a session cookie exists: a client holding a valid `identity_access` cookie talks to `api.a-square.org` directly (that's the point of the Tunnel-fronted public API — it's meant to be reached directly by the browser, not proxied through a Worker). This matches the explicit design stated in `AUTHENTICATION_HANDOFF_CONTRACT.md:31-32`: no same-origin rewrite, direct cross-origin calls. **This is not a bypass — it's the intended boundary.** The thing that *would* be a bypass (reaching `/internal-api/*` without a worker secret, or minting a session without going through credential-check → MFA → session-establish) is not possible from the evidence gathered: `/internal-api/*` is gated by `WorkerAuthenticationMiddleware` on every request, and session establishment requires a validated, single-use, server-stored proof.

**Cookies**: host-only (never `.a-square.org`), `HttpOnly`, `SameSite=Lax`, `Secure` outside Development — matches the decision record and is enforced in code, not just documented (§7).

**MFA pending proof**: deliberately *not* a signed JWT — an opaque, server-stored, single-use token, specifically so a compromised MFA Worker "can relay or withhold proofs, but cannot forge one" (`mfa-pending-proof.md:115`). This is a stronger property than the originally-described JWT-based design and was a deliberate security improvement already shipped.

**Worker authentication to backend**: shared bearer secrets per worker (`WORKER_SECRET_KEY`), explicitly "mTLS deferred, not rejected" (`AUTHENTICATION_HANDOFF_CONTRACT.md:10`) — accepted for launch, a documented future-hardening item, not a silent gap.

**Verdict: NEARLY READY.** The flow is correct and tested; the only identity-adjacent blocker is Data Protection key durability (§7, §Blockers #1), which affects MFA secret *storage*, not the auth flow logic itself.

---

## 12. Database Deployment

- **Connection string**: `ConnectionStrings__InternalDatabase`, Npgsql key/value format (`Host=…;Port=5432;Database=…;Username=…;Password=…`), **not** Render's `postgres://` URL — `render.yaml` explicitly warns about this format mismatch (`render.yaml:36-38`).
- **SSL**: no explicit `SslMode` override found in `appsettings.Example.json` or Host config; relies on Npgsql defaults plus Render's private-network path (not internet-routed) rather than enforced TLS-in-transit configuration. Not flagged as broken, but also not explicitly hardened — worth an explicit `SslMode=Require` (or `VerifyFull` if Render supports it on the private network) rather than relying on network isolation alone.
- **Migrations**: **not** run automatically at Host startup (confirmed: no `Database.MigrateAsync()` call in the Host's startup path). Production migrations are an explicit, idempotent SQL script (`dotnet ef migrations script --idempotent`), run by hand by the named maintainer with a mandatory backup first (D-038). `Bootstrap.Cli migrate` (which *does* call `MigrateAsync()`, `Bootstrap.Cli/Program.cs:160`) is Development-only-guarded. **This correctly avoids the concurrent-instance auto-migration race condition** that a naive `app.Database.Migrate()` in `Program.cs` would create.
- **Seed data**: `DevelopmentSeeding.SeedAsync(app)` runs **only** `if (app.Environment.IsDevelopment())` (`Program.cs:81-84`) — dev seed data cannot leak into a Production-environment run.
- **CEO bootstrap** runs in **every** environment, but only `if Identity:CeoBootstrap:Enabled` is set (`Program.cs:86-90`), and the underlying service is designed to refuse if any CEO already exists (per D-038's decision table) and requires real secret values (`Identity__CeoBootstrap__{Email,Password,TotpSecret}`, all `sync: false` in `render.yaml:60-65`).
- **Postgres extensions**: none declared (`HasPostgresExtension`/`CREATE EXTENSION` found nowhere in `src/` or `docker/`) — the app generates its own GUIDs rather than relying on `uuid-ossp`/`pgcrypto`, so no extension-provisioning step is required before first migration.
- **Data Protection keys** (overlaps §7): currently filesystem-persisted, not database-persisted. This is the single piece of **database-adjacent** work genuinely required before go-live per D-038 (`PersistKeysToDbContext` + certificate protection) — not yet implemented in code.
- **Backups**: no automated backup job found in this repo (expected — Render managed Postgres backups are a platform feature, not something this repo would configure); the manual-migration runbook explicitly requires a manual backup before every migration run (D-038).
- **`ipAllowList: []`** on `asquare-internal-db` blocks all external connections by default — the migration maintainer's IP (or another route) must be added before the first migration run (`render.yaml:124-127`, `RENDER_SETUP.md:23`).

**Verdict: NEARLY READY.** Migration strategy is sound and already safe for a single/future-multi-instance deploy; the two open items are an explicit SSL-mode setting (hardening, not a blocker) and the Data Protection persistence gap (a real blocker, shared with §7).

---

## 13. File Storage / Backblaze B2

- **Fully B2-backed today, no local-disk code path at all.** `src/Modules/FileStorage/A.Square.InternalSystem.FileStorage.Infrastructure/BackblazeB2ObjectStore.cs` is the **only** `IFileObjectStore` implementation in the module (no sibling "local disk" store file exists). It talks to B2 through its S3-compatible API (`Amazon.S3` SDK) — `BackblazeB2ObjectStore.cs:1-170`.
- **Streaming, not buffered**: `UploadAsync` passes the incoming `Stream` directly as `PutObjectRequest.InputStream` with `AutoCloseStream = false` (`BackblazeB2ObjectStore.cs:54-61`) — no intermediate buffering to a temp file. `OpenReadAsync` returns the live S3 response stream directly (`BackblazeB2ObjectStore.cs:107-110`).
- **No local `/storage` usage found anywhere in production code.** A repo-wide search for `/storage`/`"storage"` path usage in `src/**/*.cs` (excluding tests/bin/obj) returned **zero matches**. The repo-root `storage/` directory is confirmed empty (`ls storage/` → nothing). `render.yaml` carries an explicit comment confirming this is intentional: *"Backblaze B2 (required; there is no local-disk fallback)"* (`render.yaml:80`).
- **Object keys**: `{containerName}/{blobKey}`, with path-traversal protection (`blobKey` rejected if it contains `..`, is rooted, or contains `:` — `BackblazeB2ObjectStore.cs:155-168`).
- **Bucket/endpoint/region config**: `FileStorage__BackblazeB2__{KeyId,ApplicationKey,BucketName,Endpoint,Region}`, all `sync: false` in `render.yaml:84-89` (never committed), with an example shape in `appsettings.Example.json:19-25` (e.g. `s3.us-west-002.backblazeb2.com` — the user's target production values of `s3.eu-central-003.backblazeb2.com` / bucket `a-square-files` are **not yet set anywhere in this repo** and must be provided at deploy time).
- **Deletion is best-effort and non-blocking**: a failed B2 delete is logged as a warning, not surfaced as an upload/registration failure (`BackblazeB2ObjectStore.cs:141-150`), explicitly matching "the previous local-disk store" behavior per the code comment — a deliberate compatibility choice, not an oversight.
- **Failure handling**: upload/download/exists all wrap `AmazonServiceException`/`HttpRequestException` into a domain `FileStorageUnavailableException` rather than leaking the AWS SDK exception type (`BackblazeB2ObjectStore.cs:72-75, 96-99, 120-123`).
- **Max upload size**: enforced per-feature, not globally in the storage client — e.g. `Chat__Attachments__MaxBytes=26214400` (25MB, `render.yaml:95`), `AvatarProcessing__MaxUploadBytes=8388608` (8MB, `appsettings.Example.json:78`). This is correct layering (business-rule limits above the storage abstraction) but means there's no single place to audit every upload ceiling — worth keeping in mind if a new upload surface is added later without a matching limit.
- **Signed URLs**: not used for client-direct upload/download — everything proxies through the backend (every file route in `frontend/src/shared/lib/api/api.config.ts` under `files`/`reports`/`chat` goes through `/api/v1/...`, not a direct-to-B2 presigned URL). This means uploads/downloads consume backend bandwidth and CPU for streaming, which is fine at current scale (§22) but is the first thing to revisit if upload volume grows significantly.

**Verdict: READY.** This is the most complete piece of the entire system relative to the brief's requirements — B2-only, no local fallback, already matches the "Frontend → .NET FileStorage → Backblaze B2" target exactly. Only the actual bucket/endpoint/key values need to be provisioned and set as Render secrets.

---

## 14. ClamAV

- **Protocol**: `clamd` `INSTREAM` over raw TCP (`FileScanners.cs:36-49`), not a REST wrapper.
- **Connection**: `FileStorage__Scanner__{Host,Port,TimeoutSeconds}`, defaulting to `localhost:3310` / 30s in example config; on Render, `FileStorage__Scanner__Host` is wired via `fromService` to the `asquare-clamd` private service's internal hostname (`render.yaml:69-76`).
- **Fails closed, confirmed in code**: the `catch (Exception exception)` block around the entire scan (covering connection refusal, timeout via the linked `CancellationTokenSource`, and protocol errors) returns `FileScanVerdict.Failed`, **never** `Clean` (`FileScanners.cs:56-61`). The reply parser (`Parse`, `FileScanners.cs:64-75`) only returns `Clean` on an exact `": OK"` suffix — anything else (including a short/garbled reply) also falls through to `Failed`. **If ClamAV is down, uploads cannot be marked clean** — the application-level consequence (reject vs. quarantine vs. retry) lives in the calling module, not in this scanner, but the scanner itself cannot be tricked into reporting "clean" by an outage.
- **Timeout**: explicit, config-driven (`TimeoutSeconds`, min-clamped to 1s — `FileScanners.cs:30`), applied via a linked `CancellationTokenSource` covering the whole connect+stream+read sequence, not just the initial connect.
- **ClamAV is never publicly exposed** — `pserv` type on Render (no public URL by definition), and `docker-compose.dev.yml`'s `3310:3310` host-port mapping is local-dev-only (not present in any Render/Tunnel production file).
- **Resource requirements**: D-038 sizes it at ~2GB RAM (`D-038` context section), reflected in `render.yaml`'s `plan: standard` for `asquare-clamd` (vs. `starter` for the Host) — consistent sizing.
- **No disk**: `render.yaml:141` comment confirms signatures re-download on every start ("a few minutes") — acceptable for a private service that doesn't need to survive restarts with cached signatures, but means every cold start/redeploy of `asquare-clamd` has a multi-minute window where file scanning will fail closed (uploads rejected, not silently allowed) until signatures finish downloading. Worth knowing operationally, not a defect.
- A `DevelopmentFileScanner` (EICAR-string-only check) exists purely for dev/test and is explicitly commented "Never registered outside Development/Testing" (`FileScanners.cs:100-104`) — confirm this registration guard holds in `FileStorageInfrastructureExtensions.cs` before go-live (not independently re-verified line-by-line in this pass, but the comment and the overall deny-by-default posture of the codebase make an accidental Production registration unlikely).

**Verdict: READY.**

---

## 15. Docker / Container Analysis

| Image | Path | Multi-stage? | Root user? | Exposed port | Prod-ready? |
|---|---|---|---|---|---|
| .NET Host | `src/A.Square.InternalSystem.Host/docker/Dockerfile` | Yes (`sdk:10.0` build → `aspnet:10.0` final) | **No** — `USER $APP_UID` | 8080 | Yes |
| Internal frontend | `frontend/docker/Dockerfile` | Yes (`deps`→`build`→`final`) | **No** — `USER node` | 3002 | Yes (minus `output: standalone`, §6) |
| Human Identity frontend/worker, MFA frontend/worker, Machine Identity worker | `infrastructure/cloudflare/zero-trust-environment/*/docker/Dockerfile` (+ `.dev` variants) | Not separately audited line-by-line this pass — same repo pattern as above; each is a Cloudflare Worker dev-container image, not a production deploy artifact (Workers deploy via `wrangler deploy`, not these Dockerfiles) | n/a | n/a | n/a — these Dockerfiles exist for local `docker compose` dev parity only |

- **No single root/"lord" Dockerfile anywhere** — confirmed by the file layout and by `docker-compose.dev.yml`'s own header comment (§8). Each deployable component owns `docker/Dockerfile` (prod) and `docker/Dockerfile.dev` (dev) in its own directory.
- **Backend Dockerfile**: clean multi-stage; final stage copies only the published output (`COPY --from=build /app/publish .`), not the SDK or source tree. `ENTRYPOINT ["dotnet", "A.Square.InternalSystem.Host.dll"]` uses exec-form JSON array syntax, so `SIGTERM` reaches the `dotnet` process directly for graceful shutdown (no shell wrapping swallowing signals). No explicit `HEALTHCHECK` instruction — not required for Render `pserv` (uses `/health/*` endpoints checked out-of-band), but would be a nice-to-have for local/other-platform parity.
- **Frontend Dockerfile**: same exec-form `CMD` pattern (`CMD ["npx", "next", "start", ...]`), non-root `USER node`, `NEXT_TELEMETRY_DISABLED=1` set.
- **No dev dependencies leaking into prod observed**: backend final stage is the `aspnet` runtime image (not `sdk`); frontend final stage runs `npm ci` once in `deps` and copies `node_modules` forward rather than re-running `npm install` with dev deps in the final stage — though since it's not `output: standalone`, the **full** `node_modules` (including whatever's listed as a runtime dependency) ships, not a pruned dependency set. This is a size/attack-surface consideration, not a functional defect.
- **Volumes/secrets**: no secret values baked into any Dockerfile; all secrets flow through environment variables at `docker run`/Render/Compose time. `.dockerignore` exists at repo root and `frontend/.dockerignore` to keep build context lean (not individually line-audited this pass).

**Verdict: READY** for the two production-path images (backend, frontend). Worker Dockerfiles are dev-only artifacts and not part of the production deploy path (Workers ship via `wrangler deploy`), so "production readiness" doesn't apply to them in the same sense.

---

## 16. Environment Variables & Secrets

Names only — no values. Grouped by where they must live.

### Render (`asquare-host`) — secret (`sync: false` in `render.yaml`)
`ConnectionStrings__InternalDatabase`, `Identity__CeoBootstrap__Email`, `Identity__CeoBootstrap__Password`, `Identity__CeoBootstrap__TotpSecret`, `Edge__TrustedProxyNetworks__0`, `FileStorage__BackblazeB2__KeyId`, `FileStorage__BackblazeB2__ApplicationKey`, `FileStorage__BackblazeB2__BucketName`, `FileStorage__BackblazeB2__Endpoint`, `FileStorage__BackblazeB2__Region`, `Resend__ApiKey`, `Resend__FromEmail`, `Resend__FromName`, `Turnstile__SecretKey`, `Cors__PublicSiteOrigin`, `MACHINE_CLIENT_SECRET_PEPPER`, `MFA_PENDING_PRIVATE_KEY`

### Render (`asquare-host`) — non-secret, fixed values already in `render.yaml`
`ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_URLS=http://0.0.0.0:8080`, `Identity__CeoBootstrap__Enabled=true`, `FileStorage__Scanner__Provider=ClamAv`, `FileStorage__Scanner__Port=3310`, `FileStorage__Scanner__TimeoutSeconds=30`, `Chat__Persistence__Enabled=true`, `Chat__Attachments__MaxBytes=26214400`, `Identity__HumanIdentityFrontendOrigin`, `Identity__HumanIdentityWorkerOrigin`, `Identity__InternalFrontendOrigin`, `Identity__MfaFrontendOrigin`

### Render (`asquare-clamd`)
None required.

### Render (`asquare-cloudflared`) — secret
`TUNNEL_TOKEN`

### Cloudflare Worker secrets (per-worker, via `wrangler secret put`, never in `wrangler.jsonc`)
`WORKER_SECRET_KEY` — one distinct value per Worker (human-identity, mfa, machine-identity), each separately registered against a matching DB-side worker record.

### Cloudflare Worker non-secret `vars` (already committed, safe)
`BACKEND_BASE_URL`, `WORKER_NAME`, `INTENDED_PUBLIC_HOSTNAME(S)`, `HUMAN_IDENTITY_FRONTEND_ORIGIN`, `MFA_FRONTEND_ORIGIN`, `MAIN_FRONTEND_URL`, and the frontend Workers' `NEXT_PUBLIC_*` build vars.

### Frontend build-time (baked into the image, not secret — public URLs only)
`NEXT_PUBLIC_INTERNAL_API_URL`, `NEXT_PUBLIC_HUMAN_IDENTITY_LOGIN_URL` (main frontend); `NEXT_PUBLIC_HUMAN_IDENTITY_API_URL`, `NEXT_PUBLIC_MFA_WORKER_URL`, `NEXT_PUBLIC_MFA_FRONTEND_URL` (Human Identity frontend).

### Dangerous-default check
No dangerous defaults found for secret-shaped values — every secret key either has no code default (fails closed / refuses to start) or an explicit `sync: false` with no `value:` fallback in `render.yaml`. The one non-secret default worth tracking is `Edge:TrustedProxyNetworks` → `10.0.0.0/8` (`EdgeServiceCollectionExtensions.cs:17`), which is a **functional** default, not a credential, but is explicitly called out by the repo itself as unverified (§Blockers #2).

**Nothing here is hardcoded in source** beyond the documented dev-only localhost fallbacks already covered in §6/§7.

---

## 17. Network & Trust Boundaries

```text
PUBLIC INTERNET
   │
   ▼
CLOUDFLARE  (DNS + edge TLS termination for all 4 hostnames)
   │
   ├─► app.a-square.org / api.a-square.org  ──► CLOUDFLARE TUNNEL (outbound-only, token-authenticated)
   │                                                   │
   │                                                   ▼
   │                                          PRIVATE RENDER NETWORK
   │                                              ├─ asquare-host (.NET, :8080, no public URL)
   │                                              ├─ asquare-clamd (ClamAV, :3310, no public URL)
   │                                              └─ asquare-internal-db (Postgres, ipAllowList: [])
   │
   └─► human-identity.a-square.org / mfa.a-square.org ──► EDGE GATEWAY WORKER (sole public Worker)
                                                                │  Service Bindings (no public hop)
                                                                ├─ asquare-human-identity-{frontend,api}
                                                                ├─ asquare-mfa-{frontend,api}
                                                                └─ (asquare-machine-identity-api: bound but never reached
                                                                    via this path — no public hostname at all)
                                                                        │
                                                                        ▼ (bearer-token HTTPS to api.a-square.org)
                                                                 back into the Tunnel → asquare-host
```

Per-hop analysis:

| Hop | Protocol | Auth | Encryption | Spoofable? | What stops a bypass |
|---|---|---|---|---|---|
| Browser → Cloudflare | HTTPS | none yet | TLS | n/a | — |
| Cloudflare → Edge Gateway Worker | Cloudflare-internal | Worker route match | TLS to edge | No — only Cloudflare's own routing reaches a Worker's `fetch` handler | Cloudflare platform guarantee |
| Edge Gateway → private Workers | Service Binding (`Fetcher.fetch`) | implicit (binding = authorization in Cloudflare's model) | Cloudflare-internal, never leaves the platform | No — a Service Binding is not independently network-reachable; only code holding the binding object can invoke it | Private Workers have no `routes`/`workers_dev`, so there is no alternate public entry to reach them directly |
| Worker → `api.a-square.org` (`/internal-api/*`) | HTTPS over public Cloudflare network | `Authorization: Bearer <WORKER_SECRET_KEY>` | TLS | Header is spoofable *if the secret leaks*; the hop itself is not spoofable without the secret | `WorkerAuthenticationMiddleware` + per-worker `WorkerRouteAccess` allowlist on the backend |
| Browser → `api.a-square.org` (public `/api/*`) | HTTPS, cross-origin, `credentials: include` | `identity_access` HttpOnly cookie (or Bearer for machine clients) | TLS | Cookie is HttpOnly + Secure + SameSite=Lax — not readable by JS, not sent cross-site by default | CORS origin allowlist + CSRF header requirement + cookie flags |
| Cloudflare Tunnel → Render private network | `cloudflared` outbound connection, mTLS to Cloudflare edge | Tunnel token | TLS (Cloudflare-managed) | No — `cloudflared` only ever makes outbound connections; there is no listening public port to attack | Tunnel architecture itself (no inbound port exists to spoof) |
| Render private network internal (`asquare-host` ↔ `asquare-clamd`/DB) | TCP, Render's private network | network isolation (no public IP) | Not independently verified as TLS end-to-end (relies on Render's private-network isolation, not a code-level mTLS/TLS-cert check between services) | Only from another tenant on the same Render private network, which is the thing `Edge__TrustedProxyNetworks__0` needs the *correct* CIDR to defend against (§Blockers #2) | `ipAllowList: []` on the DB; `pserv` type has no public port for ClamAV |

**Paths checked for "Internet → X should not be reachable":**

| Path | Currently possible? | Evidence |
|---|---|---|
| Internet → backend | **No** | `asquare-host` is `pserv` (Render never assigns a public URL to this type); port 8080 never published in any compose/Render file |
| Internet → internal Worker (human-identity-api, mfa-api, machine-identity-api, both frontends) | **No** | `workers_dev:false`, `preview_urls:false`, no `routes` on all five |
| Internet → PostgreSQL | **No** | `ipAllowList: []`, no public Render URL for managed Postgres by default |
| Internet → ClamAV | **No** | `pserv`, no exposed port in any production file |
| Internet → internal frontend | **No** directly to the container (only via the Tunnel-fronted `app.a-square.org`, which *is* the intended public entry) | `expose: ["3002"]` not `ports:` in the Tunnel compose |
| Internet → private service generally | **No**, modulo the one caveat below | — |

**The one caveat**: `asquare-access-portal`'s missing `workers_dev`/`preview_urls` keys (§5) mean that *if* someone runs `wrangler deploy` from that directory as-is, it **would** get a `*.workers.dev` URL — currently exposing nothing but a `/health` stub, but it's the one spot in the repo that doesn't already enforce the "private by default" pattern at the config level. Fix the config before the first deploy of that Worker, scaffold or not.

---

## 18. Security Bypass Audit

| Attack | Possible today? | Why / why not |
|---|---|---|
| Direct Render URL to backend | **Not possible** | `pserv` services have no public Render URL by platform design |
| Direct backend port (8080) | **Not possible from the internet** | Never published; only `expose`d to the Docker/Render private network |
| `workers.dev` URL for Human Identity/MFA/Machine Identity | **Not possible** for those three — all have `workers_dev:false`. **Theoretically possible for Access Portal** if deployed as-is (scaffold, no auth logic, `/health` only — low impact today, but fix the config, §5/§17) |
| Worker preview URL | **Not possible** for real workers (`preview_urls:false` everywhere it matters) |
| Fake Cloudflare headers (`Cf-Access-*`, etc.) | **Not exploitable** | Explicitly never trusted as an identity source anywhere in the codebase (`AUTHENTICATION_HANDOFF_CONTRACT.md:9`, confirmed by absence of any `Cf-Access` header read) |
| Fake identity headers (client-supplied employee ID/role/etc.) | **Not exploitable** | `IExternalRequestIdentityAccessor` derives identity only from a validated signed JWT's `sub` claim, explicitly documented as never accepting client-supplied identity headers (`AUTHENTICATION_HANDOFF_CONTRACT.md:21`) |
| Forged JWT (human access token) | **Not exploitable without the signing key** | RSA-signed (`RsaSignedProofService`), validated for signature/issuer/audience/lifetime/version (`HumanAccessAuthenticationHandler.cs:33`) |
| Stolen refresh cookie | **Partially mitigated, not eliminated** | Refresh tokens rotate on every use; **reuse of an old (already-rotated) token revokes the whole session family and is audited** (`AUTHENTICATION_HANDOFF_CONTRACT.md:29`) — this detects and contains replay after the fact, but a stolen, not-yet-used refresh token is still usable once before detection, which is inherent to rotating-refresh-token designs generally, not a repo-specific flaw |
| CORS abuse | **Not exploitable** | Explicit origin allowlist (no wildcard), `AllowCredentials()` paired with a concrete origin list, not `*` |
| CSRF | **Mitigated** | `X-Requested-With: fetch` + `Content-Type` enforcement forces a CORS preflight for any cross-origin state-changing request from a browser that doesn't already have CORS clearance |
| Host header attacks | **Not independently verified this pass** — worth a targeted check once `ASPNETCORE_URLS`/Kestrel host-filtering config is reviewed against the Tunnel's forwarded Host header, but nothing in the code suggests Host header is used for trust decisions (routing is path/attribute-based, not Host-based, inside the single-hostname-per-Tunnel-target model) |
| Forwarded-header spoofing (`CF-Connecting-IP`) | **Possible from another Render tenant** until `Edge__TrustedProxyNetworks__0` is set to Render's real private-network CIDR instead of the unverified `10.0.0.0/8` default | §Blockers #2 |
| Direct database access | **Not possible from the internet** | `ipAllowList: []`, private-network-only |
| Direct ClamAV access | **Not possible from the internet** | `pserv`, no public port |
| Unauthorized B2 object access | **Not independently verifiable from this repo alone** (depends on the B2 bucket's own ACL/application-key scoping, which is configured in the B2 dashboard, not in this codebase) — ensure the B2 application key used in production is scoped to only the `a-square-files` bucket, not account-wide, when it's created |
| Internal Worker impersonation | **Requires a leaked `WORKER_SECRET_KEY`** | Each worker has a distinct secret; a leaked MFA-worker secret cannot call machine-client routes due to the per-worker `WorkerRouteAccess` allowlist on the backend |
| Tunnel compromise | **Requires a leaked `TUNNEL_TOKEN`** | Token-based; rotate via the Cloudflare dashboard if ever suspected leaked — no code-level mitigation exists for this beyond standard secret hygiene |
| Leaked Worker secret | **Scoped blast radius** | Distinct secret per worker + per-worker route allowlist limits a single leak to that worker's allowed route set, not the whole `/internal-api` surface |
| Leaked Render environment variable | **High impact if it's `MFA_PENDING_PRIVATE_KEY` or `MACHINE_CLIENT_SECRET_PEPPER`** | These are the two highest-value secrets in the system (proof-signing key, machine-secret HMAC pepper) — standard "rotate immediately if leaked" applies; no code-level additional mitigation found (expected — this is what secret managers are for) |

**No exploitable bypass was found against the stated trust model** in this pass. The only real findings are (a) the Access Portal config gap (low severity, scaffold-only today), and (b) the forwarded-header CIDR gap, which is an availability-of-correct-configuration problem, not a code defect — it literally cannot be fixed until the Render private network exists.

---

## 19. Observability & Failure Handling

| Component | What happens when it goes down | Evidence |
|---|---|---|
| Backend (`asquare-host`) | Single instance (per D-038, by design) — a crash or redeploy causes a brief outage; `/health/live` and `/health/ready` exist for manual/external monitoring, but nothing in this repo wires them into an alerting system (expected — that's a Render/Cloudflare-side or external-monitoring concern, not application code) | `HealthCheckEndpointExtensions.cs` |
| Database | `/health/ready` fails if the DB check (tagged `ReadyHealthCheckTag`) fails; the backend itself has no automatic reconnect/retry policy independently verified this pass — Npgsql's own connection pooling handles transient reconnects by default | `HealthCheckEndpointExtensions.cs:17-18` |
| ClamAV | Fails closed — uploads are rejected (scan verdict `Failed`, treated as not-clean), never silently allowed through; no automatic circuit breaker to avoid hammering a down ClamAV with 30s-timeout requests under load, which could cause request-queue buildup during a prolonged outage | `FileScanners.cs:56-61` |
| B2 | Upload/download/exists failures surface as `FileStorageUnavailableException` to the caller rather than being silently swallowed; deletion failures are logged and swallowed (deliberate, matches old local-disk behavior) | `BackblazeB2ObjectStore.cs` |
| Cloudflare Tunnel | `cloudflared` auto-reconnects to Cloudflare's edge on its own (platform behavior); `restart: unless-stopped` on the container itself | `tunnel/docker-compose.yml:62` |
| Workers | Cloudflare's own global edge network — no single point of failure at the platform level; `observability: { enabled: true }` is set on every worker (`*/wrangler.jsonc`), meaning Cloudflare's built-in Worker logs/analytics are already turned on | confirmed on all five live `wrangler.jsonc` files |
| SignalR/Chat | **Single instance, no backplane** — a backend redeploy or crash drops all active chat/WebSocket connections; clients must reconnect. Accepted for launch per D-038. | `ChatApiServiceCollectionExtensions.cs:11` |
| Migrations | Manual runbook with mandatory backup first; failure mode is "maintainer stops and investigates," not an automated rollback | D-038 |

**Rollback**: Worker deploys are versioned by Cloudflare (standard platform rollback via the dashboard or `wrangler rollback`); Render redeploys can be rolled back via the Render dashboard (platform feature, not repo-configured). No repo-level rollback tooling was found or expected to exist.

**CI/CD**: `.github/workflows/internal-foundation.yml` runs build, test, `dotnet format --verify-no-changes`, an EF "pending model changes" check, and generates TypeScript API types from the OpenAPI contract — **it does not deploy anything**. There is no GitHub Action that runs `wrangler deploy` or triggers a Render deploy. All actual deployment is manual, per the runbooks in `RENDER_SETUP.md` and `DEPLOYMENT.md`. This is consistent with "production only, fixed go-live date under two weeks, no staging" (D-038 context) but means **every deploy going forward is a manual, runbook-driven act** unless automation is added later.

---

## Scaling and Future Growth (supplementary — not one of the 25 numbered report sections requested, included for completeness)

Explicitly **not** over-engineering this — the current single-instance model is an accepted, documented trade-off for launch (D-038), not an oversight.

- **100 users**: current architecture handles this comfortably. Single `asquare-host` instance (`plan: starter`), single `asquare-clamd` (`plan: standard`, ~2GB RAM), Postgres `basic-1gb`. No bottleneck expected.
- **1,000 users**: still likely fine for most workloads. The most likely friction point is **SignalR/chat with no backplane** — if concurrent WebSocket connections grow meaningfully, a single-instance Host is still fine (no horizontal scaling needed yet, since there's only one instance to begin with), but **a backend redeploy now drops more simultaneous chat sessions**, which becomes more operationally noticeable at this scale. File uploads proxy through the backend (no direct-to-B2 presigned URLs), so sustained large-file upload traffic adds backend bandwidth/CPU load worth watching.
- **10,000 users**: this is where the current accepted trade-offs start to matter:
  - **Single-instance Host + SignalR with no backplane** becomes the real ceiling — horizontal scaling isn't possible without adding a SignalR backplane (Redis or Azure SignalR) first, since multiple Host instances can't share WebSocket state otherwise.
  - **`/storage` persistent disk** is not actually relevant anymore (§13 — FileStorage is B2-only, no local disk is declared or used), so this specific D-038-era concern about "the persistent disk pins the Host to one instance" is **already moot in the current code**, even though the decision record still states it as a constraint. Worth updating that doc, but it's good news, not a blocker: the real pin to one instance is now purely the SignalR backplane gap, not storage.
  - **ClamAV** at this scale would need either persistent signature storage (to avoid the multi-minute cold-start re-download window recurring under autoscaling) or acceptance that it stays a single long-lived instance.
  - **Backend proxying all file I/O** (no presigned B2 URLs) becomes a real bandwidth/CPU cost center at this volume; moving large-file upload/download to presigned B2 URLs would be the natural next step.

**Recommendation**: do not pre-build Redis/SignalR-backplane infrastructure or presigned-URL upload flows for launch. Both are real, identifiable next steps that the current architecture is already structured to support later (the `IFileObjectStore` abstraction and the clean module boundaries make both additive, not a rewrite) — but neither is needed at the scale this system is launching at.

---

## 20. Production Readiness Matrix

| Component | Status | Reason |
|---|---|---|
| FileStorage / Backblaze B2 | **READY** | Fully implemented, no local-disk path exists, streaming I/O, path-traversal-safe keys. Only real bucket/key values need provisioning. |
| ClamAV | **READY** | Fails closed, never publicly exposed, timeout-bounded. |
| Cloudflare Workers (Human Identity, MFA, Machine Identity, Edge Gateway) | **READY** (config) | `workers_dev`/`preview_urls` correctly locked down, Service Bindings used throughout, per-worker backend secrets. Only deployment execution remains. |
| Cloudflare Tunnel | **READY** (config) | Correct remotely-managed/token model, backend/frontend never publicly port-exposed. One hostname-naming detail (`asquare-backend` vs `asquare-host`) to fix during dashboard setup. |
| Backend CORS / CSRF / cookies | **READY** (code) | Config-driven origin allowlist, no wildcard, correct cookie flags, CSRF header enforcement. Needs real production origin values set. |
| Backend deny-by-default authorization + `/internal-api` worker gating | **READY** | Verified in code, not just documented. |
| Docker images (backend, frontend) | **READY** | Multi-stage, non-root, correct ports, exec-form entrypoints. |
| Migration strategy | **READY** | Deliberately manual/idempotent, avoids auto-migrate races. |
| render.yaml Blueprint | **NEARLY READY** | Well-designed; three values (`Edge__TrustedProxyNetworks__0`, DB connection string, and the migration-maintainer DB access) literally cannot be filled in before the Render account exists. |
| Internal frontend (`frontend/`) | **NEARLY READY** | Works as `next start`; missing D-038's `output: "standalone"` optimization. |
| Access Portal Worker | **NEARLY READY** | Scaffold with no live logic, but missing `workers_dev:false`/`preview_urls:false` — a one-line config fix before it's ever deployed. |
| Data Protection key persistence | **NOT READY** | Code still uses filesystem persistence (`FileSystemXmlRepository`); `PersistKeysToDbContext` + certificate protection (D-038's requirement) is not implemented. Do not enable real MFA before this lands. |
| Database SSL-mode hardening | **NOT READY** (minor) | No explicit `SslMode` set; relies on network isolation alone. Easy fix, not currently blocking. |
| CI/CD deploy automation | **NOT READY** (by choice, not oversight) | Build/test only; all deploys are manual runbook steps. Acceptable for a fixed-date, no-staging launch, but worth planning post-launch. |
| Two-public-domain model from the brief | **ARCHITECTURALLY DIFFERENT FROM THE BRIEF, INTERNALLY CONSISTENT** | The repo deliberately implements 4 public hostnames with a documented, tested rationale (§4). Not a defect in the existing design; a genuine decision point against the brief's stricter 2-domain target. |

---

## 21. Critical Deployment Blockers

### Critical

**Blocker 1 — Data Protection keys are not durable across Render redeploys.**
- Why it matters: every redeploy of `asquare-host` on Render discards the container filesystem. The Data Protection key ring currently lives only there (`IdentityInfrastructureServiceCollectionExtensions.cs:83-87`, `FileSystemXmlRepository`). Losing the key ring makes every stored MFA TOTP secret (`protected_secret` column, `identity_mfa_methods`/`identity_mfa_enrollments`) permanently unreadable, forcing every enrolled employee to re-enroll MFA.
- Affected component: Identity module, MFA enrollment, every employee's second factor.
- What needs to change: implement `PersistKeysToDbContext` + certificate-based key protection (a Render secret file), as D-038 already specifies. This is new code, not a config change — it does not exist in the repository today.
- Until fixed: do not enroll real employees in MFA against a production deploy; any real-user MFA enrollment before this lands will be silently destroyed by the next redeploy.

**Blocker 2 — `Edge__TrustedProxyNetworks__0` cannot be correctly set before the Render private network exists, and the code default is an unverified guess.**
- Why it matters: this value determines which network is trusted to supply `CF-Connecting-IP` as the real client address (used by rate limiting and any future IP-based logic). Too broad = other Render tenants can spoof client IP; too narrow = the real Cloudflare Tunnel proxy is distrusted and client IP falls back to the proxy's own address, breaking rate limiting correctness.
- Affected component: `EdgeServiceCollectionExtensions.cs`, rate limiting, any future abuse-prevention logic.
- What needs to change: create the Render private network first (by creating the Blueprint resources), read the real CIDR from the Render dashboard, then set `Edge__TrustedProxyNetworks__0` before the Host receives production traffic. This is an ordering/operational requirement, not a code change — the code already refuses to start on an invalid or wildcard CIDR (`EdgeServiceCollectionExtensions.cs:53-59`).

### High

**Blocker 3 — Nothing is deployed yet; zero infrastructure exists to verify any of the above against.**
- Why it matters: every finding in this report is a static-analysis conclusion. None of it has been exercised against a real Cloudflare account, Render account, or production DNS.
- Affected component: everything.
- What needs to change: execute the documented deploy order (§23) end-to-end at least once, including the explicitly-flagged "unverified" items (whether Render's `dockerCommand` behaves like Compose's `command:` for the cloudflared image; whether the Render private network's real CIDR matches expectations).

**Blocker 4 — The brief's 2-public-domain target conflicts with the repository's already-built 4-public-domain model.**
- Why it matters: this is a scope/requirements decision, not a bug, but it blocks declaring the system "matches the target architecture" without a product decision. Collapsing `human-identity.a-square.org`/`mfa.a-square.org` into `app.a-square.org` would require rewriting the edge gateway's routing, every `NEXT_PUBLIC_*` reference to those hostnames across two Next.js apps and three Workers, and re-testing the full login/MFA flow.
- Affected component: Edge Gateway, Human Identity frontend/Worker, MFA frontend/Worker, all `NEXT_PUBLIC_*`/`wrangler.jsonc` hostname config.
- What needs to change: a decision — ship the 4-hostname model (already built and tested) for launch, or scope a dedicated follow-up to consolidate to 2 domains before launch. **This report does not recommend one over the other**; it surfaces the conflict because the brief was explicit that no additional public domain should be introduced "unless the repository proves one is absolutely required" — and the repository's own docs argue it was a deliberate choice for the user-facing login/MFA pages, not an accident.

**Blocker 12 — Machine Identity Worker has no production route reachable by its documented external caller (the Main Website's Express BFF).**
- Why it matters: `machine-identity/README.md` names the Main Website's BFF — a non-Cloudflare Node process — as the real caller of `asquare-machine-identity-api`. That caller cannot use a Service Binding (Service Bindings only resolve Worker-to-Worker on the same account). The Worker currently has no `routes`/`custom_domains`, the edge gateway's `MACHINE_IDENTITY_API` binding is never wired into its routing logic (§5), and `DEPLOYMENT.md` has no production value for `MACHINE_IDENTITY_BASE_URL`. As configured, machine-to-machine auth from the Main Website cannot function against production.
- Affected component: `infrastructure/cloudflare/zero-trust-environment/machine-identity/worker/wrangler.jsonc`, `edge-gateway/src/routing/handle-request.ts`, `DEPLOYMENT.md`.
- What needs to change: a decision — give the Worker its own route/custom domain (a 5th public hostname, with its own CORS/auth story since the caller isn't a browser), or wire it behind the edge gateway with a documented, authenticated path the Main Website's BFF can actually reach, or confirm the Main Website doesn't call it this way and the README is stale. Not resolved by this audit — flagging only.

### Medium

**Blocker 5 — `asquare-access-portal`'s `wrangler.jsonc` lacks `workers_dev`/`preview_urls` settings.**
- Why it matters: if deployed as-is, it would get a public `*.workers.dev` URL. Currently low-impact (the Worker only serves `/health`), but it's the one Worker config in the repo that doesn't follow the rest of the codebase's explicit-lockdown pattern.
- Affected component: `infrastructure/cloudflare/zero-trust-environment/access-portal/worker/wrangler.jsonc`.
- What needs to change: add `"workers_dev": false, "preview_urls": false` before this Worker is ever deployed, even as a scaffold.

**Blocker 6 — Cloudflare Tunnel's local-compose origin hostname (`asquare-backend`) does not match the Render private-service hostname (`asquare-host`).**
- Why it matters: if the dashboard tunnel ingress is configured by copying the hostname out of the local compose file without adjustment, the tunnel will point at a hostname that doesn't exist on Render.
- Affected component: Cloudflare dashboard tunnel ingress configuration (not code).
- What needs to change: use `http://asquare-host:8080` as the ingress target on Render, not `asquare-backend:8080` (already flagged by the repo's own `RENDER_SETUP.md:21`).

**Blocker 7 — No database `SslMode` explicitly configured.**
- Why it matters: relies entirely on Render's private-network isolation rather than an explicit transport-security guarantee at the connection-string level.
- Affected component: `ConnectionStrings__InternalDatabase` configuration.
- What needs to change: add an explicit `SslMode=Require` (or stronger, if Render's internal Postgres endpoint supports it) to the connection string template in the runbook.

### Low

**Blocker 8 — No `HEALTHCHECK` instruction in the backend/frontend Dockerfiles.**
- Why it matters: not required for the Render `pserv` model (manual `/health/*` checks per `RENDER_SETUP.md`), but would improve local/other-platform parity and Docker-native tooling (`docker ps` health column, Compose `condition: service_healthy` gating elsewhere).
- Affected component: `src/A.Square.InternalSystem.Host/docker/Dockerfile`, `frontend/docker/Dockerfile`.
- What needs to change: optional `HEALTHCHECK` instructions hitting `/health/live`.

**Blocker 9 — `cloudflared`'s `depends_on` in the Tunnel compose uses `condition: service_started`, not `service_healthy`, for the backend.**
- Why it matters: cloudflared can begin attempting to route traffic to the backend before it's actually ready to serve (Cloudflare will retry, so this is a cold-start blip, not an outage).
- Affected component: `infrastructure/cloudflare/tunnel/docker-compose.yml:66-70`.
- What needs to change: add a real `HEALTHCHECK` to the backend image and switch the condition to `service_healthy`, if first-request-after-deploy reliability matters.

**Blocker 10 — Internal frontend does not use Next.js `output: "standalone"`.**
- Why it matters: larger image size, slightly slower cold starts; a named gap against D-038, not a functional defect.
- Affected component: `frontend/next.config.mjs`, `frontend/docker/Dockerfile`.
- What needs to change: set `output: "standalone"` and adjust the Dockerfile's final stage to copy the standalone output instead of full `node_modules`.

**Blocker 11 — D-038's own text still describes the `/storage` persistent disk as pinning the Host to a single instance; the current code no longer uses local storage at all (FileStorage is B2-only).**
- Why it matters: documentation drift — not a deployment risk by itself, but could mislead future scaling decisions into thinking a disk-migration is needed when the real single-instance constraint is now purely the SignalR backplane gap.
- Affected component: `docs/internal-system/decisions/D-038-PRODUCTION-DEPLOYMENT-BOOTSTRAP-AND-MIGRATIONS.md` (documentation only).
- What needs to change: update the decision record to reflect that FileStorage is already B2-only; the single-instance constraint is SignalR, not disk.

---

## 22. Required Changes (code, not infrastructure)

Only what's actually required, nothing speculative:

1. **Implement `PersistKeysToDbContext` + certificate-protected Data Protection key storage**, replacing the current `FileSystemXmlRepository` registration in `IdentityInfrastructureServiceCollectionExtensions.cs`. This is the one real "must write code before launch if MFA is to be trusted" item.
2. **Add `"workers_dev": false, "preview_urls": false`** to `infrastructure/cloudflare/zero-trust-environment/access-portal/worker/wrangler.jsonc`.
3. *(Optional, not blocking)* Set `output: "standalone"` in `frontend/next.config.mjs` and adjust `frontend/docker/Dockerfile`'s final stage accordingly.
4. *(Optional, not blocking)* Add an explicit `SslMode` to the production connection-string template documented in `RENDER_SETUP.md`.
5. *(Optional, not blocking)* Add `HEALTHCHECK` instructions to both production Dockerfiles and switch the Tunnel compose's `cloudflared`→`asquare-backend` dependency to `condition: service_healthy`.
6. *(Decision-gated — do not implement without a product decision, §Blocker 4)* If the 2-public-domain model is required at launch, scope a dedicated change to route `human-identity`/`mfa` traffic through `app.a-square.org` paths instead of separate hostnames.

Everything else required for go-live is **infrastructure provisioning**, not code:
- Create the Cloudflare account/zone configuration, remotely-managed tunnel, and DNS records.
- Create the Render Blueprint from `render.yaml`, fill every `sync: false` value.
- Deploy all five Workers in the documented order.
- Provision the Backblaze B2 bucket/application key.
- Run the first production migration via the idempotent-script runbook.
- Run the production CEO bootstrap command once.

---

## 23. Exact Deployment Order

Synthesized from `RENDER_SETUP.md`, `DEPLOYMENT.md`, and `tunnel/README.md` (all three already agree with each other):

1. **Infrastructure preparation**: create the Cloudflare remotely-managed tunnel (Zero Trust → Networks → Tunnels), copy the token. Do not configure public-hostname ingress yet.
2. **Choose one Render region** and confirm plan names in `render.yaml` against the current dashboard (plan names are not guaranteed stable).
3. **Create the Render Blueprint** from `render.yaml`. This provisions `asquare-host`, `asquare-clamd`, `asquare-cloudflared`, and `asquare-internal-db`, and prompts for every `sync: false` value except `Edge__TrustedProxyNetworks__0` (leave for step 4) and the B2 credentials (have the B2 bucket/key created before this step so they're ready to paste in).
4. **Database**: after the Blueprint exists, read the real private-network CIDR from the Render dashboard and set `Edge__TrustedProxyNetworks__0`. Add the migration maintainer's IP to the DB's allow list (or another access route).
5. **Backend first deploy**: let `asquare-host` deploy with the now-complete env vars. It will not yet serve real traffic (no DNS points at it).
6. **Migrations and bootstrap**: run the idempotent migration script per the D-038 runbook (manual backup first), then run the production CEO bootstrap command once.
7. **ClamAV**: confirm `asquare-clamd` is healthy and reachable from `asquare-host` (scan a test file through the app once reachable).
8. **Cloudflare ingress**: point `api.a-square.org → http://asquare-host:8080` in the Cloudflare dashboard (not `asquare-backend` — see Blocker 6). Check `asquare-cloudflared`'s first-start logs to confirm the `dockerCommand` behaved as expected.
9. **Workers**: deploy in dependency order — Human Identity (frontend + API) → MFA (frontend + API) → Machine Identity → Edge Gateway last (its Service Bindings require the targets to already exist). Register each worker's secret in the database via the matching worker-registration tool.
10. **Internal frontend**: build and deploy `asquare-frontend` (not yet in `render.yaml` — needs to be added, or deployed via the standalone Tunnel compose / a new Render service, per the Blueprint's own note that frontends are deliberately deferred). Point `app.a-square.org → http://asquare-frontend:3002` in the same Cloudflare dashboard ingress step as #8.
11. **DNS**: confirm CNAMEs for `api`, `app`, `human-identity`, `mfa` all point at the correct targets (Tunnel vs. Edge Gateway Worker route, per §4).
12. **Smoke tests**: `/health/live`, `/health/ready` on the Host by hand; full login → MFA → session-establish flow through the real hostnames; one file upload through ClamAV + B2; one worker-to-backend `/internal-api` call.
13. **Production verification**: confirm cookies carry `Secure` in real traffic, confirm `Edge__TrustedProxyNetworks__0` is producing the expected client IP (not the Tunnel's own IP) for a real external request, confirm CORS rejects an unlisted origin.

---

## 24. Final Recommended Architecture Diagram

This section consolidates the diagrams and tables scattered across §3/§4/§17 into the single forward-looking picture, per the requested A–G structure. It describes the architecture **as the repository already builds it** (the 4-public-hostname model, §4), not a redesign — recommending the brief's stricter 2-domain model would require the scoped follow-up described in Blocker 4, which this audit does not prescribe.

### A. Architecture diagram

```text
                                   Internet
                                      │
                                      ▼
                                 CLOUDFLARE (DNS + TLS)
                     ┌───────────────┬───────────────┬────────────────┐
                     ▼               ▼               ▼                ▼
              app.a-square.org  api.a-square.org  human-identity.a-square.org  mfa.a-square.org
                     │               │                      │                  │
                     ▼               ▼                      └────────┬─────────┘
            CLOUDFLARE TUNNEL  CLOUDFLARE TUNNEL                      ▼
            (token, outbound)  (token, outbound)              EDGE GATEWAY WORKER (public, sole public Worker)
                     │               │                                │  Service Bindings only
                     ▼               ▼                     ┌──────────┼──────────┐
              asquare-frontend  asquare-host                ▼          ▼          ▼
               :3002 (Next.js)  :8080 (.NET)        HI frontend   HI API    MFA frontend + MFA API
                     │               │                (private)  (private)     (private Workers)
                     │               │                                │
                     │               └───────────► /internal-api/* ◄──┘  (bearer WORKER_SECRET_KEY,
                     │                                     ▲              HTTPS to api.a-square.org)
                     │                                     │
                     │                          asquare-machine-identity-api (private Worker,
                     │                           NO production route today — Blocker 12)
                     ▼
            PRIVATE RENDER NETWORK
                     │
        ┌────────────┼────────────┐
        ▼            ▼            ▼
  asquare-host   asquare-clamd   asquare-internal-db
   (.NET, :8080)  (ClamAV,:3310)  (Postgres, ipAllowList: [])
        │
        ▼
   Backblaze B2 (a-square-files bucket, S3-compatible API)
```

### B. Component table

| Component | Location | Public? | Communication | Deployment | Status |
|---|---|---|---|---|---|
| Edge Gateway Worker | Cloudflare Workers | **Public** (`human-identity.a-square.org`, `mfa.a-square.org`) | Routes to private Workers via Service Bindings | `wrangler deploy` | READY (config), not yet deployed |
| Human Identity Worker + frontend | Cloudflare Workers | Private (behind Edge Gateway) | Service Binding in; bearer HTTPS to backend out | `wrangler deploy` | READY (config) |
| MFA Worker + frontend | Cloudflare Workers | Private (behind Edge Gateway) | Service Binding in; bearer HTTPS to backend out | `wrangler deploy` | READY (config) |
| Machine Identity Worker | Cloudflare Workers | Private, **no route at all** | Bearer HTTPS to backend; inbound path undefined | `wrangler deploy` | **NOT READY — Blocker 12** |
| Access Portal Worker | Cloudflare Workers | Scaffold, not live | `/health` only | n/a | NEARLY READY (one-line config fix, §5) |
| Internal frontend | Render `pserv`/web, via Tunnel → `app.a-square.org` | Public (only via Tunnel) | Cross-origin `fetch` w/ cookies to `api.a-square.org` | Docker image, not yet in `render.yaml` | NEARLY READY |
| .NET Host | Render `pserv`, via Tunnel → `api.a-square.org` | Public (only via Tunnel) | REST + SignalR to browser; `/internal-api` to Workers; SQL to Postgres; TCP to ClamAV; S3 API to B2 | Docker image, in `render.yaml` | NEARLY READY (Blockers 1–2) |
| PostgreSQL | Render managed DB | Private (`ipAllowList: []`) | Npgsql from backend only | Render-managed | READY (minus SSL-mode hardening, Blocker 7) |
| ClamAV | Render `pserv` | Private | TCP 3310 `INSTREAM` from backend only | `clamav/clamav:stable` image | READY |
| Cloudflare Tunnel (`cloudflared`) | Render background worker | N/A (outbound-only) | Outbound mTLS to Cloudflare edge | `cloudflare/cloudflared:latest` image | READY (one hostname fix, Blocker 6) |
| Backblaze B2 | External (Backblaze) | Private bucket, backend-only credentials | S3-compatible API from backend | Bucket/key provisioned out-of-band | READY (needs real bucket/key values) |

### C. Required Cloudflare configuration

- **DNS**: CNAMEs for `app`, `api` → Cloudflare Tunnel; `human-identity`, `mfa` → Edge Gateway Worker route (per §4/§17; a 5th CNAME is an open question for Machine Identity per Blocker 12).
- **Routes**: only the Edge Gateway Worker holds `routes` (`human-identity.a-square.org/*`, `mfa.a-square.org/*`, `edge-gateway/wrangler.jsonc:39-48`). No other Worker should carry a `routes` block.
- **Workers to deploy**: Human Identity (frontend + API), MFA (frontend + API), Machine Identity, Edge Gateway — in that dependency order (§23).
- **Service Bindings**: `HUMAN_IDENTITY_FRONTEND`, `HUMAN_IDENTITY_API`, `MFA_FRONTEND`, `MFA_API` wired in the Edge Gateway's `wrangler.jsonc`; remove or intentionally wire the currently-dead `MACHINE_IDENTITY_API` binding (§5).
- **Secrets** (`wrangler secret put`, never in `wrangler.jsonc`): one distinct `WORKER_SECRET_KEY` per Worker (§16), registered against its matching DB-side worker record.
- **Tunnel**: one remotely-managed tunnel, `TUNNEL_TOKEN` stored as a Render secret on `asquare-cloudflared`; dashboard ingress `api.a-square.org → http://asquare-host:8080`, `app.a-square.org → http://asquare-frontend:3002` (not `asquare-backend`, Blocker 6).
- **`workers_dev` / `preview_urls`**: must be `false` on every real Worker (already true for four of five — fix Access Portal, Blocker 5).

### D. Required Render configuration

- **Services** (per `render.yaml`, plus the two frontends it deliberately omits today): `asquare-host` (`pserv`, :8080), `asquare-clamd` (`pserv`, :3310, `plan: standard` for ~2GB RAM), `asquare-cloudflared` (`worker`, outbound-only), `asquare-internal-db` (managed Postgres, `ipAllowList: []`), plus a new web/private service for `asquare-frontend` (:3002) that is not yet declared (§8).
- **Private/public networking**: every service except the (to-be-added) frontend should be `pserv`/private — `asquare-host` and `asquare-clamd` must never get a public Render URL.
- **Ports**: `asquare-host` 8080, `asquare-clamd` 3310 (implicit), `asquare-frontend` 3002 — none published externally; reached only via the Tunnel.
- **Env vars**: see §16 in full; the ones that block first boot are `ConnectionStrings__InternalDatabase`, `Edge__TrustedProxyNetworks__0` (Blocker 2), and the B2/ClamAV/CEO-bootstrap secrets.
- **Persistent storage**: none currently required by `asquare-host` (FileStorage is B2-only, §13) — the one storage gap is Data Protection keys (Blocker 1), which needs either a persistent disk or (preferred, per D-038) DB-backed persistence, not a disk.
- **Health checks**: `pserv` has no `healthCheckPath` support — `/health/live`/`/health/ready` must be checked manually or by external monitoring (§19).
- **Deployment order**: see §23/G below.

### E. Required secrets (names only — see §16 for the full grouped list)

`ConnectionStrings__InternalDatabase`, `Identity__CeoBootstrap__{Email,Password,TotpSecret}`, `Edge__TrustedProxyNetworks__0`, `FileStorage__BackblazeB2__{KeyId,ApplicationKey,BucketName,Endpoint,Region}`, `Resend__{ApiKey,FromEmail,FromName}`, `Turnstile__SecretKey`, `Cors__PublicSiteOrigin`, `MACHINE_CLIENT_SECRET_PEPPER`, `MFA_PENDING_PRIVATE_KEY`, `TUNNEL_TOKEN`, and one `WORKER_SECRET_KEY` per Worker (human-identity, mfa, machine-identity).

### F. Required code changes

See §22 for the full list. Only two are not optional: implement `PersistKeysToDbContext` for Data Protection (Blocker 1), and add `workers_dev:false`/`preview_urls:false` to the Access Portal Worker (Blocker 5). Everything else in §22 is optional hardening or decision-gated.

### G. Deployment order

See §23 for the full 13-step sequence (tunnel → Render Blueprint → trusted-proxy CIDR → backend → migrations/bootstrap → ClamAV → Cloudflare ingress → Workers → internal frontend → DNS → smoke tests → verification).

---

## 25. Final Verdict

**The code is ahead of the infrastructure.** Nearly every piece of business logic, auth boundary, Worker configuration, and Docker image reviewed in this audit is already production-shaped and internally consistent with the repository's own (well-written) decision records. The system has not been "half-built toward production" — it has been **fully designed and mostly built**, then deliberately left unprovisioned pending account setup and two specific pieces of unwritten code.

**Go/no-go for a safe production deployment, as of this audit:**
- **Safe to deploy today**, for everything except real MFA enrollment: FileStorage/B2, ClamAV, CORS/CSRF/cookies, Worker-to-backend auth, deny-by-default authorization, the Tunnel architecture, and the Docker images are all ready.
- **Not safe to let real employees enroll MFA** until Data Protection key persistence is fixed (Blocker 1) — this is the one genuine "must write code first" item.
- **Cannot be verified end-to-end** until Cloudflare/Render accounts exist and the Render private-network CIDR is known (Blocker 2) — this is pure ordering, not a design flaw.
- **One scope decision is open** and should be made explicitly before calling the architecture "done against the brief": accept the already-built 4-public-hostname model, or scope a follow-up to consolidate to the 2-domain model the brief asked for (Blocker 4). Both are legitimate choices; this audit does not pick one.
- **One integration gap needs a decision before machine-to-machine auth can work**: the Machine Identity Worker has no production route reachable by its documented external caller, the Main Website's BFF (Blocker 12). This is separate from the 4-vs-2-domain question and should be resolved regardless of which domain model is chosen.

No destructive, over-engineered, or speculative recommendations are included above — every "required change" in §23 is either something the repository's own decision records already call for, or a one-line config fix with direct evidence of the gap.
