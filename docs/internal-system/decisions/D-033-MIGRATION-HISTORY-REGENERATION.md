# D-033 — Migration History: Regenerate Branch-Only Migrations Before the First Production Migration

- Status: **Accepted / owner-ratified**
- Date: 2026-09-25
- Owner: Shared foundation (migration maintainer)
- Related: [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-016](D-016-PERSISTENCE-PROJECT-LAYOUT.md), [D-028](D-028-IDENTITY-VS-ORGANIZATION.md), [D-034](D-034-WRITE-OWNERSHIP-PER-TABLE.md), [D-038](D-038-PRODUCTION-DEPLOYMENT-BOOTSTRAP-AND-MIGRATIONS.md); evidence in `phase-0/MIGRATION_INVENTORY.md`
- Decision label in the Phase 0 brief: **D3**

## Context

At `4eeb5e6` the branch has 27 migrations; only `20260903050237_InitialInternalFoundation` is on `origin/main`, so 26 exist only here. Of the 27, 9 are ratified by a physical-model decision (D-007 … D-015) and 18 are not. The set has these defects (all measured, see the inventory):

- six hand-set timestamps (`…180000`, `…190000`, `…200000`, `…120000`, `…000000`);
- two or three merged lineages: each `.Designer.cs` embeds the model of the lineage it was generated on, and the designer chain jumps at nine migrations;
- one migration edited in behaviour after its first commit (`AddFilesRepository`, `95b5b45`) and eight edited in bytes only;
- 54 primary keys and 37 foreign keys with EF default (mixed-case) names, and six migrations that emit `PK_`/`FK_`/`IX_` names;
- mixed row-version types (10 tables `Guid`, 13 tables `long`);
- a phantom `StoredFileObjectEntity` in two designers.

No non-local database has any migration applied, and only local development databases exist. After go-live none of this can be fixed by regeneration.

## Decision

| Question | Decision |
|---|---|
| Migrations already on `origin/main` | Stay untouched and byte-identical, forever. (`InitialInternalFoundation` and its designer; the model snapshot necessarily changes with every later migration.) |
| Migrations that exist only on this branch | **Deleted and regenerated** after the pre-launch consolidation (D-028, the D-034 file pipeline, naming, row versions), and before the first production migration. |
| Why regenerate instead of patching | One step fixes the out-of-order lineages, the edited `AddFilesRepository`, the mixed names and mixed row versions. It is safe now and impossible after go-live. |
| Split | **One migration per module, in dependency order:** Organization → Identity → FileStorage → Services → Website.Content (including Cms's tables) → Submissions (including the outbox) → Careers → Chat. EF generates the timestamps; **hand-set timestamps are forbidden.** |
| Naming | snake_case for all tables, columns, PKs, FKs and indexes, enforced by the central convention and an architecture test. |
| Row-version type | `Guid`, everywhere. Chat and Website convert from `long`. |
| Dev databases | All are dropped and recreated after regeneration. Announce this to the team. |
| Postgres version | The same major version as Render's managed Postgres, in development and production. `docker/infrastructure/postgres` is updated to match (use 18 only if Render offers it). |
| Editing a pushed migration | **Never again.** After regeneration, fixes are always new migrations. |

## Consequences

- `InitialInternalFoundation` cannot be regenerated, so the "Organization" step is a **delta on top of it** (for example the `employment_change_sets` operation-type check, and any Organization changes D-028 needs), not a replacement.
- The branch-only migrations for SharedAudit, Profiles, Calendar, MeetingDetails, VendorDirectory, TaskManagement, FilesRepository and the EmploymentPortal check-constraint expansion are also branch-only, so they are also regenerated. **The order list above names eight modules and does not place these seven or the check expansion; their position is settled by dependency (SharedAudit before any audit writer) during Phase 1.** This is recorded as an open risk, not a new decision.
- The architecture tests that assert the migration history (`FoundationArchitectureTests.MigrationOwnership`, `MigrationHistoryAssert`, `WebsiteSourceOfTruthIncrementalMigrationTests`) are rewritten to the regenerated set.
- The migration-count documents (9 → 27) are **not** edited now; they update after regeneration.
- The full pre-launch schema change list is in `phase-0/MIGRATION_INVENTORY.md` §6 (S1–S12).

## Implementing phase

**Pre-launch.** Runs after the D-028 and D-034 schema changes and before the first production migration (D-038).

## Docs amended

`docs/internal-system/README.md` (Phase 0 status). `MIGRATION_STRATEGY.md` and the count tables are deliberately left unchanged until regeneration.
