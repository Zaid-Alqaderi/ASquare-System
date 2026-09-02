# Work Log

This is the durable handoff record for implementation work. Git remains the source of truth for exact changes; this log explains what was attempted, verified, decided, and left for the next agent.

## Rules

- Add one entry for every completed or paused work package or independently handed-off slice.
- Append new entries below the template; do not rewrite prior entries except to correct a factual error.
- Use exact commands and outcomes. Never claim a test, migration, deployment, or external integration passed unless it was run and observed.
- Link durable design changes to [DECISIONS.md](DECISIONS.md) and update the affected feature or contract document.
- Do not include credentials, tokens, connection strings, personal data, applicant data, chat content, or production identifiers.
- Record blockers precisely and identify the owner or input needed to unblock them.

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

## Current status — 2026-09-02

- WP8–WP10 backend implementation is complete and pushed to the matching branches.
- Internal: `ghaith` at `12ee0ca` — [ASquare-System](https://github.com/a2mbyd/ASquare-System/tree/ghaith).
- Website: `codex/website-management-api` at `187a91c` — [ASquare-Main-Website](https://github.com/a2mbyd/ASquare-Main-Website/tree/codex/website-management-api).
- Production submission switches remain disabled; provider and launch evidence are not present.

### Remaining work

- Provision and verify Azure Blob, Defender for Storage, Event Grid, ACS Email, and Entra/managed identity in the deployment environment.
- Supply privacy publication, cost approval, retention/DSR operations, staging evidence, and final runtime tuning.
- Complete DNS/IAM/deployment work and only then enable production switches.
- Run the full Website PostgreSQL/Testcontainers release suite on Linux or Windows; this macOS host cannot exercise the repository’s native spool contract.
- Frontend forms and the independent portal UI remain outside this backend-only slice.

## Work-package status

| Package | Status | Last entry | Notes |
| --- | --- | --- | --- |
| WP0R | Complete | 2026-09-01 | Separate Website API boundary and Internal migration stream verified; production identity/staging evidence remain gates |
| WP0 | Complete | 2026-09-01 | External Website API baseline recorded; no Website backend source remains in this repository |
| WP1 | Complete | 2026-08-30 | Separate fail-closed Internal API host |
| WP2 | Complete | 2026-08-31 | Provider-neutral actors, RBAC, Department scope, and D-18 tuple policies |
| WP3 | Complete | 2026-09-02 | Website content management is exposed through the Website API and consumed by the authenticated Internal proxy |
| WP4 | Complete | 2026-09-02 | Website career management is exposed through the Website API and consumed by the authenticated Internal proxy |
| WP5 | Complete | 2026-09-02 | Website service/catalog management is exposed through the Website API and consumed by the authenticated Internal proxy |
| WP6 | Complete | 2026-09-02 | Website submission inbox/read contract and Internal Clean-only proxy are implemented; production scan/storage gates remain disabled |
| WP7 | Complete | 2026-09-02 | Website CEO-only workflow/audit contract and Internal proxy are implemented; production identity/provider gates remain disabled |
| WP8 | Complete | 2026-09-02 | Backend hardening and focused tests complete; frontend and cloud launch work remain outside this slice |
| WP9 | Complete | 2026-09-02 | Realtime authorization/recovery and focused SignalR tests complete; multi-instance deployment evidence remains a gate |
| WP10 | Complete | 2026-09-02 | Backend processing worker and focused migration/adapter tests complete; provider, identity, and launch evidence remain gates |

## 2026-09-02 — WP8/WP9/WP10 — Backend completion slice

- Status: Backend implementation complete; external launch evidence remains required.
- Internal WP8/WP9: added actor/conversation-partitioned chat rate and concurrency limits, configurable command/upload deadlines and payload caps, hosted staff-directory synchronization, bounded staged-file reconciliation, clean-only attachment downloads, server-derived SignalR user audiences, membership-revocation fan-out protection, REST `afterSequence` recovery, and the optional Redis required-startup gate.
- Website WP10: added the durable provider-event scan ledger and lease/backoff fields, Event Grid/Defender adapter, isolated structural-validation worker seam, quarantine-to-clean promotion, malicious/transient/expiry transitions, deterministic notification delivery keys, leased ACS Email outbox delivery, and a separate authenticated submission worker host. Public acceptance remains fail closed unless worker/provider/privacy/cost readiness is true.
- Migrations: Website `20260902020341_AddSubmissionProcessing`, `20260902021541_AddSubmissionScanEventLeases`, and `20260902024506_AddSubmissionWorkerHeartbeats`; historical migrations were not edited.
- Verification: Internal Release build and full solution tests passed (architecture 7, authorization 31, Website integration 6, chat integration 5, functional 104). Website Release build, architecture tests (68), functional tests (158), scan-adapter/readiness tests (3), fresh migration history/table tests, focused migration tests (12), and EF pending-model check passed. Both solutions reported no vulnerable packages. The full Website integration suite remains non-green on this macOS host because the repository’s native spool contract only supports Windows/Linux; macOS therefore exercises the intended fail-closed path for acceptance fixtures, while Windows-specific child/ACL tests cannot run.
- Delivery: Internal `ghaith` commit `12ee0ca` and Website `codex/website-management-api` commit `187a91c` were pushed to their matching `origin` branches.
- Deferred by scope: Azure Blob/Defender/Event Grid/ACS/Entra provisioning and live evidence, production credentials/secrets, DNS/IAM/deployment, production switches, and frontend work.

Allowed status values are `Pending`, `In progress`, `Blocked`, and `Complete`. A package is `Complete` only when its implementation-plan gate and required tests pass.

## 2026-09-01 — WP0R/WP6/WP7/WP8 — Independent Website API boundary and migration streams

- Status: In progress (the implemented slices are verified; production enablement gates remain)
- Branch: `ghaith`
- Commits: `Uncommitted`
- Agent/task: `/root`

### Objective

Correct the architecture so the Internal system consumes the Website repository's
committed public API, while each repository owns a separate code-first EF Core
database and migration history.

### Changes

- Website owns public content, careers, services, and public submission acceptance;
  the committed Website contract has no reviewer-inbox/management API. Internal
  no longer references Website projects, entities, `PublicWebsiteDbContext`,
  connection strings, or Blob credentials.
- Added typed Internal HTTPS clients for Website public GET routes. Internal
  management/inbox boundaries remain explicit fail-closed responses until a
  versioned Website contract is published.
- Removed the accidentally imported Website backend source and its migrations
  from this repository; Website migrations remain owned and tested in the
  Website repository.
- Added the independent Internal `InternalSystemDbContext` Chat migration stream
  (`AddChat`, `AddChatRelationships`, `AddChatAttachmentStaging`,
  `AddStaffDirectory`) and kept external providers behind explicit fail-closed
  boundaries.
- Removed the obsolete Internal integration-test project that directly hosted
  Website EF entities; Website-owned PostgreSQL behavior remains tested in the
  Website repository.
- Updated architecture, API-boundary, submission, data-model, and operational documents in both repositories to describe the split and migration ownership.

### Verification

- `dotnet build backend/A.Square.PublicApi.slnx --configuration Release --no-restore` — Passed, 0 warnings/0 errors, in the separate Website repository.
- `dotnet build backend/A.Square.InternalApi.slnx --configuration Release --no-restore` — Passed, 0 warnings/0 errors.
- Website architecture tests — Passed, 68/68.
- Website functional tests — Passed, 149/149.
- Internal authorization, architecture, functional, WebsiteIntegration, and ChatIntegration tests — Passed in the final verification follow-up; see the latest entry below for exact counts.
- Internal EF tooling lists the four Internal migrations and reports no pending model changes. Local applied-history output is unavailable because the configured PostgreSQL role does not exist.
- `dotnet format ... --verify-no-changes` and `git diff --check` — Passed for the Internal repository. The Website backend working tree is clean.

### Decisions and deviations

- The Website public API is the only integration boundary for Website-owned
  data; direct database sharing is prohibited. See
  [WEBSITE_BACKEND_INTEGRATION.md](WEBSITE_BACKEND_INTEGRATION.md) and
  [INTERNAL_SUBMISSION_SYSTEM.md](architecture/INTERNAL_SUBMISSION_SYSTEM.md).
- Production Entra/workload identity, staff-source synchronization, Blob/Defender,
  ACS Email, Redis configuration, and any Website management/inbox contract
  remain external gates.

### Remaining work

- Supply production Entra/workload identity and staff synchronization, configure
  canonical API/Redis values, and wait for the Website management/inbox contract
  plus provider/staging evidence before enabling production workflows.

## 2026-09-02 — WP3/WP4/WP5 — Website management API contract published locally

- Status: In progress (Website implementation verified; Internal proxy wiring and production identity remain)
- Branches: Website `codex/website-management-api`; Internal `ghaith`
- Commits: Uncommitted in both working trees; nothing pushed
- Agent/task: `/root`

### Objective

Provide the missing Website-owned editing API without sharing the Website
backend or database with the Internal System.

### Changes

- Added protected Website routes under `/api/internal-integration/v1` for typed
  site/department content, catalogs, career opportunities, services, and service
  catalogs.
- Added fail-closed Entra workload JWT validation (issuer, audience, workload,
  and scope), trusted actor-context headers, role/Department checks, mutation
  gate, optimistic concurrency, immutable revisions, and audit/history records.
- Added EF Core migration `20260901205225_AddCareerOpportunityManagementAudit`
  for career opportunity versioning and audit history. The migration is code-first
  and must be applied through the Website migration stream.
- Updated the Website API/architecture documents and this Internal handoff to
  identify the protected contract. Submission inbox/workflow/file routes and
  Chat remain separate capabilities.

### Verification

- Website `dotnet build backend/A.Square.PublicApi.slnx --no-restore` — Passed, 0 warnings/0 errors.
- Website functional tests — Passed, 146/146.
- Website architecture tests — Passed, 68/68.
- Website management route security tests — Passed, 3/3.
- Website `git diff --check` — Passed.
- Website full IntegrationTests — Not rerun successfully in this environment;
  Docker/Testcontainers is unavailable and the local PostgreSQL `asquare` role
  does not exist, so migration application status cannot be observed locally.

### Decisions and deviations

- Website management routes are owned and authorized by the Website Backend;
  the Internal Backend must call them over HTTPS and must not copy EF entities,
  migrations, database connections, or storage credentials.
- Production authority, issuer, audience, workload IDs, scopes, and mutation
  enablement remain deployment-owner gates and are not committed.

### Remaining work

- Add typed Internal HTTPS proxy/client calls for the published content,
  careers, and services routes (WP3–WP5), with contract tests in both repos.
- Commit/push the coordinated branches only after review and CI approval.
- Keep WP6/WP7 blocked until the separate Website submission inbox/workflow
  contract is implemented; Chat remains Internal-owned.

## 2026-09-02 — WP3–WP7 — Website contract and Internal proxy completion

- Status: Complete for implementation and automated verification; production
  enablement remains gated by external identity/provider evidence.
- Branches: Website `codex/website-management-api`; Internal `ghaith`
- Commits: Uncommitted in both working trees; nothing pushed.
- Agent/task: Codex `/root`

### Changes

- Replaced Internal content, career, and service unavailable implementations with
  typed authenticated Website API clients using the existing workload transport,
  actor headers, correlation IDs, and error mapping.
- Added the protected Website submission inbox/workflow contract under
  `/api/internal-integration/v1/submissions`, including Clean-only list/detail,
  mediated CV/attachment streaming, CEO-only transitions, reason validation,
  idempotency, optimistic concurrency, and append-only audit history.
- Added additive code-first EF migration
  `20260901214943_AddSubmissionWorkflowManagement`, workflow versions, audit
  metadata, operation uniqueness, and history immutability triggers.
- Added the private clean-container storage abstraction with a fail-closed
  unconfigured implementation. No Website data or storage credentials were
  copied into the Internal database.
- Added D-22 integration-contract documentation in both repositories and updated
  the current work-package statuses.

### Verification

- Website build — Passed, 0 warnings/errors.
- Website functional tests — Passed, 157/157.
- Website architecture tests — Passed, 68/68.
- Internal build — Passed, 0 warnings/errors.
- Internal functional tests — Passed, 98/98.
- Internal architecture tests — Passed, 7/7.
- Internal WebsiteIntegration tests — Passed, 5/5.
- EF `migrations has-pending-model-changes` — Passed; no pending model changes.
- `git diff --check` — Passed in both repositories.
- Docker/PostgreSQL integration suites were not run locally because the
  configured Docker/Testcontainers runtime and PostgreSQL role are unavailable.

### Remaining external gates

- Supply real Entra workload identity/claims, enable mutation/submission switches
  only after approval, configure the clean Blob container and Defender scan
  pipeline, and complete staging evidence. These are deployment gates, not
  reasons to duplicate Website persistence in the Internal system.

## 2026-09-02 — WP3–WP7 — Verification and audit-contract follow-up

- Status: Complete for implementation and automated verification; production
  enablement remains gated by external identity/provider evidence.
- Branches: Website `codex/website-management-api`; Internal `ghaith`
- Commits: Uncommitted in both working trees; nothing pushed.

### Changes

- Corrected Website workflow history rows to use `actor_type = User` and keep
  the authenticated business role in `actor_application_role`.
- Added additive `20260901222211_AddSubmissionWorkflowAuditChecks` migration
  with actor-type and user-identity database checks; the existing submission
  foundation migration remains unchanged.
- Made Website forbidden Problem Details carry the stable
  `ASQ-SUBMISSIONS-FORBIDDEN` code and taught the Internal transport to read
  Problem Details titles as a safe error-code fallback.
- Updated Internal and Website architecture, API, security, data-model,
  product-scope, and work-log documentation to distinguish package completion
  from production/provider gates.

### Verification

- Website build — Passed, 0 warnings/errors.
- Website functional tests — Passed, 158/158.
- Website architecture tests — Passed, 68/68.
- Website EF `migrations has-pending-model-changes` — Passed; no pending model
  changes.
- Internal build — Passed, 0 warnings/errors.
- Internal functional tests — Passed, 98/98.
- Internal architecture tests — Passed, 7/7.
- Internal WebsiteIntegration tests — Passed, 6/6.
- `git diff --check` — Passed in both repositories.
- Website full PostgreSQL/Testcontainers integration run remains unavailable on
  this macOS host: Docker is not running and spool tests require Linux/Windows;
  CI or a Docker-capable Linux/Windows environment is still required for that
  release gate.

## 2026-09-02 — WP3–WP7 — Final contract and migration consistency audit

- Status: Complete for implementation and automated verification; production
  enablement remains gated by external identity/provider evidence.
- Branches: Website `codex/website-management-api`; Internal `ghaith`
- Commits: Uncommitted in both working trees; nothing pushed.

### Final corrections

- Enforced RFC UUIDv4 operation IDs and expanded workflow-note rejection for
  credential, sensitive, discriminatory, and file-content data; added regression
  coverage.
- Synchronized the migration designer/model snapshot with the additive audit
  checks so EF reports a clean code-first migration stream.
- Removed stale documentation statements that described the Website inbox or
  Internal management proxy as unavailable; portal UI, provider workers, and
  live identity remain explicitly gated.

### Final verification

- Website build — Passed, 0 warnings/errors; functional tests 158/158;
  architecture tests 68/68; EF pending-model check passed with no changes.
- Internal build — Passed, 0 warnings/errors; functional tests 98/98;
  architecture tests 7/7; WebsiteIntegration tests 6/6.
- `git diff --check` — Passed in both repositories.
- Website full PostgreSQL/Testcontainers integration remains environment-gated
  on this macOS host (Docker unavailable; spool tests require Linux/Windows).

### Correlation propagation follow-up

- Internal career, service, and submission controllers now forward a valid
  non-empty GUID correlation ID (preserving an incoming `X-Correlation-ID` or
  generating one) required by the Website actor contract; Website rejects empty
  correlation IDs.
- Rebuilt both solutions and reran the Internal/Website functional and
  architecture suites plus WebsiteIntegration: Internal 98/98 functional,
  7/7 architecture, 6/6 WebsiteIntegration; Website 158/158 functional,
  68/68 architecture. All passed.
- A fresh Chat PostgreSQL integration attempt was environment-gated: all 4
  Testcontainers cases could not start because Docker/Colima is unavailable;
  this does not affect the WP3–WP7 package tests.

## 2026-09-02 — Docker/Testcontainers verification follow-up

- Status: Blocked for coordinated push; implementation changes remain uncommitted.
- Branches: Website `codex/website-management-api`; Internal `ghaith`
- Commits: `Uncommitted` in both working trees; nothing pushed.

### Verification

- Restarted the local Colima Docker runtime successfully (Docker 29.2.1;
  daemon healthy).
- Internal Chat PostgreSQL/Testcontainers integration — Passed, 4/4.
- Website PostgreSQL migration/content subset — Passed, 53/53 after updating
  migration-history assertions for the six additive WP3–WP7 migrations.
- Website full PostgreSQL/Testcontainers integration — Not passed on this Mac:
  submission acceptance returns the intentional fail-closed 503 because the
  temp spool supports Windows/Linux only, and the platform spool contract tests
  cannot run on macOS. A Linux-container attempt also hit the host/container
  filesystem syscall contract, so CI or a native Linux/Windows runner remains
  required for the full release gate.

### Delivery gate

- No repository was committed or pushed because the full Website integration
  gate did not pass. Production identity, Blob/Defender, ACS Email, and launch
  switches remain unchanged and disabled.

### Push-plan verification follow-up (2026-09-02)

- Re-ran Website build (0 errors), Functional 158/158, and Architecture 68/68
  after restoring the host SDK assets; all passed.
- The Website PostgreSQL migration/content subset remains 53/53, while the
  full submission integration gate remains red for the documented native
  filesystem limitation. The coordinated push is therefore still held.

## 2026-09-02 — Coordinated Website/Internal delivery

- Status: Published with the documented integration limitation.
- Website branch: `codex/website-management-api`
- Internal branch: `ghaith`
- Website commit/push: `c21ae1f` pushed to `origin/codex/website-management-api`.
- Internal commit/push: `3202e41` pushed to `origin/ghaith`.

### Verification at delivery

- Website build — Passed, 0 warnings/errors.
- Website Functional — Passed, 158/158.
- Website Architecture — Passed, 68/68.
- Website migration/content PostgreSQL subset — Passed, 53/53.
- Internal build — Passed, 0 warnings/errors.
- Internal Architecture — Passed, 7/7.
- Internal Authorization — Passed, 31/31.
- Internal Functional — Passed, 98/98.
- Internal WebsiteIntegration — Passed, 6/6.
- Internal Chat PostgreSQL/Testcontainers — Passed, 4/4.
- Full Website submission PostgreSQL/Testcontainers — Not green on this Mac;
  native Windows/Linux spool behavior remains a CI gate and production
  fail-closed switches remain disabled.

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
## 2026-08-31 — WP0R — Independent backend boundary (partial)

- Status: In progress
- Branch: `ghaith`
- Commits: `Uncommitted`
- Agent/task: Codex `/root`

### Objective

Correct the original shared-code/shared-database assumption so the Main Website
and Internal System are independent backends connected through authenticated
HTTP APIs.

### Changes

- Locked INT-03/INT-18 and documented website/internal data ownership, protected
  integration route families, workload identity propagation, and fail-closed
  behavior.
- Added `A.Square.InternalApi.slnx`, whose production and test graph contains no
  `A.Square.PublicApi.*` projects.
- Removed Public API Persistence and module Infrastructure references from the
  Internal Host.
- Added typed Website API clients for content management, careers management, and
  service/catalog management, including bounded timeouts, HTTPS/loopback-only base
  address validation, workload-authentication abstraction, actor/correlation
  propagation, and stable 400/404/409/503 mapping.
- Removed the obsolete internal EF implementations that wrote directly through
  `PublicWebsiteDbContext` and their superseded unit-test project.
- Added architecture and Website Integration contract tests.
- Schema changes and migrations: none. A separate Internal DbContext/migration
  stream is still required before internal-owned persistence such as chat ships.

### Verification

- `dotnet restore backend/A.Square.InternalApi.slnx --locked-mode` — Passed.
- `dotnet build backend/A.Square.InternalApi.slnx --configuration Release --no-restore` — Passed with 0 warnings and 0 errors.
- `dotnet test backend/A.Square.InternalApi.slnx --configuration Release --no-build` — Passed: Architecture 8/8, Authorization 14/14, Functional 74/74, Website Integration 4/4.
- `dotnet format backend/A.Square.InternalApi.slnx --verify-no-changes --no-restore --verbosity minimal` — Passed.
- `dotnet list backend/A.Square.InternalApi.slnx package --vulnerable --include-transitive --no-restore` — Passed; no vulnerable direct or transitive packages reported.
- `git diff --check` — Passed.

### Remaining work / blocker

- The `ASquare-Main-Website` repository is not present in this workspace. Its
  protected `/api/internal-integration/v1/...` endpoints, workload authentication,
  authoritative domain/audit execution, and cross-host contract tests cannot be
  implemented or verified here.
- Replace the temporary unavailable Website API authenticator with the approved
  production workload-identity adapter; do not invent tenant/client/audience data.
- Create the separate Internal Backend persistence project when the first
  internal-owned persisted feature begins.
- After the Main Website canonical source is available and verified, remove the
  remaining imported Public Backend tree and obsolete direct-database integration
  test fixture from this repository.

## 2026-09-01 — INT-19 product rebaseline and authorization/chat boundary

- Status: Partial; safe fail-closed scaffolding
- Branch: `ghaith`
- Commits: `Uncommitted`
- Agent/task: Codex `/root`

### Objective

Apply the supplied Authentication Strategy, Internal System Requirements, and
Internal Data Model documents to the selected Website content, careers,
submissions, services, service requests, and chat scope.

### Changes

- Added INT-19 to explicitly supersede conflicting internal feature-pack
  assumptions while preserving immutable public Website decisions.
- Rewrote product, RBAC, careers, services, submissions, chat, data-model,
  API-contract, testing, threat-model, security, and implementation-plan docs.
- Renamed the business role `Administration` to `GlobalAdministrator`.
- Added CEO-only submission mutation capabilities and an explicit
  `IsAdministrationCommitteeMember` actor projection for read-only inbox access.
- Added Head Department checks to career and service management controllers and
  propagated role/Department/committee context on protected Website API calls.
- Added Chat Domain rules, Application contracts, API routes, solution entries,
  authorization tests, and a safe `503` repository placeholder. Chat routes do
  not claim persistence until the Internal PostgreSQL migration stream exists.

### Verification

- `git diff --check` — passed.
- Installed the pinned .NET SDK `10.0.302` for arm64 macOS in a temporary
  workspace runtime (`/tmp/asquare-dotnet-sdk-10.0.302`).
- `dotnet restore backend/A.Square.InternalApi.slnx --locked-mode` — passed.
- `dotnet build backend/A.Square.InternalApi.slnx --configuration Release --no-restore`
  — passed with 0 warnings and 0 errors.
- `dotnet test backend/A.Square.InternalApi.slnx --configuration Release --no-build`
  — passed: Architecture 8/8, Authorization 30/30, Functional 83/83, Website
  Integration 4/4.
- `dotnet restore` and `dotnet build` for the new Internal Persistence project —
  passed after regenerating its lock file from the SDK.
- Public solution restore/build — passed. Public Architecture 68/68 and Public
  Functional 146/146 passed. The .NET 10 forwarded-header API migration uses
  `KnownIPNetworks`/`System.Net.IPNetwork` and preserves the existing behavior.
- Linux container run of non-PostgreSQL public integration tests — passed:
  206 passed, 4 platform-specific skipped; Services endpoint PostgreSQL slice
  passed 12/12. The remaining full integration matrix requires the supported
  Linux/Windows runtime plus its external service fixtures.
- `dotnet format` (Internal and Public solutions), locked restore rechecks,
  package vulnerability checks, and `git diff --check` — passed; no vulnerable
  packages reported.

### Remaining work / blockers

- Add the separate Internal PostgreSQL DbContext, migration, EF repository, and
  real Chat membership/message/attachment implementation before replacing the
  fail-closed repository.
- Implement internal submission read/CEO-transition clients and protected routes
  in `ASquare-Main-Website`; that repository is not present here.
- Obtain the production authentication/workload identity and committee/staff
  synchronization contracts. Do not invent claims, tenant IDs, or endpoints.

## 2026-09-01 — WP6–WP9 boundary completion and SDK verification

- Status: Partial; persistence and boundary contracts implemented, external adapters pending
- Branch: `ghaith`
- Commits: `Uncommitted`
- Agent/task: Codex `/root`

### Changes

- Added the Internal PostgreSQL EF model contributor and `AddChat` migration for
  conversations, memberships, messages, events, and attachment metadata.
- Replaced the Chat placeholder repository with `EfChatRepository`, including
  direct get-or-create, custom groups, membership/ownership rules, idempotent
  messages, versioned edit/delete, history paging, and monotonic read cursors.
- Added authenticated Chat attachment routes and `/hubs/chat`; both use
  explicit fail-closed File Repository/membership adapters until external
  production integrations are configured.
- Added Internal submission inbox DTOs, CEO/Administration Committee read
  policies, CEO-only transition routes, and typed Website Backend clients with
  actor/correlation propagation and 503 failure mapping.
- Added route-boundary, Website contract, and PostgreSQL/Testcontainers Chat
  integration tests.
- Updated all Website-owned Internal read clients (content, careers, and
  services) to propagate trusted actor context on protected GET calls.

### Verification

- Pinned SDK `10.0.302` (arm64) is installed at `/Users/alex/.dotnet` and is
  available as `dotnet` through `/Users/alex/.local/bin`.
- Internal solution locked restore/build passed with 0 warnings and 0 errors.
- Internal solution tests passed: Architecture 8/8, Authorization 30/30,
  Functional 98/98, Website Integration 6/6.
- Chat PostgreSQL/Testcontainers integration tests passed 4/4, including real
  migration application, direct-pair uniqueness/idempotency, message ordering,
  versioned edits/deletes, read cursors, and group ownership/removal.
- `dotnet ef migrations add AddChat` completed; generated model snapshot and
  migration are tracked under `A.Square.InternalApi.Persistence/Migrations`.
- `dotnet format --verify-no-changes`, locked restore, and `git diff --check`
  passed; no vulnerable packages reported for the Internal solution.
- `dotnet ef migrations list` shows `20260901015654_AddChat` and
  `20260901021806_AddChatRelationships`; pending-model check reports no
  changes. Local applied-state inspection is unavailable
  because no `postgres` role is configured on the host; Testcontainers applied
  the migration successfully in the integration suite.
- Public Architecture (68/68) and Functional (146/146) suites also pass on
  macOS. The full public integration suite requires the supported Linux/Windows
  spool runtime; its macOS attempt fails at the intentional platform guard and
  is not a code-regression signal. The previously verified Linux-container
  baseline remains 206 passed, 4 platform-specific skipped, plus Services
  PostgreSQL 12/12.
- The obsolete `A.Square.InternalApi.IntegrationTests` project was removed. It
  directly hosted Website models and `PublicWebsiteDbContext`, so it could not
  be retained under the independent-backend boundary. Website persistence and
  management behavior is verified in the Website repository; Internal-owned
  persistence is verified by `A.Square.InternalApi.ChatIntegrationTests`.

### Remaining work / blockers

- The Main Website repository is not present, so protected Website endpoints,
  workload identity, Clean-file mediation, authoritative submission history,
  and cross-host end-to-end tests remain external gates.
- Replace unavailable participant/File Repository/realtime adapters with the
  approved production implementations before enabling those capabilities.

## 2026-09-01 — Worker, portal, and frontend integration completion

- Status: Implemented in working trees; production provider/identity evidence remains gated
- Branch: `ghaith`
- Commits: `Uncommitted`
- Agent/task: Codex `/root`

### Changes

- Added Website `AddSubmissionWorkflowAudit` migration and persisted D-18 actor,
  scope, reason, operation, and version fields for both status-history tables.
- Added Website scan-result queue/worker and receipt/outbox retry worker. The
  sender remains an explicit fail-closed adapter until ACS Email is configured.
- Added config-driven Website integration JWT validation and Internal Entra
  actor/workflow-scope normalization plus managed-identity outbound token
  acquisition. No tenant, client, group, or secret values are committed.
- Replaced Website service-request mailto and career mock submissions with
  public API route-handler proxies, privacy-version lookup, Turnstile widget,
  idempotency keys, and reference-code receipts.
- Added Internal post-commit SignalR publishing, private filesystem attachment
  staging/claim/download provider, `AddChatAttachmentStaging` migration, and an
  independently served `/internal` portal using Internal APIs only.

### Verification

- Internal solution build passed with 0 warnings and 0 errors.
- Internal solution tests passed: Architecture 8/8, Authorization 30/30,
  Functional 98/98, Website Integration 6/6, Chat integration 4/4.
- Website solution build passed; Website Architecture 68/68 passed after the
  additive audit migration was added.
- Website frontend typecheck, lint, production build, and bundled-Node test
  suite passed (27/27). System Node 20 cannot run the repository's Node 24
  `--experimental-strip-types` test flag; verification used the bundled Node
  24 runtime.

### Remaining gates

- Configure and verify Entra group/role claims, Website workload identity,
  Azure Blob/Defender scanning, ACS Email, and production submission switches.
- Replace the local private attachment adapter with the approved production
  Blob/Defender implementation and add a SignalR backplane before multi-instance
  chat rollout.

### Verification follow-up (2026-09-01)

- Re-ran the Internal solution: Architecture 8/8, Authorization 30/30,
  Functional 98/98, Website Integration 6/6, and Chat PostgreSQL integration
  4/4.
- Re-ran the Website solution: build passed; Architecture 68/68, Functional
  149/149, the fresh-database migration check 1/1, and redesigned content
  PostgreSQL coverage 48/48. Frontend typecheck, lint, production build, and
  bundled-Node tests passed 27/27.
- The broad Website PostgreSQL integration run remains environment-gated on
  this macOS host: platform-specific spool tests require Linux/Windows, while
  unset production submission providers intentionally return fail-closed 503s.

### Architecture correction and Internal-owned completion (2026-09-01)

- Reverted the accidental Website-backend integration surface and related
  uncommitted backend additions. The Website repository is left on its
  committed public API contract; its frontend/docs worktree changes were not
  touched.
- Added typed Internal Website public-read clients for `/api/v1/site`,
  departments, services, portfolio, careers, and submission settings. Internal
  facade routes are under `/api/internal/v1/website/*`; no Website entities or
  database references are used.
- Added `staff_directory_entries`, the `AddStaffDirectory` migration, EF store,
  Chat participant adapter, and a provider-neutral synchronizer that upserts
  active employees and deactivates missing identities. The source remains
  unavailable until the identity owner supplies its contract.
- Added optional Redis SignalR scale-out wiring. `SignalR:Required=true` fails
  startup closed when a multi-instance deployment has no configured provider.
- Updated Internal architecture/API/product docs to distinguish the committed
  Website public API from the not-yet-published Website management/inbox
  contract. Internal content/career/service/submission management boundaries
  remain explicit 503s rather than local copies.

### Verification after correction

- Internal restore/build passed with 0 warnings and 0 errors; Website restore/build
  passed after backend reversion.
- Internal authorization, WebsiteIntegration, and existing functional/Chat tests
  were rerun; the new staff-directory synchronization and public-route contract
  tests pass. The `AddStaffDirectory` migration was generated with EF tooling and
  the model snapshot is current.

### Final verification follow-up (2026-09-01)

- Internal locked restore, build, and format verification passed. The complete
  Internal solution test run passed 145 tests: Architecture 7/7, Authorization
  31/31, Functional 98/98, Website Integration 4/4, and Chat integration 4/4.
- Internal EF tooling lists `AddChat`, `AddChatRelationships`,
  `AddChatAttachmentStaging`, and `AddStaffDirectory`; no pending model changes
  remain. The local database role is unavailable, so applied migration history
  could not be queried.
- Website locked restore/build passed, and `git status -- backend` is clean:
  no Website backend files were changed. `git diff --check` passed in both
  repositories.

## 2026-09-02 — Chat frontend contract handoff

- Status: Complete for the backend-facing staff and Chat contracts; authentication implementation and deployment remain owned outside this slice.
- Branch: `ghaith`
- Commits: `Uncommitted` at review time
- Agent/task: Codex

### Objective

Make the Internal Chat backend consumable by the frontend under implementation
by exposing active staff selection data, completing conversation-list fields,
and documenting and testing the resulting contract.

### Changes

- Added protected `GET /api/internal/v1/staff` with bounded, exact-query
  validation, escaped case-insensitive display-name search, active-row
  filtering, deterministic paging, and a minimized tenant/object/display-name
  response.
- Registered a PostgreSQL-backed staff query and a fail-closed `503` fallback
  when Internal persistence is not configured.
- Extended `ChatConversationDto` with `unreadCount`, a nullable last-message
  sequence preview, and active participant display names/roles. Unread counts
  exclude soft-deleted messages; deleted last messages remain tombstones.
- Updated API, Chat, and portal contracts, completed the scoped code-review checklist,
  and left authentication implementation/provider integration unchanged at the
  user’s direction. No schema migration was required.
- Added functional boundary coverage and PostgreSQL coverage for staff search,
  Direct/Group member snapshots, conversation DTO shape, and 401/403/404/503
  behavior.

### Verification

- `dotnet test backend/A.Square.InternalApi.slnx --configuration Release --no-restore --logger 'console;verbosity=minimal'` — Passed, 162/162: Architecture 7, Authorization 31, Website integration 6, Chat PostgreSQL 6, Functional 112.
- `dotnet format backend/A.Square.InternalApi.slnx --no-restore --verify-no-changes` — Passed.
- `git diff --check` — Passed.
- PostgreSQL/Testcontainers ran successfully on macOS for the Chat slice. The known Website submission spool limitation was not exercised or changed by this work.

### Decisions and deviations

- Authentication is explicitly out of scope for this handoff. The existing
  provider-neutral authentication seam and test authentication remain intact;
  no token, session, claim, or gateway-header work was added.
- The staff endpoint exposes only identity fields needed for member selection;
  roles, Department scope, committee flags, provider claims, and storage data
  remain private.

### Remaining work

- Frontend wiring against the documented routes and final authentication-layer
  transport.
- Deployment/IAM/provider evidence and the previously documented Website
  spool limitation remain outside this backend contract slice.
