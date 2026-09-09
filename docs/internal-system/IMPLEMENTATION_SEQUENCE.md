---
title: A Square Internal System Implementation Sequence
version: 1.3
status: active-plan
last_updated: 2026-09-07
---

# 1. Goal

Implement the internal system feature by feature while preserving one shared physical schema, stable module boundaries and reviewable Git history.

# 2. Repository baseline

- Base branch: `main`
- The combined repository places the Next.js frontend under `frontend/`.
- The shared .NET 10 foundation uses the root solution, `src/`, and `tests/` structure.
- The root `features/` directory contains coordination documentation only; the thirteen business features remain `Not started` unless an approved feature update explicitly records otherwise.
- All contributors must synchronize from reviewed `main` before starting a new branch.

# 3. Checkpoints

## Checkpoint 0 — Shared code-and-documentation foundation

Branch: `feat/shared-foundation` (renamed locally from `docs/internal-system-foundation` after baseline validation)

- Add and review this documentation package.
- Record D-007 and the dedicated internal database boundary.
- Establish the .NET 10 solution, single internal context/migration stream, 11 shared foundation tables, authentication contracts, health-only Host, tests and CI.
- Validate `InitialInternalFoundation` only in disposable PostgreSQL containers.
- Merge one reviewed code-and-documentation foundation PR.

No business feature endpoint belongs in this branch.

## Checkpoint 1 — Public reconciliation and public-integration physical model

- Complete `PUBLIC_SITE_RECONCILIATION.md`.
- Ratify table/write ownership.
- Produce the physical ER diagram and data dictionary.
- Approve PostgreSQL constraints and initial indexes.
- Approve `DbContext` and migration ownership/order.
- Record the exact public snapshot commit.

No migration that overlaps or integrates with the public website before approval. D-007 separately authorizes dedicated-internal foundation migrations.

## Checkpoint 2 — Solution and quality scaffold

- Establish the approved ASP.NET Core solution structure.
- Centralize SDK/package versions and warnings policy.
- Add module-boundary enforcement, including the configuration-contributor contract that lets table owners supply mappings without referencing the writable central persistence assembly.
- Add unit, architecture, functional and PostgreSQL integration-test projects.
- Add CI restore/build/test checks.
- Add local development configuration without secrets.

## Checkpoint 3 — Shared Organization/Employment contracts

Owned by the assigned teammate(s):

- Employees and status history
- Job assignments
- Department memberships
- Roles and role assignments
- Organizational groups and memberships
- Identity-link contract
- Authorization context resolver

Profiles and Calendar must not invent temporary competing versions of these tables.

## Checkpoint 4 — Profiles

Suggested branch: `feat/internal-profiles`

Prerequisites:

- Employee, active job-assignment and active department-membership read contracts
- Authorization context
- File-object contract if profile photographs ship in this increment

Deliver in slices:

1. Profile and skill domain model/configuration
2. Active directory read projection
3. Own-profile update endpoint with field allowlist
4. CEO profile update behavior
5. Authorization, concurrency and PostgreSQL tests

## Checkpoint 5 — Calendar

Suggested branch: `feat/internal-calendar`

Deliver in slices:

1. Calendar entry aggregate and type invariants, including Project's exclusive Department/CompanyWide scope and date-only inclusive start/deadline range
2. Internal and external participants
3. Type-specific create/manage policies, including either-scope authority for CEO and active global `Administration` role holders, and own-Department-only Head authority for Project
4. Visibility-safe list, direct lookup and filters
5. Cancellation/archive and concurrency
6. Authorization-leakage and PostgreSQL tests

Recurring series remain excluded.

Project entries remain Calendar-owned logical records, not a separate project-management feature or table. Their two-scope physical mapping, date-only constraints, indexes and authorization queries must be ratified with the rest of the Calendar model before a later migration is generated.

## Checkpoint 6 — Meeting Details

Suggested branch: `feat/internal-meeting-details`

Start only after Calendar contracts are merged.

Deliver in slices:

1. One-to-one eligible parent relationship
2. Summary/additional notes
3. Ordered discussion points and decisions
4. Action items
5. Optional explicit task link contract
6. Parent-inherited authorization and non-disclosure tests

## Checkpoint 7 — Integration and release gates

- Run repository-wide tests.
- Validate migrations against a fresh PostgreSQL instance and an upgrade path.
- Validate cross-module authorization and hidden-resource non-disclosure.
- Review indexes against real queries.
- Review audit, concurrency and archive behavior.
- Obtain Codex and human review before merge.

# 4. Branch workflow

For each approved feature:

1. Fetch and fast-forward local `main`.
2. Create one feature branch from that exact commit.
3. Record starting branch, HEAD and clean status.
4. Implement one reviewable slice at a time.
5. Keep unrelated changes out.
6. Run focused and full validation.
7. Review the diff before commit.
8. Commit only after owner approval.
9. Push and open a focused pull request.
10. Merge only after CI and required reviews pass.

# 5. Coordination rules

- A teammate's unmerged branch is not a stable dependency.
- Shared-contract changes are merged separately before dependent feature branches.
- If two modules require the same table, stop and ratify one owner.
- If a public-site overlap is found, update the reconciliation document before code.
- Meeting Details depends on Calendar and must not duplicate parent visibility logic.
- Profiles depend on Employment and must not duplicate authoritative employee fields.
