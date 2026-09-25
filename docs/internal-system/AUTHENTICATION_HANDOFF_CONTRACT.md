# Authentication Handoff Contract

> **Amended 2026-09-25 (Phase 0).** Ratified by [D-028](decisions/D-028-IDENTITY-VS-ORGANIZATION.md) (ownership split), [D-035](decisions/D-035-REQUEST-IDENTITY-ADAPTER.md) (permanent request-identity adapter) and [D-037](decisions/D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md) (session, CSRF, origins, edge). The earlier text said authentication and Cloudflare Access were owned by another contributor and that the backend stores no passwords; both statements are withdrawn. The implementation lands in Phase 1; sections marked **(current)** describe the code at `4eeb5e6` until then.

## Ownership

- The internal backend **does** own human authentication. The design is a multi-stage chain: **activation → credentials → MFA → access**. Identity owns credentials, password hashing, sessions and refresh tokens, MFA enrollment (TOTP at launch; WebAuthn deferred), activation and password-reset tokens, workers, machine clients and scopes. Identity owns **nothing about employment**.
- **Organization** owns employees, roles, departments and role assignments. Identity tables reference `employees.id` with a real foreign key.
- **Cloudflare is not an identity source.** Cloudflare Tunnel provides network and tunnel protection only. No `Cf-Access-*` header is trusted, and identity is never derived from Cloudflare.
- Workers authenticate with the current rotated secrets at launch (mTLS deferred, not rejected). Machine clients authenticate with hashed credentials and scopes.
- Identity writes audit events (sign-in, failed sign-in, lockout, password change, MFA enroll/reset, worker-secret operations) through `ISharedAuditEventWriter`.

## Request identity (D-035)

The Host registers a **permanent** `IExternalRequestIdentityAccessor` that:

1. reads the `identity_access` JWT issued by `POST /api/v1/session/establish` (signed with the Host's RSA key) from the HttpOnly cookie, or the Chat hub access-token path;
2. validates signature, issuer, audience, lifetime and authentication version;
3. returns an `ExternalRequestIdentity` whose subject is the token's `sub`, which **is `employees.id`**.

It must never accept client-supplied employee IDs, roles, departments, group memberships or unvalidated identity headers.

`ICurrentEmployeeContextResolver.ResolveAsync` is implemented by the central persistence assembly because module Infrastructure projects are forbidden from referencing the writable `InternalSystemDbContext`. It loads the employee by `employees.id`, requires `EmploymentStatus.Active`, then independently loads active role assignments and department scopes, the optional active department membership, and active organizational-group memberships. It returns an immutable `CurrentEmployeeAuthorizationContext` for feature modules.

**(current)** `TemporaryHumanJwtExternalRequestIdentityAccessor` reports provider `temporary` with the employee id as subject, and the resolver maps that pair to an employee through one active `employee_identity_links` row. Both are replaced in Phase 1.

## Sessions, cookies and browsers (D-037)

- Refresh is `POST /api/v1/session/refresh`, reading the HttpOnly `identity_refresh` cookie whose `Path` is scoped to that route. The token rotates on every refresh; reuse of an old token revokes the whole session family and is audited.
- Cookies are **host-only** on the API host. `Domain=.a-square.org` is never set.
- Browsers call the API host directly with `credentials: "include"`; there is no same-origin `/api` rewrite.
- CORS allows exactly the internal-app origin (all routes) and the public-site origin for `/api/v1/cms/*` only, both with credentials.
- State-changing requests carry `X-Requested-With: fetch` and `Content-Type: application/json` (multipart only on upload routes); anything else is rejected with 400/415.
- `UseForwardedHeaders` runs first and trusts only Render's private network; the client IP comes from `CF-Connecting-IP`.
- On a 401 the client refreshes once, retries, and otherwise redirects to the human-identity login.

## Status enums

Employment status is Organization's: `PendingOnboarding`, `Active`, `Deactivated`. Identity's former `Pending` maps to `PendingOnboarding`; `Disabled` and `Offboarded` map to `Deactivated`. `Suspended` and `Locked` are **credential-level security state in Identity**, not employee status.

## `employee_identity_links`

D-028 drops the table because Entra/Azure is removed, **unless** Phase 0 found a consumer other than the Identity bridge. It found two (the request-identity resolver and the EmploymentPortal onboarding gate, see `phase-0/WRITE_OWNERSHIP_MATRIX.md` §5), so **the table is kept at launch** and dropped later by an ordinary migration once both consumers are re-pointed.

While it exists:

- Authentication integration is the sole writer. `IEmployeeIdentityLinkRequestService` exposes `RequestLinkAsync(LinkEmployeeIdentityRequest, ...)` and `RequestUnlinkAsync(UnlinkEmployeeIdentityRequest, ...)`, implemented in the central persistence assembly. Only the D-011 `identity-link` bootstrap tool calls it today.
- Under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), Employment Portal V1 exposes **no** identity-link HTTP endpoints, must not write the table, and may use `IEmployeeIdentityLinkQueryService` only to **verify** that an active link exists (activate, reactivate and CEO-handover prerequisites). D-028 replaces that check with an Identity credential-existence contract in Phase 1.
- Architecture checks continue to constrain which assemblies may consume the identity-link contracts. Existing `Employment.Application` remains the Bootstrap/D-011 contract area and must not be renamed or merged into EmploymentPortal.
