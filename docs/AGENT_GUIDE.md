# Coding Agent Guide

## Mission

Implement the independent internal-system backend for features 1–5 and 14. Access
website-owned data only through the committed HTTPS API contract in
[WEBSITE_BACKEND_INTEGRATION.md](WEBSITE_BACKEND_INTEGRATION.md); never reference
Website Backend projects or its database.

## Mandatory preflight

Before changing code:

1. Read [SOURCE_BASELINE.md](SOURCE_BASELINE.md), [DECISIONS.md](DECISIONS.md), [D-21 internal product baseline](architecture/decisions/D-21-INTERNAL-PRODUCT-BASELINE.md), [ARCHITECTURE.md](ARCHITECTURE.md), [SECURE_CODING.md](SECURE_CODING.md), [THREAT_MODEL.md](THREAT_MODEL.md), and [RBAC.md](RBAC.md).
2. Read the feature document and relevant sections of [API_CONTRACTS.md](API_CONTRACTS.md), [DATA_MODEL.md](DATA_MODEL.md), [SECURITY_AND_PRIVACY.md](SECURITY_AND_PRIVACY.md), and [TESTING.md](TESTING.md).
3. Inspect the actual Internal source and, when contract behavior is relevant,
   inspect the separate Website repository; never import Website backend source.
4. Check `git status` and preserve unrelated work.
5. Confirm the work package in [IMPLEMENTATION_PLAN.md](IMPLEMENTATION_PLAN.md) has its prerequisites.
6. Identify the applicable abuse cases and required test evidence in [TESTING.md](TESTING.md).
7. Read the latest relevant entry in [WORK_LOG.md](WORK_LOG.md) so completed work, failed attempts, and blockers are not repeated.

## Required skill use

- At the start of each task, inspect the skills available in the current agent session and identify those whose descriptions directly match the work.
- Use every user-named skill and the smallest set of additional matching skills needed to complete the task. Do not invoke unrelated skills merely because they are available.
- Read each selected skill's complete `SKILL.md` before taking task actions, then follow its workflow, referenced instructions, validation steps, and tool preferences.
- Tell the user which skill is being used and why before the skill causes an action or pause.
- Apply task-specific skills at the relevant stage. For example, use security-review guidance for authorization, uploads, sensitive data, or chat security work, and browser-testing guidance when an implemented user flow requires browser verification.
- If a matching skill is unavailable or cannot be read, state that briefly and continue using the repository documentation and established engineering practices.
- User instructions, repository-level `AGENTS.md` files, and this guide remain authoritative when a skill offers optional or conflicting guidance.

## Working rules

- Keep the Internal Backend a modular monolith. Do not create per-feature microservices or a message broker.
- Preserve independent Website and Internal Backend repositories, deployments, code ownership, and databases.
- Do not add employee browser authentication to the Website Backend.
- Authentication implementation belongs to another owner. Consume the documented actor contract; do not invent claim names, tenant IDs, group IDs, or production URLs.
- Authorization remains this backend's responsibility. Every internal endpoint must enforce a named capability and any required Department or conversation scope.
- Each backend's PostgreSQL database is the system of record only for data it owns.
- Reuse internal contracts, Problem Details, health checks, cache headers, and testing conventions without copying Website Backend domain or persistence projects.
- Never edit an existing EF migration. Add an incremental migration.
- Never mutate D-20 immutable content revision or publication-history rows.
- Do not expose Blob URLs, storage keys, credentials, stack traces, applicant email lists, or chat messages in logs.
- Do not weaken submission readiness, quarantine, scan-state, consent, rate-limit, or privacy controls to make a test pass.
- Do not add packages until the existing framework and package inventory have been shown insufficient and [DECISIONS.md](DECISIONS.md) is updated.
- Update these documents when a public contract, schema, permission, workflow, or deployment assumption changes.
- Append an accurate [WORK_LOG.md](WORK_LOG.md) entry before every work-package handoff, including exact verification outcomes and remaining work.
- Complete [CODE_REVIEW_CHECKLIST.md](CODE_REVIEW_CHECKLIST.md) before handoff.

## Required implementation shape

Each business module follows the established four-layer convention where applicable:

```text
Module.Domain
Module.Application -> Domain
Module.Infrastructure -> Application, Domain, Persistence
Module.Api -> Application
```

API projects must not reference Infrastructure. Domain projects must not reference EF Core, ASP.NET Core, another module's Application/Api/Infrastructure project, or the Host.

Approved cross-module relationships must be explicit in [ARCHITECTURE.md](ARCHITECTURE.md) and enforced by architecture tests.

## Definition of done for every work package

- Behavior and security acceptance criteria are implemented.
- Database constraints protect important invariants.
- Unit, architecture, functional, and real-PostgreSQL integration tests are added as appropriate.
- Relevant formatting, restore, build, test, and package-vulnerability checks pass.
- OpenAPI reflects the implemented internal endpoints.
- No accidental public route, package, migration, secret, generated build output, or unrelated change is present.
- Documentation and examples match the final implementation.
- [WORK_LOG.md](WORK_LOG.md) records the delivered scope, commits, migrations, verification evidence, decisions, and next step.
- The work package's unit, architecture, functional, PostgreSQL integration, security-negative, and regression tests pass as applicable.

## Stop conditions

Stop and report instead of guessing when:

- The authentication owner has not supplied a required production claim/policy contract.
- A change would conflict with D-13, D-15, D-19, or D-20. For internal submission roles, follow INT-19 and the current CEO-only baseline; D-18 remains historical upstream provenance unless the Website Backend contract requires a compatible mapping.
- A route or schema change would break the pinned public website contract.
- Production data, credentials, tenant IDs, storage accounts, domains, or role-group object IDs would need to be invented.
- A destructive migration, data rewrite, or public submission enablement is requested without its required approval and recovery plan.
