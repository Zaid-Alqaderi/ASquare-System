# Backend development setup (Phase 3, Task 2)

The .NET side of the local auth stack. Companion to [AUTH_ECOSYSTEM_MAP.md](AUTH_ECOSYSTEM_MAP.md) (gaps F1–F6 there).

## What the Host now provides in Development with no secrets supplied

| Need | Development source | Override |
|---|---|---|
| RSA pair signing the access token and the activation / password-reset / MFA-enrollment proofs | Generated once on first start into `<repo>/keys/mfa-pending-proof-{private,public}.pem` (2048-bit, private file `0600`), reused on every later start. Never overwrites an existing file. | `MFA_PENDING_PRIVATE_KEY` (PEM) or your own files in `keys/` |
| Data Protection key ring (protects stored TOTP secrets) | `<repo>/keys/data-protection/`, **pinned**: independent of the working directory. In Development the ring's application discriminator is also fixed (`A.Square.InternalSystem.Host`); ASP.NET otherwise derives it from the content-root path, which made the same ring unreadable from another launch directory. | `Identity__KeysDirectory` |
| Machine-client hashing pepper | `MachineClientSecretPepper.DevelopmentDefault` (already existed) | `MACHINE_CLIENT_SECRET_PEPPER` |
| Resend `ApiKey` / `FromEmail` / `FromName` / `DevelopmentRecipient` | Repo-root `.env` (`Resend__*`; copy from `.env.example`). Required at startup. Real e-mail (activation, password reset) needs a real `Resend__ApiKey`. | `Resend__*` env |
| Worker rows (`identity-worker`, `mfa-worker`, `machine-identity-worker`) | Seeded at startup from `WORKER_NAME` + `WORKER_SECRET_KEY` in each `infrastructure/cloudflare/zero-trust-environment/*/worker/.dev.vars`. Repository is now located by its solution file, so this no longer depends on the content root. | edit `.dev.vars`, restart the Host |
| Admin login | `IdentityDevelopmentAdminSeeder`: `admin@a-square.org` / `AdminPass1234!`, TOTP secret `JBSWY3DPEHPK3PXP`. The seeder now also **repairs** the stored TOTP secret if this Host's key ring cannot read it. | n/a |

Optional synthetic role fixtures are disabled by default. In Development only, set
`Identity__DevelopmentRoleAccounts__Enabled=true` and provide `Email`, `Password`, and `TotpSecret` under each of
`Identity__DevelopmentRoleAccounts__Employee`, `HeadOfDepartment`, `Administration`, and `CEO`. Fixture emails must
use the `a-square.org` domain. The Head fixture receives Employee + HeadOfDepartment roles and a Marketing
department scope. The permission catalog is available, but no grants are created. Set
`Identity__DevelopmentRoleAccounts__Resync=true` only when intentionally rotating the fixture passwords and TOTP
secrets; otherwise existing credentials are preserved. Keep all values in local process environment variables, never
in committed files.

For complete manual role testing, set `Identity__DevelopmentRoleAccounts__DepartmentMatrixEnabled=true` and provide
`Email`, `Password`, and `TotpSecret` under `Identity__DevelopmentRoleAccounts__DepartmentMatrix__CEO`,
`Administration`, `HeadIT`, `HeadMarketing`, `HeadEvents`, `EmployeeIT`, `EmployeeMarketing`, and `EmployeeEvents`.
Each Head receives `Employee` plus the correctly department-scoped `HeadOfDepartment` role; each employee and Head
receives the matching active department membership. CEO and global Administration have no department. The legacy
four-account fixture above remains independently supported.

Production and every non-Development environment keep the previous behaviour (working-directory key lookup, no generation, content-root discriminator).

Not provided on the .NET side, by design: `WORKER_SECRET_KEY` values. They live in the Worker `.dev.vars` files (Task 3). The Host only consumes them.

## Required startup order

1. Postgres: `docker compose -f docker/development/docker-compose.yml --env-file docker/development/.env up -d`
2. Repo-root `.env` (gitignored): copy `.env.example`, fill the connection string from `docker/development/.env`.
3. Migrate (the CLI reads `DOTNET_ENVIRONMENT`, not `ASPNETCORE_ENVIRONMENT`; connection string from the environment). Do **not** load `.env` with `. ./.env`: the connection string contains unquoted `;`, so the shell ends the command there and the CLI silently falls back to `localhost:5432` with an empty database name. Read it line by line instead, which is safe for `;`, spaces and any other character in a value (bash and zsh):
   ```sh
   while IFS= read -r line || [ -n "$line" ]; do case "$line" in ''|'#'*) ;; *) export "$line" ;; esac; done < .env
   DOTNET_ENVIRONMENT=Development dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- migrate --confirm-dev-migrate
   ```
   The first line of output should read `Migrating database 'a_square_internal_dev' on 'localhost:5433'`. If it names an empty database or port 5432, the variable did not load.
4. Worker `.dev.vars` files exist with a non-blank `WORKER_SECRET_KEY` **before** the Host starts (it seeds from them once, at startup).
5. Host: `ASPNETCORE_ENVIRONMENT=Development dotnet run --project src/A.Square.InternalSystem.Host --urls http://localhost:8080`
6. Workers and frontends after the Host is listening.

Nothing else is order-sensitive any more: key files and the key ring are created on demand in `keys/`, wherever the Host is launched from. **Switching to this build against a database that already holds an admin MFA row** logs one `re-protecting it with the current key ring` warning at first start; that is the seeder repairing the row, not an error.

## Backend-only proof

`scripts/verify-backend-auth.sh [host-url]` plays the two workers with their real bearer secrets and runs: verify-credentials, pending-proof validation, wrong TOTP (rejected, proof kept), correct TOTP computed independently in Python, proof replay (rejected), cross-worker route (403), session establish, `GET /api/v1/me`.
