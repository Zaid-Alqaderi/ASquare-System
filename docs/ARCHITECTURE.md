# Backend Architecture

## System shape

The owner-approved architecture uses two independent backends. They communicate
over authenticated HTTPS and do not share source projects or a database:

```text
Public visitor -> Public Next.js -> Website Backend -> Website PostgreSQL/Blob

Internal user -> Internal portal -> Internal Backend -> Internal PostgreSQL
                                      |
                                      +-> authenticated HTTPS -> Website Backend
```

The repositories, processes, deployments, origins, managed identities, source
projects, migrations, and databases are separate. Website-owned operations are
performed by the Website Backend after an authenticated service-to-service call;
the Internal Backend never connects to the website database.

See [WEBSITE_BACKEND_INTEGRATION.md](WEBSITE_BACKEND_INTEGRATION.md) for ownership,
route families, identity propagation, and failure behavior.

## Trust boundaries

The asset and abuse-case analysis for these boundaries is maintained in [THREAT_MODEL.md](THREAT_MODEL.md). Implementations follow [SECURE_CODING.md](SECURE_CODING.md); architecture alone is not an authorization or validation control.

### Website Backend

- Anonymous public GET routes and gated public submission POST routes only.
- No employee authentication, RBAC, internal list/detail routes, chat, admin controllers, or internal file download.
- Existing public route behavior remains compatible with the landing page.

### Internal Backend

- Employee authentication middleware supplied by the authentication owner.
- Named authorization policies, Department/resource checks, internal OpenAPI, and no-store responses.
- Employee-facing Website-owned reads are authorized here and forwarded to the
  Website public API. Website-owned submission acceptance remains on the
  Website. Chat, staff-directory projection, and internal-only data remain local.
- Must not expose raw Blob URLs, storage keys, or direct database access.
- Must not reference Website Backend projects or its EF model.

## Solution layout

```text
backend/
  A.Square.InternalApi.slnx
  src/
    A.Square.InternalApi.Authorization/
    A.Square.InternalApi.Host/
    A.Square.InternalApi.Persistence/
    A.Square.InternalApi.WebsiteIntegration/
    Modules/
      Departments/{Domain,Application,Infrastructure,Api}/
      CompanyContent/{Domain,Application,Infrastructure,Api}/
      ContentGovernance/{Domain,Application,Infrastructure,Api}/
      Careers/{Domain,Application,Infrastructure,Api}/
      Submissions/{Domain,Application,Infrastructure,Api}/
      Chat/{Domain,Application,Infrastructure,Api}/
  tests/
    A.Square.InternalApi.FunctionalTests/
    A.Square.InternalApi.AuthorizationTests/
    A.Square.InternalApi.ChatIntegrationTests/
```

Adding Application/Api layers to Content Governance is allowed when the internal content use cases require them. Preserve its existing Domain/Infrastructure behavior.

WP1 implemented the Internal Host and its architecture/functional test projects.
The original WP0-WP5 implementation imported and directly composed Website
Backend projects; the separation transition removes that coupling in favor of
the Website Integration client. WP2
implements the provider-neutral normalized actor and staff-directory ports plus
named business-capability policies and CEO-only submission command policies. The authentication
adapter is mandatory at startup and is the only production-facing raw-claim and
group-mapping boundary; the only concrete adapter remains in the functional-test
assembly.

## Module ownership

| Module | Owns | May consume |
| --- | --- | --- |
| WebsiteIntegration | Typed clients for Website public reads plus the protected management and submission inbox/workflow contracts | Internal application contracts, HTTP |
| Internal Submissions API | Employee-facing boundary until Website publishes an inbox contract; no submission-owned persistence | Authorization, WebsiteIntegration |
| Chat | Conversations, memberships, messages, read cursors | Auth actor/directory abstraction; Department IDs only |

Chat must not reference Submissions, Careers, or Content modules. It stores stable Department IDs but does not query Department EF entities directly from Domain/Application code.

## Dependency direction

```text
*.Domain
*.Application -> its Domain
InternalApi.Persistence -> EF Core/Npgsql only
*.Infrastructure -> its Application, Domain, InternalApi.Persistence
*.Api -> its Application
InternalApi.WebsiteIntegration -> internal Application contracts + HttpClient
InternalApi.Host -> internal Api + WebsiteIntegration + InternalApi.Persistence + auth adapters
InternalApi.Authorization -> ASP.NET Core authorization abstractions only
```

Approved internal edge:

- Chat.Infrastructure may consume a narrow staff-directory/actor contract supplied by the Internal Host. It must not reference an authentication provider SDK directly from Domain or Application.

## Persistence

- Each backend's PostgreSQL database is canonical only for data that backend owns.
- The Internal Backend has its own DbContext and migration stream.
- Website-owned entities never appear in the Internal DbContext.
- Every module owns its EF configurations and table invariants.
- One centralized migration stream remains acceptable under the existing D-PERSIST decision.
- Never edit historical migrations; add incremental migrations and verify both fresh and incremental upgrade paths.
- Avoid EF navigation properties across module boundaries unless already approved. Reference stable IDs and use application ports.

## Consistency

- Content publish, pointer update, and publication-event insert occur in one transaction.
- Submission workflow status update and history append occur in one transaction.
- Chat message insert commits before SignalR notification is emitted.
- External side effects use existing outbox/retry patterns where durability is required.
- Optimistic concurrency uses explicit expected versions; stale writes return `409`.

Every consistency rule requires a real-PostgreSQL concurrency or rollback test; see [TESTING.md](TESTING.md).

## Caching

- Internal responses and all PII/chat/file responses use `Cache-Control: no-store`.
- Existing public read cache directives remain unchanged.
- A successful content/career/service publication changes the PostgreSQL source of truth. CDN/cache invalidation strategy must respect existing short TTLs; no public API response may expose drafts.

## Health and operations

- Public and Internal Hosts expose separate liveness/readiness endpoints.
- Internal readiness includes PostgreSQL and any non-optional auth/authorization mapping dependencies.
- Chat SignalR connectivity is not allowed to make data persistence lossy; clients can recover through REST history.
- Public submission readiness remains independent for career applications and service requests and stays fail-closed.
