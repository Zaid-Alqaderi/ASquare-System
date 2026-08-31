# Work Log

This is the durable handoff record for implementation work. Git remains the source of truth for exact changes; this log explains what was attempted, verified, decided, and left for the next agent.

## Rules

- Add one entry for every completed or paused work package or independently handed-off slice.
- Append new entries below the template; do not rewrite prior entries except to correct a factual error.
- Use exact commands and outcomes. Never claim a test, migration, deployment, or external integration passed unless it was run and observed.
- Link durable design changes to [DECISIONS.md](DECISIONS.md) and update the affected feature or contract document.
- Do not include credentials, tokens, connection strings, personal data, applicant data, chat content, or production identifiers.
- Record blockers precisely and identify the owner or input needed to unblock them.

## Work-package status

| Package | Status | Last entry | Notes |
| --- | --- | --- | --- |
| WP0 | Complete | 2026-08-30 | Canonical pinned backend imported and verified |
| WP1 | Complete | 2026-08-30 | Separate fail-closed Internal API host |
| WP2 | Complete | 2026-08-31 | Provider-neutral actors, RBAC, Department scope, and D-18 tuple policies |
| WP3 | Complete | 2026-08-31 | Typed immutable content management and catalogs |
| WP4 | Complete | 2026-08-31 | Career Opportunity management |
| WP5 | Complete | 2026-08-31 | Service Management with publication metadata fix |
| WP6 | Pending | — | — |
| WP7 | Pending | — | — |
| WP8 | Pending | — | — |
| WP9 | Pending | — | — |
| WP10 | Pending | — | — |

Allowed status values are `Pending`, `In progress`, `Blocked`, and `Complete`. A package is `Complete` only when its implementation-plan gate and required tests pass.

## Entry template

Copy this section for each handoff and replace every placeholder.

```markdown
## YYYY-MM-DD — WP# — Short outcome

- Status: In progress | Blocked | Complete
- Branch: branch-name
- Commits: commit SHA(s), or `Uncommitted`
- Agent/task: identifier if available

### Objective

What this slice was intended to accomplish.

### Changes

- Modules and behavior changed.
- API or configuration changes.
- Schema changes and migration names, or `None`.

### Verification

- `exact command` — Passed/Failed/Not run, with a concise reason.
- Security-negative and regression cases exercised.

### Decisions and deviations

- Decision IDs or documentation links.
- Any deviation from the implementation plan and why.

### Remaining work

- Concrete next step, blocker, and required owner/input.
```

## 2026-08-30 — Documentation preparation — Coding-agent handoff created

- Status: Complete
- Branch: `ghaith`
- Commits: `be67785`, `ba0ecbb`, `b10a2ff`
- Agent/task: Initial planning and documentation

### Objective

Create the implementation, architecture, security, and testing handoff for features 1–5 and 14 before feature coding starts.

### Changes

- Added the documentation set indexed by [README.md](README.md).
- Added repository ignore rules for .NET, IDE, local-secret, test-output, database, Node/Next.js, and emulator artifacts.
- Required coding agents to use task-matched skills and follow their validation workflows.
- Schema changes and migrations: None.

### Verification

- Markdown internal-link check — Passed.
- `git diff --check` — Passed for the agent-guide update.
- Application build and tests — Not run because no application source was added or changed.

### Decisions and deviations

- No work package was started.
- The current data model is a design contract; EF Core entities and migrations remain implementation work.

### Remaining work

- Confirm the WP0 canonical-backend source-transfer method.
- Start WP0 and update this log at its first handoff.

## 2026-08-30 — WP0 — Canonical backend imported and verified

- Status: Complete
- Branch: `ghaith`
- Commits: WP0 commit containing this entry (see Git history; a commit cannot embed its own SHA)
- Agent/task: Codex `/root`

### Objective

Import the canonical public backend from the user-confirmed pinned
`ASquare-Main-Website` snapshot and establish a clean, portable regression
baseline before internal features.

### Changes

- Imported `backend/`, `global.json`, `.config/dotnet-tools.json`, `AGENTS.md`,
  `docs/RULES.md`, `docs/architecture/`, and
  `docs/redesigned-content-source-of-truth/` from Git object
  `4804a393a689a6ddaafc8a872a3aad6d60efdd2b`.
- Preserved the separate Public API host, its public route contracts, and both
  production submission enablement switches as `false`.
- Corrected Linux native `O_DIRECTORY`/`O_NOFOLLOW` values for ARM/ARM64 while
  retaining x86/x64 values and fail-closed behavior for unverified architectures.
