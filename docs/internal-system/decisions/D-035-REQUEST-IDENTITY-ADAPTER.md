# D-035 — Permanent Request-Identity Adapter

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Shared foundation / Identity
- Related: [D-028](D-028-IDENTITY-VS-ORGANIZATION.md), [D-037](D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md); supersedes the Cloudflare-Access assumptions in `AUTHENTICATION_HANDOFF_CONTRACT.md`
- Decision label in the Phase 0 brief: **D5**

## Context

`TemporaryHumanJwtExternalRequestIdentityAccessor` (Host) reads the Identity-issued human JWT cookie and reports it to the foundation as provider `temporary` with the employee id as the subject. `DatabaseCurrentEmployeeContextResolver` then maps `(provider, tenant, subject)` to an employee through `employee_identity_links`. The handoff contract still describes Cloudflare Access (`Cf-Access-*`) as the identity source, which the project no longer uses.

## Decision

| Question | Decision |
|---|---|
| What replaces `TemporaryHumanJwtExternalRequestIdentityAccessor`? | A **permanent accessor** that validates the `identity_access` JWT issued by `session/establish` (signed with the Host's RSA key) and resolves `sub` to `employees.id`. |
| Is Cloudflare Access (`Cf-Access-*`) the identity source? | **No.** Cloudflare Tunnel provides network protection only. Identity comes from our own worker chain. `AUTHENTICATION_HANDOFF_CONTRACT.md` is updated accordingly. |

## Consequences

- The resolver reads `employees` directly (`sub` = `employees.id`, employee must be `Active`), so consumer 1 of `employee_identity_links` (see D-028 and `phase-0/WRITE_OWNERSHIP_MATRIX.md` §5) disappears. Consumer 2, the EmploymentPortal activation gate, still needs replacing with an Identity credential-existence contract before the link table can be dropped.
- `IExternalRequestIdentityAccessor`'s `Provider` and `TenantId` fields become vestigial; removal is a later cleanup, not a launch requirement.
- The Chat hub keeps its access-token query path (`ChatHubAccessToken`) but validates the same JWT.
- Cloudflare's role is limited to the tunnel and edge protection; it is not an identity provider and no `Cf-Access-*` header is trusted.

## Implementing phase

**Pre-launch.**

## Docs amended

`docs/internal-system/AUTHENTICATION_HANDOFF_CONTRACT.md`, `docs/internal-system/CANONICAL_DATA_MODEL.md`, `AGENTS.md` §6.
