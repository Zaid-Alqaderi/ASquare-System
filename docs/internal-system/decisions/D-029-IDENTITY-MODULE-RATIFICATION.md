# D-029 — Identity Module (Retroactive Ratification)

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Identity
- Related: [D-028](D-028-IDENTITY-VS-ORGANIZATION.md), [D-033](D-033-MIGRATION-HISTORY-REGENERATION.md), [D-035](D-035-REQUEST-IDENTITY-ADAPTER.md), [D-037](D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md)
- Decision label in the Phase 0 brief: **D2 (Identity)**

## Context

Identity was built on a feature branch and merged without a physical-model decision. It owns 18 tables created by migrations 4, 5, 8, 9 and 10 (`20260909180000_AddIdentityModule`, `20260909190000_AddIdentityWorkers`, `20260911180000_AddMfaEnrollmentTokens`, `20260911200000_AddWorkerSecretRotation`, `20260913123411_AddMachineClientScopes`), none of them ratified. D-028 fixes its scope and removes its employee, role and permission tables.

## Decision

Identity is ratified **as scoped in D-028**: credentials, password hashing (PBKDF2), sessions and refresh tokens, MFA enrollment (TOTP), activation and password-reset tokens, workers, machine clients and scopes. It owns nothing about employment.

Ratified physical model: the **13 tables that remain after D-028** (below). The five tables D-028 drops (`identity_employees`, `identity_roles`, `identity_employee_roles`, `identity_permissions`, `identity_role_permissions`) are **not** ratified and disappear before launch. Every `employee_id` foreign key targets `employees.id`; the columns that today live only on `identity_employees` and are still needed (`authentication_version`, `failed_login_count`, `lockout_level`, `lockout_until`, `last_login_at`, `mfa_enabled`) become credential-level security state in Identity. Names below are the branch's current names; the regeneration in D-033 applies snake_case to the constraints that have EF default names.

Migrations covered (branch-only, none on `origin/main`): `20260909180000_AddIdentityModule`, `20260909190000_AddIdentityWorkers`, `20260911180000_AddMfaEnrollmentTokens`, `20260911200000_AddWorkerSecretRotation`, `20260913123411_AddMachineClientScopes`. This record ratifies the **design**, not those files: they are deleted and regenerated as one Identity migration (D-033). Row versions: Identity tables carry none; concurrency is by `authentication_version`.

Other ratified behavior: Identity writes audit events through `ISharedAuditEventWriter`; worker authentication uses the current rotated secrets (mTLS deferred); WebAuthn is deferred, not rejected.

### Physical model (retained tables, from the model snapshot at `4eeb5e6`)

#### `identity_employee_activations`
- Columns: `id` uuid, `consumed_at` timestamptz?, `created_at` timestamptz, `employee_id` uuid, `expires_at` timestamptz, `token_hash` varchar(128)
- PK: `pk_identity_employee_activations`
- Indexes: `ix_identity_employee_activations_employee_id` (EmployeeId); `ux_identity_employee_activations_active_token_hash` (TokenHash) UNIQUE WHERE consumed_at IS NULL
- FKs: `fk_identity_employee_activations_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict

#### `identity_employee_credentials`
- Columns: `id` uuid, `created_at` timestamptz, `employee_id` uuid, `password_hash` varchar(500), `revoked_at` timestamptz?, `updated_at` timestamptz
- PK: `pk_identity_employee_credentials`
- Indexes: `ux_identity_employee_credentials_active_employee` (EmployeeId) UNIQUE WHERE revoked_at IS NULL
- Checks: `ck_identity_employee_credentials_hash`
- FKs: `fk_identity_employee_credentials_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict

