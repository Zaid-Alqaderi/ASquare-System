# Development request identity

Host-local, removable adapter for authenticated API calls while Cloudflare / production authentication is unfinished.

## Enable locally

1. Run the Host with `ASPNETCORE_ENVIRONMENT=Development`.
2. Set `DevelopmentIdentity__Enabled=true` (default is `false`).
3. Optionally override `DevelopmentIdentity__EmployeeNumberHeaderName` (default `X-Development-Employee-Number`).
4. Call APIs from loopback with exactly one header value: an **active** employee number from PostgreSQL.

Example (credentials via your ignored local env / connection string; do not commit them):

```text
set ASPNETCORE_ENVIRONMENT=Development
set DevelopmentIdentity__Enabled=true
set ConnectionStrings__InternalDatabase=Host=localhost;Port=5433;Database=a_square_internal_acceptance_test;Username=...;Password=...
dotnet run --project src/A.Square.InternalSystem.Host
```

```http
GET /api/v1/profiles/me
X-Development-Employee-Number: <active-employee-number>
```

## Rules

- Only active employee numbers are accepted.
- Missing, duplicate, empty, malformed, unknown, inactive, or non-loopback requests all fail as unauthenticated without distinguishing which condition failed.
- Roles, department membership, committee membership, and employment status come only from PostgreSQL. Header values never grant permissions.
- No `employee_identity_links` rows are created or required.
- Enabling the adapter outside Development fails Host startup.
- When disabled, development headers have no effect; production DI keeps `UnauthenticatedExternalRequestIdentityAccessor`.

## Removal / replacement

When the authentication contributor ships the real `IExternalRequestIdentityAccessor` adapter:

1. Delete the `DevelopmentIdentity/` directory.
2. Remove `AddDevelopmentRequestIdentity(...)` from `Program.cs`.
3. Remove `DevelopmentIdentity` examples from `appsettings.Example.json` and Development runbooks.
4. Register the production accessor instead of (or after removing) `UnauthenticatedExternalRequestIdentityAccessor`.

## Acceptance database

Use a dedicated database such as `a_square_internal_acceptance_test` on the Development PostgreSQL instance (`localhost:5433`). Keep `a_square_internal_bootstrap_test` untouched. Migrate with Bootstrap.Cli, import the gitignored real workforce manifest (not the fake sample seeder), then point the Host connection string at the acceptance database with Development identity enabled.