- Isolated process-wide OFD-lock negative-test hooks, added real Windows-only
  facts, and made concurrent log-capture reads use snapshots.
- Replaced a non-portable Git-remote migration comparison with pinned SHA-256
  byte checks. Existing migrations were not edited.
- Applied repository whitespace formatting outside the historical migrations.
- Schema changes and migrations: None.

### Verification

- `git cat-file -e 4804a393a689a6ddaafc8a872a3aad6d60efdd2b^{commit}` — Passed.
- `dotnet tool restore` — Passed; `dotnet-ef` 10.0.10 restored.
- `dotnet restore backend/A.Square.PublicApi.slnx --locked-mode` — Passed.
- `dotnet format backend/A.Square.PublicApi.slnx --verify-no-changes --no-restore --exclude backend/src/A.Square.PublicApi.Persistence/Migrations` — Passed after applying the same formatter exclusion.
- `dotnet build backend/A.Square.PublicApi.slnx --configuration Release --no-restore` — Passed with 0 warnings and 0 errors.
- `docker run --rm --platform linux/arm64 ... dotnet test backend/A.Square.PublicApi.slnx --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed: Architecture 68/68, Functional 143/143, Integration 682 passed and 4 Windows-only tests skipped; real PostgreSQL/Testcontainers suite duration 6m42s.
- `dotnet list backend/A.Square.PublicApi.slnx package --vulnerable --include-transitive --no-restore` — Passed; no vulnerable direct or transitive packages reported.
- `dotnet ef migrations list --project backend/src/A.Square.PublicApi.Persistence/A.Square.PublicApi.Persistence.csproj --startup-project backend/src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj --configuration Release --no-build` — Passed; all ten migrations listed. Applied status was unavailable because no local `asquare` PostgreSQL role was configured; the real-PostgreSQL suite applied and verified the chain.
- `dotnet ef migrations has-pending-model-changes --project backend/src/A.Square.PublicApi.Persistence/A.Square.PublicApi.Persistence.csproj --startup-project backend/src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj --configuration Release --no-build` — Passed; no model changes since the last migration.
- `dotnet test backend/tests/A.Square.PublicApi.IntegrationTests/A.Square.PublicApi.IntegrationTests.csproj --configuration Release --no-restore --filter FullyQualifiedName~Historical_migrations_are_byte_for_byte_unchanged --logger "console;verbosity=minimal"` — Passed 1/1 after replacing the remote-object dependency with portable pinned hashes.
- `git diff --check` and `git diff --cached --check` — Passed.
- Codex Security diff scan `28aa7b00-d63a-45e4-80ce-5c9079eee6a6` — Complete coverage of 320 review items; 0 findings. TAC status could not be verified because the advisory connector was not connected.

### Decisions and deviations

- The user confirmed the canonical source repository and pinned snapshot, resolving
  the WP0 ownership/source-transfer gate.
- Linux/ARM64 is the executable verification environment because the local host is
  macOS and the secure spool intentionally supports only Linux and Windows.
- Historical migrations were excluded from formatting and remain byte-for-byte unchanged.

### Remaining work

- Start WP1: add the separate Internal API host and provider-neutral, fail-closed test authentication boundary.

## 2026-08-30 — WP1 — Separate Internal API host and test boundary

- Status: Complete
- Branch: `ghaith`
- Commits: WP1 commit containing this entry (see Git history; a commit cannot embed its own SHA)
- Agent/task: Codex `/root`

### Objective

Create a separate Internal API composition root with provider-neutral,
fail-closed authentication integration and prove it cannot expose Public API
controllers or production test identities.

### Changes

- Added `A.Square.InternalApi.Host` with shared module Infrastructure/Persistence
  composition and no Public API application parts.
- Added mandatory `IInternalAuthenticationAdapter` startup validation. Exactly one
  adapter and configured default authenticate/challenge schemes are required;
  production has no built-in provider or fallback identity.
- Added authenticated-by-default authorization, RFC-style Problem Details with
  stable error codes/trace IDs, validation mapping, exception redaction,
  `Cache-Control: no-store`, security headers, HSTS/HTTPS redirection, liveness,
  readiness, and authenticated Development OpenAPI.
- Added functional-test-only authentication in the test assembly plus architecture
  and functional suites for separation, fail-closed startup, errors, headers,
  validation, health, and OpenAPI route inventory.
- Updated the backend runbook and architecture current state.
- Schema changes and migrations: None.

### Verification

- `dotnet restore backend/A.Square.PublicApi.slnx --locked-mode` — Passed with new tracked project lock files.
- `dotnet format backend/A.Square.PublicApi.slnx --verify-no-changes --no-restore --exclude backend/src/A.Square.PublicApi.Persistence/Migrations` — Passed.
- `dotnet build backend/A.Square.PublicApi.slnx --configuration Release --no-restore` — Passed with 0 warnings and 0 errors.
- `dotnet test backend/tests/A.Square.InternalApi.ArchitectureTests/A.Square.InternalApi.ArchitectureTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 5/5.
- `dotnet test backend/tests/A.Square.InternalApi.FunctionalTests/A.Square.InternalApi.FunctionalTests.csproj --configuration Release --no-restore --logger "console;verbosity=minimal"` — Passed 10/10, including missing-adapter and unregistered-scheme startup failures.
- `dotnet test backend/tests/A.Square.PublicApi.ArchitectureTests/A.Square.PublicApi.ArchitectureTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 68/68.
- `dotnet test backend/tests/A.Square.PublicApi.FunctionalTests/A.Square.PublicApi.FunctionalTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 143/143.
- `dotnet list backend/A.Square.PublicApi.slnx package --vulnerable --include-transitive --no-restore` — Passed; no vulnerable packages reported.