#### `identity_employee_sessions`
- Columns: `id` uuid, `bound_authentication_version` bigint, `created_at` timestamptz, `employee_id` uuid, `expires_at` timestamptz, `last_activity_at` timestamptz, `refresh_hash` varchar(128), `replaced_by_session_id` uuid?, `revoked_at` timestamptz?
- PK: `pk_identity_employee_sessions`
- Indexes: `ux_identity_employee_sessions_active_refresh_hash` (RefreshHash) UNIQUE WHERE revoked_at IS NULL; `ix_identity_employee_sessions_replaced_by_session_id` (ReplacedBySessionId); `ix_identity_employee_sessions_employee_revoked_at` (EmployeeId,RevokedAt)
- Checks: `ck_identity_employee_sessions_period`
- FKs: `fk_identity_employee_sessions_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict; `fk_identity_employee_sessions_replaced_by_session` (ReplacedBySessionId) → `identity_employee_sessions` ON DELETE Restrict

#### `identity_machine_client_credentials`
- Columns: `id` uuid, `created_at` timestamptz, `machine_client_id` uuid, `revoked_at` timestamptz?, `secret_hash` varchar(500)
- PK: `pk_identity_machine_client_credentials`
- Indexes: `ix_identity_machine_client_credentials_machine_client_id` (MachineClientId)
- FKs: `fk_identity_machine_client_credentials_client` (MachineClientId) → `identity_machine_clients` ON DELETE Restrict

#### `identity_machine_client_scopes`
- Columns: `id` uuid, `granted_at` timestamptz, `machine_client_id` uuid, `scope` varchar(200)
- PK: `pk_identity_machine_client_scopes`
- Indexes: `ux_identity_machine_client_scopes_client_scope` (MachineClientId,Scope) UNIQUE
- Checks: `ck_identity_machine_client_scopes_scope`
- FKs: `fk_identity_machine_client_scopes_client` (MachineClientId) → `identity_machine_clients` ON DELETE Restrict

#### `identity_machine_clients`
- Columns: `id` uuid, `client_id` varchar(100), `created_at` timestamptz, `disabled_at` timestamptz?, `name` varchar(200), `status` varchar(32), `updated_at` timestamptz
- PK: `pk_identity_machine_clients`
- Indexes: `ux_identity_machine_clients_client_id` (ClientId) UNIQUE
- Checks: `ck_identity_machine_clients_status`

#### `identity_mfa_challenges`
- Columns: `id` uuid, `completed_at` timestamptz?, `created_at` timestamptz, `employee_id` uuid, `enrollment_id` uuid?, `expires_at` timestamptz, `failed_attempt_count` integer, `purpose` varchar(32)
- PK: `pk_identity_mfa_challenges`
- Indexes: `ix_identity_mfa_challenges_enrollment_id` (EnrollmentId); `ix_identity_mfa_challenges_employee_completion` (EmployeeId,CompletedAt,ExpiresAt)
- FKs: `fk_identity_mfa_challenges_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict; `fk_identity_mfa_challenges_enrollment` (EnrollmentId) → `identity_mfa_enrollments` ON DELETE Restrict

#### `identity_mfa_enrollment_tokens`
- Columns: `id` uuid, `consumed_at` timestamptz?, `created_at` timestamptz, `employee_id` uuid, `expires_at` timestamptz, `token_hash` varchar(128)
- PK: `pk_identity_mfa_enrollment_tokens`
- Indexes: `ix_identity_mfa_enrollment_tokens_employee_id` (EmployeeId); `ux_identity_mfa_enrollment_tokens_active_token_hash` (TokenHash) UNIQUE WHERE consumed_at IS NULL
- FKs: `fk_identity_mfa_enrollment_tokens_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict

#### `identity_mfa_enrollments`
- Columns: `id` uuid, `confirmed_at` timestamptz?, `created_at` timestamptz, `employee_id` uuid, `expires_at` timestamptz, `method_type` varchar(32), `protected_secret` varchar(500)
- PK: `pk_identity_mfa_enrollments`
- Indexes: `ix_identity_mfa_enrollments_employee_confirmed_at` (EmployeeId,ConfirmedAt)
- FKs: `fk_identity_mfa_enrollments_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict

#### `identity_mfa_methods`
- Columns: `id` uuid, `created_at` timestamptz, `disabled_at` timestamptz?, `employee_id` uuid, `is_verified` boolean, `method_type` varchar(32), `protected_secret` varchar(500), `verified_at` timestamptz?
- PK: `pk_identity_mfa_methods`
- Indexes: `ux_identity_mfa_methods_active_employee` (EmployeeId) UNIQUE WHERE is_verified = TRUE AND disabled_at IS NULL
- FKs: `fk_identity_mfa_methods_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict

#### `identity_password_reset_tokens`
- Columns: `id` uuid, `consumed_at` timestamptz?, `created_at` timestamptz, `employee_id` uuid, `expires_at` timestamptz, `token_hash` varchar(128)
- PK: `pk_identity_password_reset_tokens`
- Indexes: `ix_identity_password_reset_tokens_employee_id` (EmployeeId); `ux_identity_password_reset_tokens_active_token_hash` (TokenHash) UNIQUE WHERE consumed_at IS NULL
- FKs: `fk_identity_password_reset_tokens_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict

