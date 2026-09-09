# Authentication Handoff Contract

Authentication and Cloudflare Access remain owned by the authentication contributor. The internal backend stores no passwords, tokens or provider secrets.

The authentication adapter must implement `IExternalRequestIdentityAccessor.ReadAsync` and return an `ExternalRequestIdentity` containing:

- whether the request is authenticated;
- the stable identity-provider identifier;
- the optional stable tenant identifier;
- the stable provider subject identifier.

It must validate those values using the approved provider mechanism. It must never accept client-supplied employee IDs, roles, departments, group memberships or unvalidated identity headers.

`ICurrentEmployeeContextResolver.ResolveAsync` is implemented by the central persistence assembly because module Infrastructure projects are forbidden from referencing the writable `InternalSystemDbContext`. It resolves one active `employee_identity_links` row, requires an active local employee, then independently loads active role assignments and department scopes, the optional active department membership, and active organizational-group memberships. It returns an immutable `CurrentEmployeeAuthorizationContext` for feature modules.

The Host currently registers `UnauthenticatedExternalRequestIdentityAccessor`, which always returns unauthenticated and ignores arbitrary HTTP headers. Tests may replace configuration or services only through test-host dependency injection.

Authentication integration is the sole writer of `employee_identity_links`. Its owner-issued `IEmployeeIdentityLinkRequestService` exposes `RequestLinkAsync(LinkEmployeeIdentityRequest, ...)` and `RequestUnlinkAsync(UnlinkEmployeeIdentityRequest, ...)`, implemented in the central persistence assembly. Employment Portal may submit an onboarding request through that contract but receives no raw table-write capability, cannot reference the central writable persistence project and cannot write the table directly. Architecture checks allow use of this request contract only from Authentication integration, Employment Portal and its central implementation. The contract accepts local employee and validated provider identifiers; it does not provision or validate external identities.
