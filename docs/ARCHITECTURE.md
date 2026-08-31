# Backend Architecture

## System shape

The codebase remains one modular-monolith solution with shared business modules and persistence, but two composition roots:

```text
Public visitor -> Public Next.js -> PublicApi.Host  ----\
                                                        -> PostgreSQL
Internal user  -> Internal portal -> InternalApi.Host --/       |
                                                               -> private Blob storage
```

The Hosts are separate processes, deployments, origins, authentication postures, and managed identities. They may share Domain, Application, selected Infrastructure projects, migrations, and the same PostgreSQL database.

This is not a microservice architecture. Modules are in-process libraries with explicit dependencies.

## Trust boundaries

The asset and abuse-case analysis for these boundaries is maintained in [THREAT_MODEL.md](THREAT_MODEL.md). Implementations follow [SECURE_CODING.md](SECURE_CODING.md); architecture alone is not an authorization or validation control.

### Public Host

- Anonymous public GET routes and gated public submission POST routes only.
- No employee authentication, RBAC, internal list/detail routes, chat, admin controllers, or internal file download.
- Existing public route behavior remains compatible with the landing page.

### Internal Host

- Employee authentication middleware supplied by the authentication owner.
- Named authorization policies, Department/resource checks, internal OpenAPI, and no-store responses.
- Content authoring, careers/services management, submission inboxes, mediated Clean-file download, and chat.
- Must not expose raw Blob URLs, storage keys, or direct database access.

## Solution layout

```text
backend/
  A.Square.PublicApi.slnx
  src/
    A.Square.InternalApi.Authorization/
    A.Square.PublicApi.Host/
    A.Square.InternalApi.Host/
    A.Square.PublicApi.Persistence/
    Modules/
      Departments/{Domain,Application,Infrastructure,Api}/
      CompanyContent/{Domain,Application,Infrastructure,Api}/
      ContentGovernance/{Domain,Application,Infrastructure,Api}/
      Careers/{Domain,Application,Infrastructure,Api}/
      Submissions/{Domain,Application,Infrastructure,Api}/
      Chat/{Domain,Application,Infrastructure,Api}/
  tests/
    A.Square.PublicApi.ArchitectureTests/
    A.Square.PublicApi.FunctionalTests/
    A.Square.PublicApi.IntegrationTests/
    A.Square.InternalApi.FunctionalTests/
    A.Square.InternalApi.AuthorizationTests/
    A.Square.InternalApi.IntegrationTests/
```

Adding Application/Api layers to Content Governance is allowed when the internal content use cases require them. Preserve its existing Domain/Infrastructure behavior.

WP1 implements the separate Internal Host and its architecture/functional test
projects. The Host currently composes shared Infrastructure and Persistence only;
internal feature controller assemblies are added by later work packages. WP2
implements the provider-neutral normalized actor and staff-directory ports plus
named business-capability and D-18 workflow tuple policies. The authentication
adapter is mandatory at startup and is the only production-facing raw-claim and
group-mapping boundary; the only concrete adapter remains in the functional-test
assembly.

## Module ownership

| Module | Owns | May consume |
| --- | --- | --- |
| Departments | Departments, services, features, related revisions/catalogs | Persistence |
| CompanyContent | Company profile, Home blocks, values, contacts, revisions | Persistence |
| ContentGovernance | Draft/publication commands, publication events, content audit | CompanyContent.Domain, Departments.Domain, Persistence |
| Careers | Career opportunities, skills, authoring audit | Departments.Domain, Persistence |
| Submissions | Career applications, service requests, files, status history, acceptance/inbox workflows | Careers.Domain, Departments.Domain, Persistence, Blob abstraction |
| Chat | Conversations, memberships, messages, read cursors | Auth actor/directory abstraction; Department IDs only |

Chat must not reference Submissions, Careers, or Content modules. It stores stable Department IDs but does not query Department EF entities directly from Domain/Application code.

## Dependency direction

```text
*.Domain
*.Application -> its Domain
Persistence -> EF Core/Npgsql only
*.Infrastructure -> its Application, Domain, Persistence
*.Api -> its Application
PublicApi.Host -> public Api/Infrastructure registrations + Persistence
InternalApi.Host -> internal Api/Infrastructure registrations + Persistence + auth adapter
InternalApi.Authorization -> ASP.NET Core authorization abstractions only
```

Approved existing cross-module Infrastructure edges remain:

- Portfolio → Departments.Domain
- Careers → Departments.Domain
- Submissions → Careers.Domain and Departments.Domain
- ContentGovernance → CompanyContent.Domain and Departments.Domain

New approved edge:

- Chat.Infrastructure may consume a narrow staff-directory/actor contract supplied by the Internal Host. It must not reference an authentication provider SDK directly from Domain or Application.

## Persistence

- PostgreSQL is canonical for business, audit, and chat data.
- The existing `PublicWebsiteDbContext` model-contributor pattern remains the default.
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
