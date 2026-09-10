# 10 — Profiles

**Status:** Implemented (backend V1)

> Coordination only. Employment source-of-truth and self-service boundaries are normative and cannot be changed here.

## Purpose

Coordinate the active-employee directory and narrowly scoped self-service profile editing.

## V1 included scope (design ratified; implementation-complete)

Per [D-008](../../docs/internal-system/decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) (**Accepted / owner-ratified**):

- Active directory display of directory fields plus authoritative employment fields (name, email, title, department). Photograph and skills remain approved product requirements deferred from V1.
- V1 self-service fields: **professional biography** and **work phone** only.
- CEO editing authority for Profiles-owned fields and profile lifecycle tied to the employee record.
- Shared Audit contract for successful self/CEO edits and denied non-CEO cross-edit attempts.
- `/api/v1/profiles` routes and the PATCH truth table below.

Do **not** implement photograph or skills in Profiles V1 (or in follow-on work until D-008 deferral is explicitly lifted).

## Implementation evidence (backend V1)

| Item | Evidence |
|---|---|
| Migrations (order) | `20260903050237_InitialInternalFoundation` → `20260908212048_AddSharedAuditFoundation` → `20260908212823_AddEmployeeProfiles` |
| Inventory | **3** migrations, **3** migration designers, **1** model snapshot, **1** production `DbContext`, **1** central migration stream |
| Endpoints | Under `/api/v1/profiles` (`GET` list/`me`/`{employeeId}`; `PATCH` `me` and `{employeeId}`) |
| V1 fields | Biography + work phone only; photo/skills deferred by D-008 |
| Unit tests | 42 |
| Architecture tests | 10 |
| Functional tests | 17 |
| PostgreSQL integration tests | 44 (3 consecutive PG runs passed) |
| Release build | 0 warnings |
| EF | No pending model changes |
| Format | Whitespace format verify OK |
| Atomic update+audit failure | Disposable `BEFORE INSERT` trigger on `shared_audit_events` forces DB failure; profile mutation rolls back |

Shared Audit (`shared_audit_events`) and Profiles V1 (`employee_profiles`) are **owner-ratified (design)** and **implementation-complete** (migrations generated and applied in disposable PostgreSQL validation). Calendar backend is **implemented**; Meeting Details remains **not started**. Commit only after owner approval.

## Approved product requirements deferred by D-008

- Profile photograph (depends on private File-storage foundation for later restoration).
- Normalized skills (`employee_profile_skills`).
- Restoration uses later additive migrations without rewriting Profiles V1 migration history.

## Excluded scope and boundaries

- Employees cannot self-edit name, work email, job title, department, roles, status, hiring or promotion data.
- Profiles never owns or duplicates authoritative employment fields.
- Employment Portal never writes `employee_profiles` directly; provisioning uses a Profiles-owned same-transaction contract.
- A profile cannot exist without an employee and is not independently hard-deleted.
- No `updated_by_employee_id` on `employee_profiles`.
- No Profiles audit-read endpoint in V1.

## Authorization summary

All active employees may view the active directory. An employee edits only the permitted Profiles-owned fields on that employee's own profile. CEO may edit any active employee's Profiles-owned fields; authoritative employment changes still occur through the CEO-only Employment Portal. Non-CEO cross-edit returns 403 before target loading and records a Denied Shared Audit event with an opaque supplied UUID.

## Ratified PATCH truth table (design ratified; implemented)

Property categories:

- Editable: `professionalBiography`, `workPhone`
- Required concurrency (not editable): `rowVersion`
- Unknown/forbidden: every other JSON member (strict allowlist)

**Syntactically valid `rowVersion`:** present, non-null, well-formed UUID, not the empty UUID. Matching the current stored token is **not** request-shape validation; a well-formed nonempty but stale token is **409**, never malformed/invalid syntax (**400**).

Locked processing order: authenticate and resolve active employee → endpoint authorization → non-CEO cross-edit **403** before target load → request-shape / `rowVersion` syntax (**400**) → load active target (**404** if missing/inactive) → concurrency compare (**409** if stale) → normalize (unchanged → **200** no-op) → otherwise atomic mutation + audit.

