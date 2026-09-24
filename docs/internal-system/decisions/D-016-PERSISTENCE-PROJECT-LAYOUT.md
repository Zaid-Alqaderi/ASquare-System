# D-016 — Persistence Project Layout

- Status: **Accepted / owner-ratified**
- Date: 2026-09-24
- Owner: Shared foundation (migration maintainer)
- Related: [D-007](D-007-INTERNAL-DATABASE-AND-MIGRATION-BOUNDARY.md), [D-012](D-012-VENDOR-DIRECTORY-PHYSICAL-AND-BEHAVIOR.md), [D-013](D-013-TASK-MANAGEMENT-PHYSICAL-AND-BEHAVIOR.md), [D-014](D-014-FILES-REPOSITORY-PHYSICAL-AND-BEHAVIOR.md)

## Context

Modules were integrated with three different persistence layouts: a dedicated `*.Persistence` mapping project (most modules), the mapping inside
`*.Infrastructure` (Vendor Directory, Task Management, Files Repository, File Storage — each stated in its own decision record as "there is no
fifth … Persistence project"), and module logic that used the central writable `InternalSystemDbContext` directly (Identity, Careers, Organization
service management, Website.Content/Cms/Submissions).

## Decision

1. **D-007 is unchanged.** One `InternalSystemDbContext`, one migrations assembly (`A.Square.InternalSystem.Persistence`), one model snapshot and one
   serialized migration sequence. No module owns a `DbContext`, migration, snapshot or provider configuration.
2. **Every table-owning module has a mapping-only `*.Persistence` project** that contains its `IInternalModelConfigurationContributor`, references only
   `Persistence.Abstractions` and its own Domain, and never references the central writable assembly. This supersedes the sentence "There is no
   fifth … Persistence project" in D-012, D-013 and D-014. File Storage gains `FileStorage.Persistence`.
3. **Only `Host` and `Bootstrap.Cli` may reference the writable central Persistence assembly.** Module `Infrastructure` projects that need database access
   use `IInternalSystemDbSession` (`BuildingBlocks/Persistence.Abstractions`) or a port implemented in central Persistence.
4. Mappings, table names, constraints and indexes are **not** changed by this decision; the moved contributors are byte-identical apart from their namespace.
5. Existing migrations 1–26 and the model snapshot are untouched.

## Consequences

- Architecture tests (`FoundationArchitectureTests`, `FoundationArchitectureTests.MigrationOwnership`) enforce the layout.
- The central Persistence project still hosts module command/query implementations for Profiles, Calendar, Meeting Details, Vendor Directory, Task
  Management, Files Repository and Employment Portal. Moving that logic behind module-local implementations is a separate, later decision.
- Known open items are unchanged and out of scope here: the duplicate `stored_file_objects` mapping and phantom `StoredFileObjectEntity` table
  (`src/Modules/MODULES_AUDIT.md` B-02 / O-07) and the Identity module scope question.
