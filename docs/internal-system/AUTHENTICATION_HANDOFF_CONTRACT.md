# Authentication Handoff Contract

Authentication and Cloudflare Access remain owned by the authentication contributor. The internal backend stores no passwords, tokens or provider secrets.

The authentication adapter must implement `IExternalRequestIdentityAccessor.ReadAsync` and return an `ExternalRequestIdentity` containing:

- whether the request is authenticated;
- the stable identity-provider identifier;
- the optional stable tenant identifier;
- the stable provider subject identifier.

It must validate those values using the approved provider mechanism. It must never accept client-supplied employee IDs, roles, departments, group memberships or unvalidated identity headers.

`ICurrentEmployeeContextResolver.ResolveAsync` is implemented by the central persistence assembly because module Infrastructure projects are forbidden from referencing the writable `InternalSystemDbContext`. It resolves one active `employee_identity_links` row, requires an active local employee, then independently loads active role assignments and department scopes, the optional active department membership, and active organizational-group memberships. It returns an immutable `CurrentEmployeeAuthorizationContext` for feature modules.

The Host currently registers `TemporaryHumanJwtExternalRequestIdentityAccessor` as the temporary external-identity adapter until the final authentication boundary replaces it. Tests may replace configuration or services only through test-host dependency injection.

Authentication integration is the sole writer of `employee_identity_links`. Its owner-issued `IEmployeeIdentityLinkRequestService` exposes `RequestLinkAsync(LinkEmployeeIdentityRequest, ...)` and `RequestUnlinkAsync(UnlinkEmployeeIdentityRequest, ...)`, implemented in the central persistence assembly. Link and unlink writes remain Authentication-owned (and may be used by Authentication integration and by D-011 Bootstrap identity-phase tooling where separately authorized).

Under [D-015](decisions/D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), Employment Portal V1:

- exposes **no** identity-link create, update, delete, or handoff-request HTTP endpoints;
- must not write `employee_identity_links` directly and must not reference the central writable persistence project from module Infrastructure;
- may use an approved Authentication application contract only to **verify** that an active identity link exists (activate, reactivate, and CEO-handover prerequisites).

Architecture checks continue to constrain which assemblies may consume Authentication identity-link contracts. `IEmployeeIdentityLinkQueryService` is the verify-only contract consumed by `EmploymentPortal.Application`. Existing `Employment.Application` remains the Bootstrap/D-011 contract area and must not be renamed or merged into EmploymentPortal. The contract accepts local employee and validated provider identifiers; it does not provision or validate external identities.
