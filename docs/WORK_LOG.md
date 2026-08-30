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
| WP2 | Pending | — | — |
| WP3 | Pending | — | — |
| WP4 | Pending | — | — |
| WP5 | Pending | — | — |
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
