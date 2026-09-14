# Access Portal

**Status: Postponed for the MVC/MVP.**

Access Portal is **not** on the active authentication request path. ASP.NET Core currently performs the required authentication and authorization checks securely without it.

Current development priority is on higher-value authentication hardening first — for example `kid` support, signing-key rotation, worker-key rotation, session/revocation handling, and related security infrastructure — before building Access Portal.

---

## Future / Backlog

Intended role: final Cloudflare authentication gateway / protected access entry for normal `/api/*` traffic.

Human Identity + MFA and Machine Identity paths will eventually converge into Access Portal.

### Planned responsibilities

- Final authentication gateway for normal `/api/*` traffic
- Accept Human JWTs and Machine JWTs
- Validate JWT issuer, signature, algorithm, `kid`, audience, expiry, token type/purpose, and other authentication claims
- Support signing-key discovery and key rotation
- Perform final session/revocation checks where appropriate
- Establish trusted caller identity
- ALLOW / DENY requests before forwarding them to ASP.NET Core through Cloudflare
- ASP.NET Core remains responsible for RBAC, permissions, authorization, and business rules

### Out of scope for Access Portal

- `/internal-api/*` remains a completely separate trusted Worker → ASP.NET Core communication path and does **not** go through Access Portal

The Access Gateway is the final authentication authority at the Cloudflare layer once implemented.

This component remains a scaffold only. Authentication is not implemented yet.