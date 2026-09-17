---
title: "D-PERSIST — PublicWebsiteDbContext composition"
status: Approved
id: D-PERSIST
---

# D-PERSIST: PublicWebsiteDbContext composition

> **Repository scope:** This is an external Website-repository decision retained
> as a compatibility reference. It governs the Main Website backend only. The
> Internal System uses its own `InternalSystemDbContext` and migration stream and
> must not copy Website entities, migrations, or connection strings.

## Status

Approved for implementation with the first Departments public-read slice.

## Decision

1. `PublicWebsiteDbContext` permanently resides in the module-neutral project `A.Square.PublicApi.Persistence` (`backend/src/A.Square.PublicApi.Persistence`).
2. Persistence owns the single EF Core migration stream and does not reference Departments, any future feature module, or Host.
3. Persistence defines an EF-specific model-contributor contract (`IEntityModelContributor`) used only for composing entity configurations.
4. Each feature module Infrastructure project owns its `IEntityTypeConfiguration<T>` implementations, provides a model contributor that applies configurations from that module’s assembly, and registers that contributor during module infrastructure registration.
5. `PublicWebsiteDbContext.OnModelCreating` invokes all registered model contributors.
6. Host composes Persistence and every module Infrastructure registration before building the application.
7. Migrations target the Persistence project and use Host as the startup project so design-time composition includes all registered contributors.
8. Schema delivery is incremental by module ownership. The first migration contains only the `departments` table. The `services` table remains deferred to the next Departments slice. The long-term target model remains the full documented schema (D-05).
9. `BuildingBlocks.SharedKernel` remains deferred until a genuine cross-module primitive is required.
10. Domain unit tests remain deferred until the domain contains genuine invariants or behavior worth testing.

## Consequences

- Future modules use Persistence for `PublicWebsiteDbContext` without referencing Departments.
- Persistence must not scan or hard-reference feature assemblies.
- No design-time factory may construct `PublicWebsiteDbContext` without the Host-composed module contributors.
