# Access Portal

Final Cloudflare authentication gateway / protected access entry.

Eventually responsible for:

- accepting Human JWTs
- accepting Machine JWTs
- verifying trusted issuers
- verifying signatures
- verifying algorithm, kid, audience and expiry
- checking final session/revocation state
- establishing trusted caller identity
- ALLOW / DENY
- forwarding accepted requests toward the protected ASP.NET Core application through Cloudflare

The Access Gateway is the final authentication authority at the Cloudflare layer.

ASP.NET Core remains responsible for authorization, RBAC, permissions and business rules.

This component is a scaffold only. Authentication is not implemented yet.
