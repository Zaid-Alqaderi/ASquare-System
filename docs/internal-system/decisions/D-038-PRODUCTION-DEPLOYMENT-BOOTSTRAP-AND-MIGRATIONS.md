# D-038 — Production-Only Deployment, Bootstrap and Migrations

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Repository owner; migration maintainer **Amby (IT lead)**
- Related: [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-011](D-011-COMPANY-BOOTSTRAP-AND-DEV-DATABASE.md), [D-030](D-030-CHAT-MODULE-RATIFICATION.md), [D-033](D-033-MIGRATION-HISTORY-REGENERATION.md), [D-037](D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md); key incident in `docs/security/data-protection-key-revocation.md`
- Decision label in the Phase 0 brief: **D8**

## Context

Go-live is a fixed date under two weeks away. Deployment is production only, on Render; there is no staging. Today: the Host has a `Dockerfile` but there is no `render.yaml`, neither frontend sets `output: "standalone"`, `Bootstrap.Cli migrate` and `company-workforce` refuse to run outside Development (`BootstrapEnvironmentGuard`), Data Protection keys go to the local file system (`PersistKeysToFileSystem`), and one Data Protection key was committed to git and is revoked.

Hosting facts: a Render **private service** (no public URL) runs the Host; `cloudflared` runs as a Render background worker and reaches the Host over Render's private network (Cloudflare gives network and tunnel protection only, not identity); the internal app and the public site are separate Render services; `clamd` is a Render private service on TCP 3310 with about 2 GB RAM; Postgres is Render managed Postgres (development uses the same major version, 18 only if Render offers it); `/storage` is a Render **persistent disk** on the Host, which pins the Host to one instance with no zero-downtime deploys (accepted for launch; `IFileObjectStore` stays so S3 can be added later).

## Decision

| Question | Decision |
|---|---|
| Is there a staging environment? | **No.** Production is deployed by **day 8** and acts as staging until go-live. |
| How is testing done in production before go-live? | With dedicated test employees created through the real flows. They are **Deactivated** before go-live, never hard-deleted. Test content and submissions are archived or closed through the normal workflows. |
| How are migrations applied in production? | With an **idempotent SQL script** from `dotnet ef migrations script --idempotent`, applied by the named maintainer following a runbook. Take a **manual database backup before every run.** `Bootstrap.Cli migrate` stays Development-only. |
| Who is the named migration maintainer? | **Amby (IT lead).** |
| How are the first CEO and administrators created in production? | With a **production-safe `Bootstrap.Cli` command** that refuses to run if any CEO exists, requires an explicit confirmation flag, and writes a shared audit event. |
| How are Data Protection keys stored? | In Postgres (`PersistKeysToDbContext`), protected with a certificate from a Render secret file. Loss of the keys is documented as "all MFA enrollments are lost". |
| Which deployment artifacts are needed? | A backend Host Dockerfile, Next.js `output: "standalone"` for both frontends, and a Render blueprint (`render.yaml`) declaring: the Host (private, with the `/storage` disk), `cloudflared` (worker), both frontends, `clamd` (private) and Postgres. |
| Forwarded headers | Trust only Render's private network; the client IP comes from `CF-Connecting-IP` (D-037). |
| MFA | Human-identity and MFA frontends and workers stay as currently built. |

## Consequences

- The first production migration runs on day 8 or earlier, so D-033's regeneration and the D-028 schema changes must finish before then. Regeneration is impossible afterwards.
- Because production doubles as staging, test employees created before go-live must be deactivated (never deleted, per AGENTS.md §5) and their history stays.
- The single Host instance plus persistent disk means a deploy briefly interrupts service; SignalR has no backplane (D-030).
- The runbook and the production bootstrap command are new artifacts; the Development-only guards on the existing CLI stay.
- The existing Host `Dockerfile` must be checked against these requirements (non-root user, port 8080, health checks) rather than assumed sufficient.

## Open items (recorded 2026-09-25; the decision above is unchanged)

- **Render's private-network CIDR is unconfirmed.** The "Forwarded headers" row says to trust only Render's private network, but no document in this repository states that range. The `10.0.0.0/8` default in `EdgeServiceCollectionExtensions.cs` and `appsettings.Example.json` is an unsourced guess. The real range must be read from the Render dashboard once the private network exists, and set as `Edge__TrustedProxyNetworks__0` (declared `sync: false` in `render.yaml`) before this Host serves production traffic. Render's published private-network page does not state a CIDR either. See [RENDER_SETUP.md](../deployment/RENDER_SETUP.md).
- **Data Protection storage is not yet implemented.** The Host still uses `PersistKeysToFileSystem`; the container file system is not durable, so deploying before the D8 change loses the key ring and every MFA enrollment with it.

## Implementing phase

**Pre-launch.**

## Docs amended

`docs/internal-system/README.md` (Phase 0 status and launch scope). Migration and hosting runbooks are new documents created in Phase 1.
