# Internal Database Migration Strategy

Decision record `decisions/D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md` governs this strategy.

- `InternalSystemDbContext` is the only production EF Core `DbContext` for internal modules.
- `A.Square.InternalSystem.Persistence` is the only migrations assembly and owns the single model snapshot.
- Internal business objects use the `internal` schema; EF history is `internal.__ef_migrations_history`.
- Migrations are generated and conflict-resolved by the designated migration maintainer in one serialized sequence.
- Feature owners supply EF mappings from a configuration-only module project through `IInternalModelConfigurationContributor`. That project may reference only the small `A.Square.InternalSystem.Persistence.Abstractions` EF contract and its owning Domain project; it must not reference the writable central persistence assembly.
- The central persistence assembly explicitly references and registers every approved contributor, applies them in deterministic type-name order, and remains the only context, migrations assembly and model snapshot. Feature modules do not create competing contexts or histories.
- `InitialInternalFoundation` contains only the 11 shared foundation tables and deterministic non-personal reference rows.
- The logical Calendar-owned `Project` date range, its Department/CompanyWide scope and future PostgreSQL `date` fields do not alter `InitialInternalFoundation`; no `projects` table is authorized, and the complete Calendar physical model remains gated until later ratification.
- Migrations are tested against disposable PostgreSQL containers. This package does not apply them to developer, shared, staging or production databases.
- Repository-local generated EF migration-inspection SQL must be written under `artifacts/migration-scripts/`; operating-system temporary directories may also be used. Temporary output must be removed after inspection when practical. Deliberate SQL source intended for version control must be stored outside the ignored artifacts directory, and arbitrary `*.sql` files are not globally ignored.
- Public website databases, contexts, tables and migrations are never included. Public-facing integrations remain gated by `PUBLIC_SITE_RECONCILIATION.md`.

Before any later internal migration is generated, its physical model, constraints/indexes, sole table owners, ordering and integration contracts must be reviewed. Published migration history must not be rewritten.

The pending-model check is:

```powershell
dotnet ef migrations has-pending-model-changes --project src/Infrastructure/A.Square.InternalSystem.Persistence/A.Square.InternalSystem.Persistence.csproj --no-build --configuration Release
```
