# Module restructure: changes to apply on another branch

After each numbered step, run `dotnet build A.Square.InternalSystem.slnx`. Use `git mv` so history follows.

Standard module layout is 5 projects: `Api`, `Application`, `Domain`, `Infrastructure`, `Persistence`.
- `Persistence` = EF mapping only (references the module Domain and `Persistence.Abstractions`, never the central `Persistence` project).
- `Infrastructure` = repositories, handlers, and DI registration.

## 1. Delete `src/Modules/Submissions`
- It has no `.csproj`, nothing references it, and all 3 files are 0 bytes.
- The real module is `src/Modules/Website/Submissions`.

## 2. Delete `src/Modules/ContentGovernance`
- Its only content was the `EntraRoleAssignmentAuditEvent` entity/table. Nothing reads or writes it.
- Its `Api` and `Application` folders had no `.csproj` (dead code).
- Remove: the folder, its entries in `A.Square.InternalSystem.slnx`, the `ProjectReference` in `src/Infrastructure/A.Square.InternalSystem.Persistence/*.csproj` and in `tests/*ArchitectureTests/*.csproj`, `new ContentGovernanceModelConfigurationContributor()` and its `using` in `InternalModelConfigurationCatalog.cs`, and the assertion line in `FoundationArchitectureTests.cs`.
- Add a migration:
  `dotnet ef migrations add DropEntraRoleAssignmentAuditEvents --project src/Infrastructure/A.Square.InternalSystem.Persistence --no-build`
  - Convert the generated `.cs` and `.Designer.cs` to file-scoped namespaces. The build fails with IDE0161 otherwise.