#### `identity_recovery_codes`
- Columns: `id` uuid, `code_hash` varchar(128), `created_at` timestamptz, `employee_id` uuid, `used_at` timestamptz?
- PK: `pk_identity_recovery_codes`
- Indexes: `ux_identity_recovery_codes_employee_code_hash` (EmployeeId,CodeHash) UNIQUE
- FKs: `fk_identity_recovery_codes_employee` (EmployeeId) → `employees` (re-pointed from `identity_employees`, D-028) ON DELETE Restrict

#### `identity_workers`
- Columns: `id` uuid, `created_at` timestamptz, `disabled_at` timestamptz?, `name` varchar(100), `previous_secret_expires_at` timestamptz?, `previous_secret_hash` varchar(64)?, `secret_hash` varchar(64), `status` varchar(32), `updated_at` timestamptz
- PK: `pk_identity_workers`
- Indexes: `ux_identity_workers_name` (Name) UNIQUE; `ux_identity_workers_secret_hash` (SecretHash) UNIQUE
- Checks: `ck_identity_workers_name`, `ck_identity_workers_previous_secret`, `ck_identity_workers_previous_secret_hash`, `ck_identity_workers_secret_hash`, `ck_identity_workers_status`

## Consequences

- Identity depends on Organization (`employees.id`); Organization never depends on Identity.
- The dev-only seeders (`IdentityEmployeeSeeder`, `IdentityDevelopmentAdminSeeder`, Host `DevelopmentSeeding`) must stop writing Organization tables and go through Organization's application services.
- The JWT `sub` is `employees.id` (D-035). The `identity_access` JWT is issued by `session/establish`; refresh follows D-037.
- The ArchitectureTests secrets exemption is narrowed to Identity's credential-hashing namespace.

## Implementing phase

**Pre-launch.** Schema and code changes precede regeneration of the migrations.

## Docs amended

`docs/internal-system/MODULE_OWNERSHIP.md`, `docs/internal-system/AUTHENTICATION_HANDOFF_CONTRACT.md`, `docs/internal-system/README.md`.

## Addendum (2026-09-25) — `identity_mfa_pending_proof_tokens`

- Status: **Accepted / owner-ratified**
- Related: [D-037](D-037-SESSION-CSRF-ORIGINS-AND-EDGE.md); design in `docs/security/mfa-pending-proof.md`

The `mfa-login` pending proof is no longer a signed RS256 token that the MFA Worker verifies on its own. It is an opaque 32-byte random value, and every check is a live call to .NET. Identity stores only the SHA-256 hash of the value, with its employee, expiry and consumed time. This adds a fourteenth Identity table to the thirteen ratified above.

The owner approved this table as described in the Block 5 report and requested no changes. This addendum satisfies the [`AGENTS.md`](../../../AGENTS.md) §4 gate for this table and its migration `AddMfaPendingProofTokens`, and it is recorded before that migration is applied. The migration is additive; earlier migrations are untouched.

- Write owner: **Identity** (one write owner, per `AGENTS.md` §5). No other module writes the table.
- `DbContext` and migration ownership: unchanged (single `InternalSystemDbContext`, central migrations assembly, D-007).
- Migration ordering: the migration follows every existing migration. It depends only on `employees`, which Organization already owns, and on no other new table.
- Public-site overlap: none. The table holds internal employee credentials state only.
- Authentication identity-handoff contract: unchanged. The proof is still handed from the credential step to the MFA step, and only its form differs.

#### `identity_mfa_pending_proof_tokens`
- Columns: `id` uuid, `employee_id` uuid, `token_hash` varchar(128), `created_at` timestamptz, `expires_at` timestamptz, `consumed_at` timestamptz?
- PK: `pk_identity_mfa_pending_proof_tokens`
- Indexes: `ux_identity_mfa_pending_proof_tokens_token_hash` (TokenHash) UNIQUE; `ix_identity_mfa_pending_proof_tokens_employee_consumed_at` (EmployeeId,ConsumedAt)
- FKs: `fk_identity_mfa_pending_proof_tokens_employee` (EmployeeId) → `employees` ON DELETE Restrict

Behavior covered by this ratification: a proof is single use. `complete` consumes it atomically, and only after the OTP or recovery code is correct. A new login retires the employee's older outstanding proofs. Rows are marked consumed and never hard-deleted, in line with `AGENTS.md` §5.

**Not decided here.** Cleanup of consumed and expired rows has no decision yet. `AGENTS.md` §5 prohibits hard-deleting histories, so a retention rule needs its own decision before any purge is built. Until then the rows accumulate.

Docs amended: `docs/security/mfa-pending-proof.md` §10 (status changed from "awaiting ratification" to ratified).