| Rule | Behavior |
|---|---|
| Syntactically valid PATCH body | Requires a **syntactically valid** `rowVersion` **and** at least one editable property |
| `{ "rowVersion": "..." }` only | **400** |
| `{}` or neither editable field | **400** |
| Missing/null/malformed/empty UUID `rowVersion` | **400** (syntax) |
| Unknown member | **400** (never ignored) |
| Exact duplicate JSON property name (ordinal) | **400** (never last-value-wins) |
| Employment-owned / directory properties (`employeeId`, `employeeNumber`, `displayName`, `workEmail`, `department`, `departmentId`, `jobTitle`, `employmentStatus`, `roles`, identity information, …) | **400** (rejected, never ignored) |
| Missing or inactive target | **404** |
| Syntactically valid but stale `rowVersion` | **409** (not 400) |
| Editable property present with JSON `null` | Clears that field |
| Editable property omitted | Remains unchanged |
| Editable property present; normalized value equals stored | **200** no-op: unchanged `rowVersion`; **no** mutation; **no** audit event |

Status distinctions: syntactic request validity → **400**; target availability → **404**; current-token mismatch → **409**.

## Data and integration boundaries

Profiles owns `employee_profiles` (V1: bio/phone). Logical skills and photograph remain Profiles-owned approved requirements deferred from V1 by D-008 (Accepted / owner-ratified). Current job title comes exclusively from the one active `employee_job_assignments` row; department, status, name, email and roles remain with their authoritative owners. Shared Audit/Integration owns `shared_audit_events`; Profiles appends only through the audit application contract and must not write Employment-owned audit/history tables.

## Implementation locations

- Profiles production module under `src/Modules/`.
- Shared Audit foundation before Profiles migration (completed).
- Authorization, projection and PostgreSQL tests under `tests/`.
- Frontend production UI, when implemented, belongs under `frontend/src/features/`.

## Dependencies and unresolved gates

- Employee, job-assignment, department, role and authorization read contracts (satisfied for backend V1).
- Shared Audit + Profiles V1 backend implemented; migrations generated and validated on disposable PostgreSQL.
- File-object contract only when photographs are restored after the D-008 deferral.
- Calendar backend is **implemented**; Meeting Details remains **not started**.
- Commit only after owner approval.

## Completion evidence recorded

- Active-directory, own-field allowlist, other-user denial (auth before load) and CEO override tests.
- Job-title source-of-truth, inactive-profile hiding, concurrency, Unicode/phone parity and database tests.
- Shared Audit Succeeded/Denied atomicity tests; migration inventory: **3** migrations, **3** migration designers, **1** model snapshot, **1** production `DbContext`, **1** central migration stream.
- Profile smoke / functional coverage and independent review remain owner gates before commit/merge.

## Normative references

- [Requirements baseline](../../docs/internal-system/REQUIREMENTS_BASELINE.md) §8
- [RBAC policy](../../docs/internal-system/RBAC_POLICY.md)
- [Canonical data model](../../docs/internal-system/CANONICAL_DATA_MODEL.md)
- [Physical data model](../../docs/internal-system/PHYSICAL_DATA_MODEL.md) (Shared Audit + Profiles V1 owner-ratified and implemented)
- [Database constraints and indexes](../../docs/internal-system/DATABASE_CONSTRAINTS_AND_INDEXES.md)
- [Module ownership](../../docs/internal-system/MODULE_OWNERSHIP.md)
- [Migration strategy](../../docs/internal-system/MIGRATION_STRATEGY.md)
- [Implementation sequence](../../docs/internal-system/IMPLEMENTATION_SEQUENCE.md)
- [D-001 Job-title source of truth](../../docs/internal-system/decisions/D-001-JOB-TITLE-SOURCE-OF-TRUTH.md)
- [D-003 Department membership](../../docs/internal-system/decisions/D-003-DEPARTMENT-MEMBERSHIP-HISTORY.md)
- [D-008 Profiles V1 photograph and skills deferral](../../docs/internal-system/decisions/D-008-PROFILES-V1-PHOTO-AND-SKILLS-DEFERRAL.md) (Accepted / owner-ratified)
