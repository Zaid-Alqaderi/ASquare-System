# D-011 — Company Bootstrap and Development Database

- Status: **Accepted / owner-ratified**
- Date: 2026-09-14
- Owners: Employment (bootstrap contracts), Shared Foundation (migrations/DbContext), Development operations
- Related: [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-015](D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md), [AUTHENTICATION_HANDOFF_CONTRACT.md](../AUTHENTICATION_HANDOFF_CONTRACT.md), [MIGRATION_STRATEGY.md](../MIGRATION_STRATEGY.md), [MODULE_OWNERSHIP.md](../MODULE_OWNERSHIP.md)

## Status and authority

This record is **Accepted / owner-ratified**. Decisions **D-011-A through D-011-P** govern Company Bootstrap V1, the persistent Development PostgreSQL environment, Development-only migrate/backup/restore/reset, and Development sample seeding. Conflicting older wording that forbids applying migrations to any developer database is superseded for the narrow Development exception in D-011-K only.

This does **not** implement the Employment Portal feature, production bootstrap/import procedures, or Development authentication bypass.

---

## D-011-A — Tooling surface

Company Bootstrap V1, Development migrate/backup/restore/reset, and Development sample seeding run only through `Bootstrap.Cli`. Production Host gains no operator endpoints for these operations. Architecture tests allow `Bootstrap.Cli` (with Host) as a central Persistence composition root and forbid any broader Persistence fan-out.

## D-011-B — Employment contracts without Portal delivery

Authoritative workforce creation uses Employment-owned Application contracts with Persistence implementations under `src/Modules/Employment`. This does not implement or claim Employment Portal feature completion. Employment Portal HTTP/API is governed separately by [D-015](D-015-EMPLOYMENT-PORTAL-PHYSICAL-AND-BEHAVIOR.md) (**Accepted / owner-ratified**; backend **implemented**; automated validation complete; manual acceptance pending). Do **not** rename or merge the Bootstrap Employment project into `EmploymentPortal`. Bootstrap.Cli remains the non-HTTP surface for D-011 workflows.

## D-011-C — First-employee bootstrap exception

The initial CEO employee may set `created_by_employee_id = NULL` only under this reviewed bootstrap condition. After that row exists in the same transaction, the CEO employee id is the required actor for assignments, status history, role/org-group membership, and employment change-set metadata. No system-actor employee is invented.

## D-011-D — Workforce atomicity

Complete authoritative workforce bootstrap (all employees + empty profiles + employment history) runs in **one** database transaction. Failure rolls back with no partial first employee or employment history.

## D-011-E — Locking

After opening the workforce transaction, acquire `pg_try_advisory_xact_lock` with a fixed key derived from the constant `a_square_company_workforce_bootstrap_v1`. Revalidate bootstrap state after lock. Never use session advisory locks. Concurrent attempts yield one success and one deterministic already-applied/conflict/lock-busy result; never duplicate history.

## D-011-F — Exact-match idempotency

Rerunning an identical validated manifest succeeds with zero new authoritative rows, zero new employment history, zero new Shared Audit from the workforce path, and unchanged optimistic tokens. Any drift/conflict fails closed (no silent update/delete/rename/reassign/reconcile).

## D-011-G — Modes

Distinguish `validate-only` (no writes), `dry-run` (workforce ops inside a rolled-back transaction only), and `apply`. Dry-run must not invoke identity linking or profile enrichment phases.

## D-011-H — Profiles in bootstrap

Company Bootstrap V1 provisions required empty `employee_profiles` via `IEmployeeProfileProvisioningService` in the workforce transaction. Biography/work-phone are excluded from the atomic V1 operation and may be filled later only through Profiles mutation contracts (normal Shared Audit).

## D-011-I — Identity linking

Optional; omitted by default; explicit second CLI command/phase. Not represented as one atomic transaction with workforce. Uses only `IEmployeeIdentityLinkRequestService`. Partial completion after workforce success returns a distinct no-secrets result and instructs idempotent identity-phase rerun. Manifests never contain identity-provider secrets.

## D-011-J — Development PostgreSQL

Dedicated Compose service `postgres:17-alpine`, default bind `localhost:5433`, database `a_square_internal_dev`, named volume, healthcheck, committed `.env.example`, ignored real `.env`. Optional pgAdmin Compose profile; DBeaver/psql docs required.

## D-011-K — Development migration exception

Explicit Development-only migration execution via documented `dotnet ef` and/or `Bootstrap.Cli migrate` using the central migrations assembly (`A.Square.InternalSystem.Persistence`). Refuse Production / non-Development. No Host startup auto-migrate. Fresh migrate, upgrade from the current five-migration state, and pending-model checks are mandatory quality gates.

This narrows—not replaces—the disposable-container testing rule in [MIGRATION_STRATEGY.md](../MIGRATION_STRATEGY.md).

## D-011-L — Development sample data

Separate from company bootstrap; Calendar/Meeting Details only through public Application contracts with real authorization and Shared Audit; runs only after suitable actors exist; never Production. Because those command contracts generate entity IDs internally, sample idempotency uses a deterministic **`[DEV-SAMPLE]`** marker (and related stable business fields), not production-contract changes to inject reserved sample UUIDs.

## D-011-M — Reset semantics

`bootstrap reset` connects through a maintenance connection (not a session whose current database is the drop target), verifies the exact Development database identity, then **DROP DATABASE / CREATE DATABASE** for that database only. Document `docker compose ... down -v` as the operator alternative that wipes the full named volume. No surgical hard-delete of Calendar, Meeting Details, employment history, or Shared Audit rows. Reset refuses Production, prints exact target identity, requires confirmation, and supports a non-interactive explicit confirmation flag.

## D-011-N — Production boundary

Company Bootstrap V1, DevelopmentDataSeeder, reset, and Development migration refuse Production. This V1 tool is for local Development and controlled non-production preparation only. Production bootstrap/import is a **separate future operational decision** (backup, deployment, identity, audit, approval) and is out of scope.

## D-011-O — Manifest custody

Explicit stable UUIDs for employees and for bootstrap-owned assignment/membership/history rows, placed **directly on those manifest objects** (no parallel ID arrays). Commit only a clearly fake example manifest. Ignore real local manifests/secrets via `.gitignore`. Never invent real A Square employee PII.

## D-011-P — Security

Passwords/connection strings via env or ignored local config; redact credentials and sensitive subjects from logs; explicit target DB identity check before destructive reset/restore; no Host development-auth bypass and no trust of arbitrary headers. Development authentication remains a separate future task.