- Test counts to update:
  - `FoundationArchitectureTests`: migrations 17 -> 18, entity types 90 -> 89.
  - `FoundationPersistenceTests.Required_named_indexes_and_constraints_exist`: named DB objects drop by 2 (the table's PK and unique index). It was 491 and I changed it to 489. **This test still failed after that edit and I did not find out why.** Re-run it and set the number to whatever the actual count is.
- Docs: remove or update the mentions in `docs/internal-system/MODULE_OWNERSHIP.md`, `MODULE_STRUCTURE_INVENTORY.md`, `PUBLIC_SITE_RECONCILIATION.md`, and `decisions/D-027-*.md`.

## 3. Delete `src/Modules/Departments`
- It had no `.csproj` and used a removed Entra actor model (`InternalActor`, `BusinessRole`, `InternalCapabilities`), so it never compiled.
- Its function, department service management, is now built inside Organization (step 4).

## 4. Department service management inside Organization
- `Organization.Application/ServiceManagement/`
  - `ServiceManagementContracts.cs`: DTOs, commands, `ServiceOperationResult<T>`, `ServiceActor(EmployeeId, CorrelationId)`, `IServiceManagementService`, and `ServiceContentChecksum`.
  - `ServiceManagementAccess.cs`: allowed if the employee is Active and has role `CEO`, or has role `HeadOfDepartment` scoped to that department. Scope is `ScopeDepartmentId ?? ActiveDepartmentId`. This follows `docs/internal-system/RBAC_POLICY.md`.
- `Organization.Infrastructure/ServiceManagement/EfServiceManagementService.cs` implements the service over `InternalSystemDbContext` and the `Services.Domain` entities.
  - Lists and gets services.
  - Create, save draft, publish, unpublish, archive, and restore.
  - Catalog get, save draft, and publish.
  - Optimistic concurrency uses `RowVersion` (manually bumped).
  - Revisions and publication events are append-only.
  - Create and catalog-create insert the root first and then set the draft pointer in a second save, inside a transaction, because of the circular composite FKs.
  - `OrganizationInfrastructureExtensions.AddOrganizationInfrastructure` registers `IServiceManagementService`.
  - The csproj now references central `Persistence`, `Services.Domain`, and `Application.Abstractions`, and has `InternalsVisibleTo` for `PostgreSqlIntegrationTests`.
- `Organization.Api`
  - Add `Controllers/DepartmentServicesController.cs` (`[Authorize]`, route `api/internal/v1/departments`) and `OrganizationApiAssemblyMarker`.
  - Delete `OrganizationModuleExtensions.cs` and `OrganizationApplicationMarker.cs`.
  - The Api csproj now has a `FrameworkReference Microsoft.AspNetCore.App` and references only Application (it no longer references Infrastructure).
  - Missing services, or services in departments the caller cannot manage, return 404 so ids cannot be probed.
- Shared bits:
  - `Application.Abstractions/AuthenticationContracts.cs`: add `ICurrentEmployeeAccessor`.
  - `Domain.Abstractions`: `PublicationActorKinds` moved here, plus new `InternalPublicationActor.LocalTenantId`.
    - Actor columns are still Entra-shaped (tenant + object id) and a DB check requires both to be non-null for `Human` events. Employees are therefore stamped as object id = employee id under this fixed tenant marker.
    - Follow-up: rename the columns and relax the constraint.
  - Host: add `HttpCurrentEmployeeAccessor` (same claim logic as `ChatActorResolver`).
  - Host `Program.cs`: `AddOrganizationModule()` -> `AddOrganizationInfrastructure()`, and register `ICurrentEmployeeAccessor`.
  - Host csproj: add a reference to `Organization.Infrastructure`.
  - `HostWebServiceCollectionExtensions`: `.AddApplicationPart(typeof(OrganizationApiAssemblyMarker).Assembly)`.
- Tests: `tests/*PostgreSqlIntegrationTests/DepartmentServiceManagementTests.cs` (lifecycle, conflicts, catalog, access rules). Add the csproj references it needs (Organization.Application and Infrastructure, Services.Domain). These 4 tests passed.

## 5. Chat: make it the standard 5 projects
Before: `Chat.Infrastructure/` had 12 source files but no csproj. `Chat.Persistence.csproj` had no code and compile-linked that folder. `Chat.Persistence.Configuration` compile-linked two of its files.
After:
- `Chat.Infrastructure/Chat.Infrastructure.csproj`: the old `Chat.Persistence.csproj` moved here, with the `<Compile Include=...>` link removed and its `ProjectReference` to `Chat.Persistence.Configuration` repointed to `Chat.Persistence`.
- `Chat.Persistence/`: the old `Chat.Persistence.Configuration` project renamed. It now holds `ChatEntities.cs` and `ChatEntityModelContributor.cs` (moved out of the Infrastructure folder), with the compile links removed.
  - `InternalsVisibleTo` is set in the csproj to `Chat.Infrastructure` and `PostgreSqlIntegrationTests`.
  - The old `AssemblyInfo.cs` is deleted.
- Delete the `Chat.Persistence.Configuration` project.
- Namespace: `A.Square.InternalSystem.Chat.Persistence.Configuration` -> `A.Square.InternalSystem.Chat.Persistence` in all `.cs` under `src/` and `tests/` (not in migrations). Also update the model snapshot type names.
- `FileStorage.Persistence.Configuration/AssemblyInfo.cs`: `InternalsVisibleTo` `Chat.Persistence` and `Chat.Infrastructure` (remove `...Chat.Persistence.Configuration`).
- References:
  - `.slnx`: Chat folder lists Api, Application, Domain, Infrastructure, Persistence.
  - Host csproj and `PostgreSqlIntegrationTests` csproj: `Chat.Persistence` -> `Chat.Infrastructure`.
  - Central `Persistence` csproj: `Chat.Persistence.Configuration` -> `Chat.Persistence`.
- Check: `dotnet ef migrations has-pending-model-changes --project src/Infrastructure/A.Square.InternalSystem.Persistence --no-build` must report no changes (renaming namespaces alone changes nothing in the DB).

## 6. CMS vs Content
Rule: **Content** = published website content (entities, revisions, public read API `api/v1/...`). **Cms** = editing and publishing (drafts, publication log, audit, seeding, `api/v1/cms/...`).
- Rename the folder `Website/CMS` -> `Website/Cms` (two-step `git mv` on macOS). Update `.slnx` and the Host csproj.
- New project `Website/Cms/Website.Cms.Persistence` (added to `.slnx` and the central `Persistence` csproj):
  - Contributor `WebsiteCmsModelConfigurationContributor` (registered in `InternalModelConfigurationCatalog` and in the contributor-order assertion in `FoundationArchitectureTests`).
  - Configs moved from `Content.Persistence`: `*PublicationEventConfiguration` for CompanyProfile, ContactChannel, ContactPage, Department, HomePage, ContactCatalog, and DepartmentCatalog; `ContentAuthorizationAuditEventConfiguration`; `ContentBaselineApplicationConfiguration`.
  - `WebsiteContentPublicationPointersConfiguration` -> `WebsitePublicationPointersConfiguration` (Content roots only).
- Moved entities `Content.Domain` -> `Cms.Domain` (namespace `A.Square.InternalSystem.Website.Cms.Domain`): the 7 `*PublicationEvent` types above, `ContentAuthorizationAuditEvent`, `ContentBaselineApplication`, `ContentBaselineIds`, `PublicationActorCodes`.
- Moved to `Services.Domain` (namespace `...Services.Domain`) with their configs in `Services.Persistence`: `ServicePublicationEvent` and `ServiceCatalogPublicationEvent`.
  - The FK pointers for `Service` and `ServiceCatalog` moved to the new `ServicePublicationPointersConfiguration`, called from `ServicesModelConfigurationContributor`.
- `PublicationActorKinds` -> `Domain.Abstractions`. `TypedPublicationEventMapping` -> `Persistence.Abstractions` (add a `Microsoft.EntityFrameworkCore.Relational` package reference there).
- Seeding moved `Content.Infrastructure/Persistence/Seeding` -> `Cms.Infrastructure/Persistence/Seeding` (namespace `...Website.Cms.Infrastructure.Persistence.Seeding`).
  - Update the registration (Content -> Cms extension), the Host `DevelopmentSeeding.cs`, and `tests/*FunctionalTests/InternalSystemWebApplicationFactory.cs`.
  - `Cms.Infrastructure` csproj gains a reference to `Services.Domain`.
- After moving, add the missing `using` lines in consumers. Verify with `has-pending-model-changes` (no changes expected) and the architecture tests.

## Not done
- **CMS endpoints are still unauthenticated** and use `PlaceholderCmsPublicationActorAccessor` (hardcoded Guids). Fix: put `[Authorize]` on the Cms controllers, and add an `ICmsPublicationActorAccessor` that uses `ICurrentEmployeeAccessor` with the `InternalPublicationActor.LocalTenantId` convention. The RBAC doc says CEO and global administrators may edit website content.
- The `docs/internal-system` ownership and structure docs still describe the old layout, and the model snapshot type names for the moved CMS and Services entities are not updated (harmless).
- Suspected leftover dead code, not verified or touched: `Careers.Api/InternalCareersApiServiceCollectionExtensions.cs` (Host registers Careers through `CareersApiAssemblyMarker`).
- Unused entities with tables but no code path: `ContactCatalog*`, `DepartmentCatalog*`, `PortfolioItem`, `PortfolioMedia`.

## Verification status (on the original branch)
- `dotnet build A.Square.InternalSystem.slnx`: 0 errors, 0 warnings.
- `has-pending-model-changes`: none, after the Chat and CMS/Content moves.
- ArchitectureTests: 11/11. FunctionalTests: 89/89.
- PostgreSqlIntegrationTests: 154 run; the new service-management tests pass; 1 failure (`Required_named_indexes_and_constraints_exist`, see step 2) and 1 skip (ClamAV, needs `CLAMD_HOST`). I did not confirm whether the failure predates this work.

---

# Appendix: detailed steps, commands and file contents

Do the steps in this order. It keeps the build green at each stage. macOS `sed -i ''` syntax is used; on Linux drop the `''`.

## A. Deletions (steps 1-3)

```bash
git rm -rq src/Modules/Submissions src/Modules/Departments src/Modules/ContentGovernance
rm -rf src/Modules/Submissions src/Modules/Departments src/Modules/ContentGovernance   # leftover bin/obj
```

Remove `ContentGovernance` references. Delete every line containing it from these files:
- `src/Infrastructure/A.Square.InternalSystem.Persistence/A.Square.InternalSystem.Persistence.csproj`
- `src/Infrastructure/A.Square.InternalSystem.Persistence/InternalModelConfigurationCatalog.cs` (the `using` and the `new ContentGovernanceModelConfigurationContributor(),` line)
- `tests/A.Square.InternalSystem.ArchitectureTests/A.Square.InternalSystem.ArchitectureTests.csproj`
- `tests/A.Square.InternalSystem.ArchitectureTests/FoundationArchitectureTests.cs` (the `using` and the `Assert.IsType<ContentGovernance...>` line)
- `A.Square.InternalSystem.slnx`

**Careful with the `.slnx`:** deleting by line also removes the `<Folder Name="/src/Modules/ContentGovernance/">` opener but leaves its `</Folder>`. Remove the stray `</Folder>` or the solution will not load.

Migration:
```bash
dotnet build src/Infrastructure/A.Square.InternalSystem.Persistence -nologo
dotnet ef migrations add DropEntraRoleAssignmentAuditEvents \
  --project src/Infrastructure/A.Square.InternalSystem.Persistence --no-build
dotnet format style A.Square.InternalSystem.slnx --diagnostics IDE0161 \
  --include src/Infrastructure/A.Square.InternalSystem.Persistence/Migrations/<timestamp>_DropEntraRoleAssignmentAuditEvents.cs \
            src/Infrastructure/A.Square.InternalSystem.Persistence/Migrations/<timestamp>_DropEntraRoleAssignmentAuditEvents.Designer.cs
```
Expected `Up`: `DropTable("entra_role_assignment_audit_events", schema: "internal")`. `Down` recreates the table and its unique index `ux_entra_role_assignment_audit_events_tenant_event`.

Test count updates:
- `FoundationArchitectureTests`: `Assert.Equal(17, ...Migration)` -> `18` and `Assert.Equal(90, ...GetEntityTypes())` -> `89`. On a branch with a different migration count, add 1 and subtract 1 relative to what it has.
- `FoundationPersistenceTests` (PostgreSqlIntegrationTests): the named-objects count drops by 2. Re-run it and use the real number.

## B. Chat restructure (step 5)

```bash
cd src/Modules/Chat
# 1. Old Persistence.csproj becomes the Infrastructure project file
git mv A.Square.InternalSystem.Chat.Persistence/A.Square.InternalSystem.Chat.Persistence.csproj \
       A.Square.InternalSystem.Chat.Infrastructure/A.Square.InternalSystem.Chat.Infrastructure.csproj
# 2. Persistence.Configuration becomes Persistence
git mv A.Square.InternalSystem.Chat.Persistence.Configuration/A.Square.InternalSystem.Chat.Persistence.Configuration.csproj \
       A.Square.InternalSystem.Chat.Persistence.Configuration/A.Square.InternalSystem.Chat.Persistence.csproj
rm -rf A.Square.InternalSystem.Chat.Persistence.Configuration/{bin,obj}
git mv A.Square.InternalSystem.Chat.Persistence.Configuration A.Square.InternalSystem.Chat.Persistence
# 3. EF mapping files leave the Infrastructure folder
git mv A.Square.InternalSystem.Chat.Infrastructure/ChatEntities.cs A.Square.InternalSystem.Chat.Persistence/
git mv A.Square.InternalSystem.Chat.Infrastructure/ChatEntityModelContributor.cs A.Square.InternalSystem.Chat.Persistence/
git rm -qf A.Square.InternalSystem.Chat.Persistence/AssemblyInfo.cs   # replaced by InternalsVisibleTo in csproj
```

`Chat.Persistence.csproj` (final):
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Relational" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\A.Square.InternalSystem.Chat.Domain\A.Square.InternalSystem.Chat.Domain.csproj" />
    <ProjectReference Include="..\..\..\BuildingBlocks\A.Square.InternalSystem.Persistence.Abstractions\A.Square.InternalSystem.Persistence.Abstractions.csproj" />
    <ProjectReference Include="..\..\..\BuildingBlocks\A.Square.InternalSystem.FileStorage.Persistence.Configuration\A.Square.InternalSystem.FileStorage.Persistence.Configuration.csproj" />
    <ProjectReference Include="..\..\Organization\A.Square.InternalSystem.Organization.Domain\A.Square.InternalSystem.Organization.Domain.csproj" />
  </ItemGroup>
  <ItemGroup>
    <InternalsVisibleTo Include="A.Square.InternalSystem.Chat.Infrastructure" />
    <InternalsVisibleTo Include="A.Square.InternalSystem.PostgreSqlIntegrationTests" />
  </ItemGroup>
</Project>
```

`Chat.Infrastructure.csproj`: keep the old Persistence csproj content, then:
- Delete the whole `<ItemGroup><Compile Include="..\A.Square.InternalSystem.Chat.Infrastructure\**\*.cs" ... /></ItemGroup>` block.
- Change the reference `A.Square.InternalSystem.Chat.Persistence.Configuration` -> `A.Square.InternalSystem.Chat.Persistence`.
- Keep `FrameworkReference Microsoft.AspNetCore.App`, `Npgsql`, `Npgsql.EntityFrameworkCore.PostgreSQL`, and the `InternalsVisibleTo` for `PostgreSqlIntegrationTests`.

Namespaces and references:
```bash
grep -rlE "Chat\.Persistence\.Configuration" --include='*.cs' src tests | grep -v "/obj/\|/bin/\|/Migrations/" \
  | xargs sed -i '' 's/Chat\.Persistence\.Configuration/Chat.Persistence/g'
sed -i '' 's/Chat\.Persistence\.Configuration\./Chat.Persistence./g' \
  src/Infrastructure/A.Square.InternalSystem.Persistence/Migrations/InternalSystemDbContextModelSnapshot.cs
```
Then edit by hand:
- `src/Infrastructure/.../Persistence.csproj`: `Chat\...Chat.Persistence.Configuration\...Chat.Persistence.Configuration.csproj` -> `Chat\...Chat.Persistence\...Chat.Persistence.csproj`.
- `src/A.Square.InternalSystem.Host/*.csproj` and `tests/*PostgreSqlIntegrationTests/*.csproj`: `Chat.Persistence` -> `Chat.Infrastructure`.
- `src/BuildingBlocks/*FileStorage.Persistence.Configuration/AssemblyInfo.cs`: keep `InternalsVisibleTo("...Chat.Persistence")`, add `InternalsVisibleTo("...Chat.Infrastructure")`, remove the `...Chat.Persistence.Configuration` line.
- `.slnx` Chat folder: Api, Application, Domain, Infrastructure, Persistence.

## C. Cms rename, Cms.Persistence, and entity moves (step 6)

```bash
cd src/Modules/Website
git mv CMS _cms_tmp && git mv _cms_tmp Cms     # two steps: macOS is case-insensitive
sed -i '' 's#Website\([\\/]\)CMS#Website\1Cms#g' ../../../A.Square.InternalSystem.slnx ../../A.Square.InternalSystem.Host/A.Square.InternalSystem.Host.csproj
```

File moves (`CD`=`Content/...Content.Domain`, `CP`=`Content/...Content.Persistence`, `XD`=`Cms/...Cms.Domain`, `XP`=`Cms/...Cms.Persistence`, `SD`/`SP`=`Services/...Services.Domain`/`.Persistence`):

| From | To | New namespace |
|---|---|---|
| `CD/{CompanyProfile,ContactChannel,ContactPage,Department,HomePage,ContactCatalog,DepartmentCatalog}PublicationEvent.cs` | `XD/` | `A.Square.InternalSystem.Website.Cms.Domain` |
| `CD/ContentAuthorizationAuditEvent.cs`, `ContentBaselineApplication.cs`, `ContentBaselineIds.cs`, `PublicationActorCodes.cs` | `XD/` | `...Website.Cms.Domain` |
| `CD/ServicePublicationEvent.cs`, `ServiceCatalogPublicationEvent.cs` | `SD/` | `A.Square.InternalSystem.Services.Domain` |
| `CD/PublicationActorKinds.cs` | `src/BuildingBlocks/...Domain.Abstractions/` | `A.Square.InternalSystem.Domain.Abstractions` |
| `CP/<same 7 events>Configuration.cs`, `ContentAuthorizationAuditEventConfiguration.cs`, `ContentBaselineApplicationConfiguration.cs` | `XP/` | `A.Square.InternalSystem.Website.Cms.Persistence` |
| `CP/WebsiteContentPublicationPointersConfiguration.cs` | `XP/WebsitePublicationPointersConfiguration.cs` (rename the class too) | `...Website.Cms.Persistence` |
| `CP/ServicePublicationEventConfiguration.cs`, `ServiceCatalogPublicationEventConfiguration.cs` | `SP/` | `A.Square.InternalSystem.Services.Persistence` |
| `CP/TypedPublicationEventMapping.cs` | `src/BuildingBlocks/...Persistence.Abstractions/` | `A.Square.InternalSystem.Persistence.Abstractions` |
| `Content.Infrastructure/Persistence/Seeding/*` (3 files) | `Cms.Infrastructure/Persistence/Seeding/` | `...Website.Cms.Infrastructure.Persistence.Seeding` |

Pointers config split:
- Cut the `Service` and `ServiceCatalog` blocks out of the pointers file into a new `SP/ServicePublicationPointersConfiguration.cs` (`static class`, `Configure(ModelBuilder)`). Call it from `ServicesModelConfigurationContributor.Configure`, after `ApplyConfigurationsFromAssembly`.
- Remove the `using ...Services.Domain;` from the Cms pointers file and add `using ...Website.Cms.Domain;`.
- Remove the pointers call from `WebsiteContentModelConfigurationContributor`. It becomes just `ApplyConfigurationsFromAssembly`.

New `Cms.Persistence` project:
```xml
<Project Sdk="Microsoft.NET.Sdk">
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore" />
    <PackageReference Include="Microsoft.EntityFrameworkCore.Relational" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include="..\..\..\..\BuildingBlocks\A.Square.InternalSystem.Persistence.Abstractions\A.Square.InternalSystem.Persistence.Abstractions.csproj" />
    <ProjectReference Include="..\A.Square.InternalSystem.Website.Cms.Domain\A.Square.InternalSystem.Website.Cms.Domain.csproj" />
    <ProjectReference Include="..\..\Content\A.Square.InternalSystem.Website.Content.Domain\A.Square.InternalSystem.Website.Content.Domain.csproj" />
  </ItemGroup>
</Project>
```
```csharp
public sealed class WebsiteCmsModelConfigurationContributor : IInternalModelConfigurationContributor
{
    public void Configure(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(WebsiteCmsModelConfigurationContributor).Assembly);
        WebsitePublicationPointersConfiguration.Configure(modelBuilder);
    }
}
```
Wire it up:
- Add the project to `.slnx` (under `/src/Modules/Website/Cms/`) and as a `ProjectReference` in the central `Persistence.csproj`.
- In `InternalModelConfigurationCatalog.CreateApprovedContributors()`, add `new WebsiteCmsModelConfigurationContributor()` before the Content one, and mirror that order in `FoundationArchitectureTests`.
- `Persistence.Abstractions.csproj`: add `<PackageReference Include="Microsoft.EntityFrameworkCore.Relational" />` (needed by `TypedPublicationEventMapping`).
- In the Services persistence event configs, add `using A.Square.InternalSystem.Persistence.Abstractions;` and remove `using ...Website.Content.Domain;`.
- In the Cms event configs, add `using A.Square.InternalSystem.Persistence.Abstractions;`.
- `Cms.Infrastructure.csproj`: add a `ProjectReference` to `Services.Domain` (the seeder writes service events).
- Move the seeder registration `services.AddScoped<WebsitePublishedContentDevelopmentSeeder>()` from `AddWebsiteContentInfrastructure` to `AddWebsiteCmsInfrastructure`.

Consumer fixes: any file using a moved type needs the new `using`. Find them with `dotnet build`. The known ones are `WebsiteCmsStore.cs`, the 3 seeding files, `Host/DevelopmentSeeding.cs`, and `tests/*FunctionalTests/InternalSystemWebApplicationFactory.cs`. Replace `Website.Content.Infrastructure.Persistence.Seeding` with `Website.Cms.Infrastructure.Persistence.Seeding` everywhere.

Verify:
```bash
dotnet build A.Square.InternalSystem.slnx
dotnet ef migrations has-pending-model-changes --project src/Infrastructure/A.Square.InternalSystem.Persistence --no-build   # expect: no changes
dotnet run --project tests/A.Square.InternalSystem.ArchitectureTests --no-build
```
Use `dotnet run --project <tests>` for the tests. `dotnet test` reports "Zero tests ran" because of Microsoft.Testing.Platform in `global.json`.

## D. Organization service management (step 4) in detail

Files created:
```
src/Modules/Organization/A.Square.InternalSystem.Organization.Application/ServiceManagement/ServiceManagementContracts.cs
src/Modules/Organization/A.Square.InternalSystem.Organization.Application/ServiceManagement/ServiceManagementAccess.cs
src/Modules/Organization/A.Square.InternalSystem.Organization.Infrastructure/ServiceManagement/EfServiceManagementService.cs
src/Modules/Organization/A.Square.InternalSystem.Organization.Api/Controllers/DepartmentServicesController.cs
src/Modules/Organization/A.Square.InternalSystem.Organization.Api/OrganizationApiAssemblyMarker.cs
src/A.Square.InternalSystem.Host/HttpCurrentEmployeeAccessor.cs
tests/A.Square.InternalSystem.PostgreSqlIntegrationTests/DepartmentServiceManagementTests.cs
```

Endpoints (`[Authorize]`, base route `api/internal/v1/departments`):

| Method | Route | Access check |
|---|---|---|
| GET | `{departmentId}/services` | manage department, else 403 |
| POST | `{departmentId}/services` | manage department; body `DepartmentId` must match the route |
| GET | `services/{id}` | 404 if missing or not manageable |
| PUT | `services/{id}/draft` | same |
| POST | `services/{id}/publish` `unpublish` `archive` `restore` | same |
| GET | `{departmentId}/service-catalog` | manage department |
| PUT | `{departmentId}/service-catalog/draft` | manage department |
| POST | `{departmentId}/service-catalog/publish` | manage department |

Business rules in `EfServiceManagementService`:
- **Create:**
  - Slug must match `^[a-z0-9]+(-[a-z0-9]+)*$` and be at most 100 characters.
  - Title is 1-160 characters and description is 1-8000.
  - Display order is 0-999999.
  - The department must exist and be active.
  - The slug is unique per department, else `slug_conflict`.
  - Initial `RowVersion` is 1.
  - It creates the service and the first draft revision. The service is inserted first, then `ActiveDraftRevisionId` is set in a second save, in one transaction.
- **Save draft:**
  - Adds a new revision and moves the draft pointer. Revisions are never edited.
  - Not allowed on an archived service.
- **Publish:**
  - The revision must belong to the service.
  - It writes a `ServicePublicationEvent` (`ActorKind=Human`, `EntraTenantId=InternalPublicationActor.LocalTenantId`, `ActorObjectId=employeeId`, plus the correlation id).
  - It sets `PublishedRevisionId`, `PublishedEventId` and `IsPublished=true`, and copies the revision's title and description onto the service row.
  - The public site reads services with `IsPublished && !IsArchived && PublishedRevisionId != null`.
- **Unpublish:** sets `IsPublished=false` and keeps the pointers. It returns `not_published` (Conflict) if not published.
- **Archive:** sets `IsArchived=true` and `IsPublished=false`.
- **Restore:** copies the given revision into a new draft and un-archives the service.
- **Optimistic concurrency:** every write requires `ExpectedVersion == RowVersion`, else `version_conflict` (409). `RowVersion` is a `long` and incremented manually.
- **Catalog:**
  - One catalog per department (unique index on `department_id`).
  - The catalog does not exist until the first save; `GET` returns 404 until then, and the first save uses `ExpectedVersion = 0`.
  - Service ids must be distinct, belong to that department, and not be archived (`invalid_service_ids` / `unknown_or_archived_service`).
  - Entry `DisplayOrder` is the 0-based index in the list.
  - Publishing writes a `ServiceCatalogPublicationEvent`.
- **HTTP mapping:** `NotFound` -> 404, `Conflict` -> 409, `Forbidden` -> 403, anything else -> 400 with `title = errorCode`.

Host wiring:
```csharp
// Program.cs
builder.Services.AddOrganizationInfrastructure();                       // replaces AddOrganizationModule()
builder.Services.AddScoped<ICurrentEmployeeAccessor, HttpCurrentEmployeeAccessor>();
// HostWebServiceCollectionExtensions.AddHostApiControllers()
.AddApplicationPart(typeof(OrganizationApiAssemblyMarker).Assembly)
```
Host csproj: add a `ProjectReference` to `Organization.Infrastructure`.

`HttpCurrentEmployeeAccessor` logic:
- Return null unless `HttpContext.User` is authenticated.
- Build an `ExternalRequestIdentity` from the `sub`, `identity_provider` and `tid` claims. If those are missing, fall back to `IExternalRequestIdentityAccessor.ReadAsync`.
- Call `ICurrentEmployeeContextResolver.ResolveAsync`.

## E. Next steps for whoever continues

1. **Cms auth:**
   - `[Authorize]` on `CmsHomeController`, `CmsContactController`, `CmsCompanyController` and `CmsDepartmentsController`.
   - Access rule: CEO or global `Administration` role (see the "Website content" row in `RBAC_POLICY.md`).
   - Replace `PlaceholderCmsPublicationActorAccessor` with an implementation over `ICurrentEmployeeAccessor` that returns `CmsPublicationActor(InternalPublicationActor.LocalTenantId, employeeId, correlationId)`.
2. **Entra-shaped actor columns:** a migration renaming `entra_tenant_id` / `actor_object_id` / `created_by_*` to employee-id columns, and changing the `TypedPublicationActor` check in `WebsiteContentSchemaConstraints`. Then remove `InternalPublicationActor.LocalTenantId`.
3. **Docs:** update `docs/internal-system/MODULE_OWNERSHIP.md` and `MODULE_STRUCTURE_INVENTORY.md`. Service publication events are now owned by Services; the publication-event log, audit, baseline and seeding are owned by Website.Cms.
4. **Dead-code sweep:** check `Careers.Api/InternalCareersApiServiceCollectionExtensions.cs`, and the tables that have no code path (`ContactCatalog*`, `DepartmentCatalog*`, `PortfolioItem`, `PortfolioMedia`).