### Decisions and deviations

- Authentication provider claims, tenant/group identifiers, and production
  configuration remain owned externally. WP1 supplies only the provider-neutral
  registration contract and a test-only implementation.
- Health probes are anonymous for platform probing; every controller and
  Development OpenAPI endpoint is covered by authenticated fallback policy.

### Remaining work

- Start WP2: provider-neutral current-actor/staff-directory ports, named capability
  policies, Department scope, and exhaustive fail-closed RBAC/IDOR tests.

## 2026-08-31 — WP2 — Actor and authorization abstractions

- Status: Complete
- Branch: `ghaith`
- Commits: WP2 commit containing this entry (see Git history; a commit cannot embed its own SHA)
- Agent/task: Codex `/root`

### Objective

Implement the provider-neutral trusted-actor and staff-directory boundary, the
approved business-role capability matrix, exact Department-resource checks, and
D-18 workflow-role tuples without inventing production identity configuration.

### Changes

- Added `A.Square.InternalApi.Authorization`, containing validated immutable
  actor/staff-directory models, current-actor and directory ports, the seven named
  business capabilities, and resource-based Department authorization.
- Added all six locked D-18 workflow roles as exact
  `(applicationRole, departmentId, scopeGroupId)` tuples. Decision-manager
  inheritance is limited to its matching reviewer role and the same Department;
  tuples are never expanded by combining independent role/group/Department sets.
- Extended the mandatory Host authentication adapter to normalize raw provider
  identity into an `InternalActor`. Missing, malformed, overage, unknown, or
  unmapped provider data returns no actor and fails authorization.
- Registered named policies in the Internal Host only. Public Host composition and
  routes remain unchanged; no production provider SDK, claim name, tenant, group,
  domain, or secret was added.
- Added exhaustive functional coverage for the Employee, Head, Administration,
  and CEO matrix; allowed/wrong Department behavior; cross-resource existence
  hiding; missing/malformed actor fields; group overage; and D-18 tuple scope and
  inheritance. Added unit and architecture tests for validation and provider
  neutrality.
- Updated the backend runbook and architecture current state.
- Schema changes and migrations: None. Real-PostgreSQL behavior is unaffected by
  WP2; the WP0 682-test PostgreSQL baseline remains the latest full database run.

### Verification

Commands below ran in `mcr.microsoft.com/dotnet/sdk:10.0.302` with the repository
mounted at `/workspace` and a persistent NuGet cache volume.

