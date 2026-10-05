# Render + Cloudflare Tunnel Setup

- Status: **Prepared, not deployed.** Nothing described here has been created in Render or Cloudflare.
- Governing decision: [D-038](../decisions/D-038-PRODUCTION-DEPLOYMENT-BOOTSTRAP-AND-MIGRATIONS.md) (with [D-037](../decisions/D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md) for the edge)
- Blueprint: [`render.yaml`](../../../render.yaml) at the repository root

This covers configuration only. The migration runbook, the production first-CEO bootstrap command and the actual deployment (Phase 4) are separate.

## Blockers before the first real deploy

1. **Trusted-proxy network (`Edge__TrustedProxyNetworks__0`) cannot be filled in yet.** See [below](#the-one-value-that-cannot-be-filled-in-yet).
2. ~~Data Protection keys are not durable...~~ **Resolved 2026-10-05.** Outside Development the Host now persists the key ring in Postgres (`PersistKeysToDbContext`, registered in `Program.cs` since only the Host/Bootstrap.Cli may reference `A.Square.InternalSystem.Persistence` directly) and protects it at rest with a certificate (`DataProtectionCertificate`, `Identity.Infrastructure/Security/`). What's still required before the first deploy: create the certificate, add it as a Render secret file, and set `DataProtection__CertificatePath` (and `__CertificatePassword` if the PFX has one) — see the table below. Without it the Host refuses to start outside Development, by design; it will not silently store an unprotected key ring. The revoked key `913f4121-…` must never be imported (`docs/security/data-protection-key-revocation.md`).
3. ~~The Host runs as a non-root user (`USER $APP_UID` in the Dockerfile) and `/storage` is a Render persistent disk...`~~ **No longer applicable (2026-10-05):** `FileStorage` is Backblaze B2-only (see D-038's amendment); the Host needs no persistent disk and `render.yaml` declares none for `asquare-host`.

## Order of creation

1. **Cloudflare first:** create a remotely managed tunnel (Zero Trust → Networks → Tunnels) and copy its token. Leave the public-hostname ingress for later (step 5). Guide: `infrastructure/cloudflare/tunnel/README.md`.
2. **Choose one Render region** and the plans, and confirm the plan names in `render.yaml` against the dashboard. All four resources must share the region so the private network connects them.
3. **Create the Blueprint** from `render.yaml`. Render creates: `asquare-host` (private service, docker — no disk; FileStorage is B2-only), `asquare-clamd` (private service, image), `asquare-cloudflared` (background worker, image) and `asquare-internal-db` (Postgres). It prompts once for every `sync: false` variable (table below).
4. **Inspect the private network** in the dashboard and fill in `Edge__TrustedProxyNetworks__0` (see below). The Host should not receive production traffic before this is real.
5. **Cloudflare ingress:** point `api.a-square.org` at `http://asquare-host:8080` (a Render private service is reached by its service name). The existing compose file uses `asquare-backend:8080`; that name does not exist on Render. `app.a-square.org` has no origin yet: the frontends are not in this Blueprint.
6. **Check `asquare-cloudflared`'s first logs.** `dockerCommand: tunnel --no-autoupdate run` mirrors the compose `command:`, but whether Render appends it to the image's ENTRYPOINT identically is unverified.
7. **Migrations and bootstrap** follow the D-038 runbook (idempotent SQL script, manual backup first, maintainer Amby). The database is created with `ipAllowList: []`, so add the maintainer's IP (or use another route) before that step.
8. **Verify:** `/health/live` and `/health/ready` on the Host (private services do not support Render health-check paths, so check by hand), then a scan through clamd.

## Environment variables needing a real value (all on `asquare-host` unless noted)

All are `sync: false` and are prompted for when the Blueprint is first created.

| Variable | Where the value comes from |
|---|---|
| `ConnectionStrings__InternalDatabase` | Render database's internal host, port, user and password, written as an **Npgsql key/value string** (`Host=…;Port=5432;Database=a_square_internal;Username=…;Password=…;SSL Mode=Require`), not Render's `postgres://` URL. `SSL Mode=Require` is explicit on purpose: Render's private network already isolates this traffic, but the connection string should not depend on that alone |
| `Edge__TrustedProxyNetworks__0` | **Render's private-network CIDR. Not known.** See below |
| `Resend__ApiKey`, `Resend__FromEmail`, `Resend__FromName` | Resend account. All three are validated at startup |
| `Turnstile__SecretKey` | Cloudflare Turnstile widget. If unset the Host uses a verifier that does not call Cloudflare |
| `Cors__PublicSiteOrigin` | Public website origin. No code default; unset allows nothing for `/api/v1/cms/*` |
| `MACHINE_CLIENT_SECRET_PEPPER` | Generate and store it safely. Changing or losing it invalidates every stored machine-client secret |
| `MFA_PENDING_PRIVATE_KEY` | RSA private key PEM (multi-line). If unset the Host falls back to `keys/*.pem` files, which the container lacks, and refuses to start |
| `DataProtection__CertificatePath` | Path to a PKCS#12/PFX certificate added as a Render secret file. Protects the Data Protection key ring at rest in Postgres (D-038). If unset the Host refuses to start outside Development |
| `DataProtection__CertificatePassword` | Only if the PFX has a password |
| `TUNNEL_TOKEN` (on `asquare-cloudflared`) | Cloudflare tunnel created in step 1 |

Set as fixed values in `render.yaml` (found in the repo, confirm they are the live hostnames): `ASPNETCORE_ENVIRONMENT=Production`, `ASPNETCORE_URLS=http://0.0.0.0:8080`, `FileStorage__Scanner__Provider=ClamAv`, `__Port=3310`, `__TimeoutSeconds=30`, `FileStorage__Scanner__Host` (from `asquare-clamd`), `Chat__Persistence__Enabled=true`, `Chat__Attachments__MaxBytes=26214400` and the four `Identity__*Origin` values. Object bytes (Files, Chat, Submissions, Profile avatars) live in Backblaze B2 (`FileStorage__BackblazeB2__*`, sync: false). Chat is enabled at launch by D-030; attachments use B2 plus the shared ClamAV service.

## The one value that cannot be filled in yet

`Edge__TrustedProxyNetworks__0` is the CIDR from which the Host trusts the forwarded client IP (`CF-Connecting-IP`), which the rate limiter uses.

- The repository default is `10.0.0.0/8` (`EdgeServiceCollectionExtensions.cs`, `appsettings.Example.json`). It has **no source**: no decision record, doc or config in the repository states Render's private range, and Render's published private-network page did not state a CIDR when checked on 2026-09-25.
- The real range only exists once the Render private network does, so it must be read from the Render dashboard **after** step 3 and entered by hand.
- Wrong in one direction, other peers can spoof the client IP. Wrong in the other, the real proxy is untrusted and the client IP falls back to the proxy's address.
- The variable is `sync: false` so the Blueprint cannot proceed silently with the guess, and an empty value makes the Host refuse to start. The code default still exists, though: if the variable is later deleted, the Host quietly uses `10.0.0.0/8` again. Do not remove it.
