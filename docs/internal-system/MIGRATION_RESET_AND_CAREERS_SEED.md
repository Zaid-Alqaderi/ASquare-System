# Migration reset (D-033) and Careers placeholder seed

Written for Phase 1, Track M. `docs/internal-system/phase-0/` is a frozen snapshot, so this note lives beside it
instead of in `phase-0/LAUNCH_SCOPE.md`. Fold it into `LAUNCH_SCOPE.md` in the doc pass.

## What changed

- The 26 branch-only migrations were deleted. `20260903050237_InitialInternalFoundation` (byte-identical to `origin/main`)
  is followed by 15 regenerated migrations, one per module, all with EF-generated timestamps.
- Row versions are `Guid` everywhere, `Infected` is now `Malicious`, and every primary key and foreign key is named.
- Hand-written SQL that EF cannot model (append-only and immutable-history triggers, deferred file/version foreign keys,
  the three website department roots, the employee profile backfill) is carried inside the matching module migration.
- Databases that applied any of the old migrations cannot be upgraded in place. Reset them.

## M7: resetting a development database (announce first)

Announce in the team channel before running this. It destroys all data in the target database.

> Heads-up: the internal-system dev database is being reset to the regenerated migration chain (D-033). Local and
> shared dev data will be lost. Pull `integration/internal-system`, then re-run the reset below. Anyone with data they
> need should export it now.

Use the documented Bootstrap CLI flow (`docker/infrastructure/postgres/README.md`, "Reset"). Either reset only the dev database:

```bash
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- \
  reset --target-database a_square_internal_dev --confirm-reset --i-understand-destructive
```

or wipe the whole volume (`docker compose -f docker/infrastructure/postgres/docker-compose.yml --env-file docker/infrastructure/postgres/.env down -v`,
then `up -d`). Then, in order:

```bash
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- migrate --confirm-dev-migrate
dotnet run --project src/Tools/A.Square.InternalSystem.Bootstrap.Cli -- \
  company-workforce --manifest <company manifest> --apply --confirm-company-bootstrap
psql "postgresql://a_square_dev@localhost:5433/a_square_internal_dev" -v ON_ERROR_STOP=1 \
  -f scripts/seed-careers-placeholder.sql
```

`dev-sample-seed --i-understand-development-only` is optional. Never run the Careers script against Production.

Check: `dotnet ef migrations list` shows 16 migrations, all applied, and
`dotnet ef migrations has-pending-model-changes` reports none.

## M8: Careers placeholder seed

`scripts/seed-careers-placeholder.sql` inserts three placeholder openings, each titled `[Placeholder] ...`.
It is a script, not a migration and not `InsertData`, so production never receives placeholder content.
It inserts by slug with `ON CONFLICT DO NOTHING`, so re-running is safe. Replace or archive the rows through the CMS
before launch. `CareersSeedScriptTests` runs it twice against a fresh database.