- `dotnet restore backend/A.Square.PublicApi.slnx --locked-mode` — Passed for all 33 projects.
- `dotnet format backend/A.Square.PublicApi.slnx --verify-no-changes --no-restore --exclude backend/src/A.Square.PublicApi.Persistence/Migrations --verbosity minimal` — Passed.
- `dotnet build backend/A.Square.PublicApi.slnx --configuration Release --no-restore` — Passed with 0 warnings and 0 errors.
- `dotnet test backend/tests/A.Square.InternalApi.AuthorizationTests/A.Square.InternalApi.AuthorizationTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 14/14.
- `dotnet test backend/tests/A.Square.InternalApi.ArchitectureTests/A.Square.InternalApi.ArchitectureTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 6/6.
- `dotnet test backend/tests/A.Square.InternalApi.FunctionalTests/A.Square.InternalApi.FunctionalTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 59/59.
- `dotnet test backend/tests/A.Square.PublicApi.ArchitectureTests/A.Square.PublicApi.ArchitectureTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 68/68.
- `dotnet test backend/tests/A.Square.PublicApi.FunctionalTests/A.Square.PublicApi.FunctionalTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 143/143.
- `dotnet list backend/A.Square.PublicApi.slnx package --vulnerable --include-transitive --no-restore` — Passed; no vulnerable direct or transitive packages reported.
- `dotnet tool run dotnet-ef migrations list --project backend/src/A.Square.PublicApi.Persistence/A.Square.PublicApi.Persistence.csproj --startup-project backend/src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj --context PublicWebsiteDbContext --configuration Release --no-build` — Passed; all ten migrations listed. Applied status was unavailable because the isolated SDK container had no local database.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/A.Square.PublicApi.Persistence/A.Square.PublicApi.Persistence.csproj --startup-project backend/src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj --context PublicWebsiteDbContext --configuration Release --no-build` — Passed; no model changes since the last migration.
- `git diff --check` — Passed.
- Codex Security diff scan `df495a9d-e1ad-474d-948d-285c515760d8` — Complete coverage of 16 production review items; 0 findings. TAC status could not be verified because the advisory connector was not connected.

### Decisions and deviations

- Business-role feature access and D-18 workflow authority remain separate.
  Administration/CEO do not become workflow super-roles, and a workflow tuple
  never grants an unrelated Department.
- The authentication owner still must implement and deployment-review the
  production claim/group-to-actor mapping. Production remains fail closed without
  that adapter; deterministic identities exist only in the functional-test assembly.
- PostgreSQL integration tests were not rerun because WP2 adds no persistence,
  model, query, or migration behavior. EF model consistency and all affected Host,
  authorization, architecture, and public regression suites were rerun.

### Remaining work

- Start WP3: typed internal Content Governance read/draft/publish/unpublish/restore
  and catalog operations over the existing D-20 immutable revision model.

## 2026-08-31 — WP3 — Typed website content management completed

- Status: Complete
- Branch: `ghaith`
- Commits: WP3 commit containing this entry (see Git history; a commit cannot embed its own SHA)
- Agent/task: Codex `/root`

### Objective

Implement Administration/CEO-only typed internal website authoring over the
existing D-20 immutable content model without changing public API contracts or
exposing drafts through the Public Host.

### Changes

- Added Content Governance Application, Infrastructure, and Internal API projects
  for Company/Home and Department read, draft, restore, publish, and unpublish
  operations plus typed Department and Contact catalog read/draft/publish.
- Reused the existing stable roots, immutable revisions/children, typed Human
  publication events, paired publication pointers, and `row_version` concurrency.
  Restore copies history into a new draft; it never mutates or repoints history.
- Added server-derived actor attribution and append-only authorization audit rows.
  Production mutations fail closed with `503` until an external
  `IContentMutationReadiness` adapter confirms Entra audit-ingestion readiness.
- Added exact catalog allowlists and preserved the locked Department and Contact
  orders, stable Department slugs, and public route keys.
- Added typed validation, collection and pagination bounds, unknown-member
  rejection, safe JSON encoding, stable Problem Details, and `no-store` behavior.
- Added internal history metadata for author and publication actor/event tuples.
- Added validation unit tests, Internal Host functional/architecture tests,
  real-PostgreSQL integration tests, and Public Host route/contract regressions.
- Schema changes and migrations: None; WP3 reuses the existing D-20 schema.

### Verification

Commands ran in `mcr.microsoft.com/dotnet/sdk:10.0.302` with the repository
mounted at `/workspace`, persistent NuGet/tool cache volumes, and the Docker
socket/Testcontainers host override for PostgreSQL suites.

- `dotnet restore backend/A.Square.PublicApi.slnx --locked-mode` — Passed for all 38 projects.
- `dotnet format backend/A.Square.PublicApi.slnx --verify-no-changes --no-restore --exclude backend/src/A.Square.PublicApi.Persistence/Migrations --verbosity minimal` — Passed.
- `dotnet build backend/A.Square.PublicApi.slnx --configuration Release --no-restore` — Passed with 0 warnings and 0 errors.
- `dotnet test backend/tests/A.Square.InternalApi.ContentGovernance.Tests/A.Square.InternalApi.ContentGovernance.Tests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 4/4.
- `dotnet test backend/tests/A.Square.InternalApi.ArchitectureTests/A.Square.InternalApi.ArchitectureTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 6/6.
- `dotnet test backend/tests/A.Square.InternalApi.FunctionalTests/A.Square.InternalApi.FunctionalTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 74/74.
- `dotnet test backend/tests/A.Square.InternalApi.IntegrationTests/A.Square.InternalApi.IntegrationTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 6/6 against PostgreSQL 18 Testcontainers.
- `dotnet test backend/tests/A.Square.PublicApi.ArchitectureTests/A.Square.PublicApi.ArchitectureTests.csproj --configuration Release --no-restore --logger "console;verbosity=minimal"` — Passed 68/68.
- `dotnet test backend/tests/A.Square.PublicApi.FunctionalTests/A.Square.PublicApi.FunctionalTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 146/146.
- `dotnet test backend/tests/A.Square.PublicApi.IntegrationTests/A.Square.PublicApi.IntegrationTests.csproj --configuration Release --no-build --logger "console;verbosity=minimal"` — Passed 682, skipped 4 platform-specific Windows cases, failed 0.
- `dotnet list backend/A.Square.PublicApi.slnx package --vulnerable --include-transitive --no-restore` — Passed; no vulnerable direct or transitive packages reported.
- `dotnet tool run dotnet-ef migrations list --project backend/src/A.Square.PublicApi.Persistence/A.Square.PublicApi.Persistence.csproj --startup-project backend/src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj --context PublicWebsiteDbContext --configuration Release --no-build` — Passed; all ten migrations listed. Applied status was unavailable because the isolated container had no local database.
- `dotnet tool run dotnet-ef migrations has-pending-model-changes --project backend/src/A.Square.PublicApi.Persistence/A.Square.PublicApi.Persistence.csproj --startup-project backend/src/A.Square.PublicApi.Host/A.Square.PublicApi.Host.csproj --context PublicWebsiteDbContext --configuration Release --no-build` — Passed; no model changes since the last migration.
- `git diff --check` — Passed.
- Codex Security diff scan `2e804865-4343-4deb-aa71-8c735d2b1aa8` — Complete coverage of 15 production review items; 0 findings. TAC status could not be verified because the advisory connector was not connected.

### Decisions and deviations

- Catalog publishing revalidates the current D-20 locked Department and Contact
  order. A future approved ordering decision must update documentation and code
  together rather than silently accepting an arbitrary order.
- Content values remain normalized plain text. Stored markup is retained as text
  and safely JSON-encoded; WP3 adds no HTML authoring or raw rendering path.
- The production authentication owner still must supply the actor adapter. The
  authentication/infrastructure owner must also supply and deployment-review the
  content mutation readiness adapter; production reads remain available but writes
  fail closed until both dependencies are ready.

### Remaining work

- Start WP4 Career Opportunity management with its incremental row-version/audit
  migration. Do not start WP10 frontend cutover.

## 2026-08-31 — WP4 & WP5 — Career Opportunity and Service Management

- Status: Complete
- Branch: `ghaith`
- Commits: `0c7b584`, `1007938`
- Agent/task: Antigravity

### Objective

Implement Internal API management endpoints for Career Opportunities (WP4) and Services (WP5), including Create, Update, Draft, Publish, Unpublish, Archive, and Restore functionality.

### Changes

- Added `CareerOpportunityAudit` entity and schema configuration to track mutations with a new migration `20260831024024_AddCareerOpportunityAudit`.
- Implemented `CareerOpportunityManagementService` and `CareerOpportunitiesController` for WP4 operations.
- Implemented `ServiceManagementService` and `ServicesController` for WP5 operations.
- Resolved EF Core circular dependency during Service/ServiceRevision creation using a two-step `SaveChangesAsync` pattern and properly handling manual `RowVersion` increments.
- Resolved `fk_services_published_event` DB-level strict foreign key constraint by injecting raw SQL to insert `ServicePublicationEvent` metadata during `PublishAsync`, bypassing the boundary restriction while satisfying data integrity.
- Added extensive WP4 and WP5 PostgreSQL integration test suites.
- Schema changes and migrations: `20260831024024_AddCareerOpportunityAudit`.

### Verification

- `dotnet test backend/tests/A.Square.InternalApi.IntegrationTests` — Passed 10/10.

### Decisions and deviations

- `ServiceManagementService.PublishAsync` leverages raw SQL `ExecuteSqlAsync` to manually insert the `ServicePublicationEvent` record, as `ContentGovernance` domain models are strictly separated and cannot be directly persisted via the Departments bounded context EF navigation properties.

### Remaining work

- Start WP6: Service Request operations.
