using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions;
using A.Square.InternalSystem.Organization.Application.ServiceManagement;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceManagement;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceManagement;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

public sealed class DepartmentServiceManagementAccessTests
{
    [Fact]
    public void Access_rules_allow_ceo_and_scoped_head_only()
    {
        var departmentId = FoundationReferenceData.Departments.EventsId;
        var otherDepartmentId = FoundationReferenceData.Departments.MarketingId;

        var ceo = Context(
            EmploymentStatus.Active.ToString(),
            activeDepartmentId: null,
            roles: [new ActiveRoleGrant("CEO", null)]);
        Assert.True(ServiceManagementAccess.CanManageDepartment(ceo, departmentId));

        var headScoped = Context(
            EmploymentStatus.Active.ToString(),
            activeDepartmentId: otherDepartmentId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", departmentId)]);
        Assert.True(ServiceManagementAccess.CanManageDepartment(headScoped, departmentId));
        Assert.False(ServiceManagementAccess.CanManageDepartment(headScoped, otherDepartmentId));

        var headViaActiveDepartment = Context(
            EmploymentStatus.Active.ToString(),
            activeDepartmentId: departmentId,
            roles: [new ActiveRoleGrant("HeadOfDepartment", null)]);
        Assert.True(ServiceManagementAccess.CanManageDepartment(headViaActiveDepartment, departmentId));
        Assert.False(ServiceManagementAccess.CanManageDepartment(headViaActiveDepartment, otherDepartmentId));

        var inactiveCeo = Context(
            EmploymentStatus.Deactivated.ToString(),
            activeDepartmentId: null,
            roles: [new ActiveRoleGrant("CEO", null)]);
        Assert.False(ServiceManagementAccess.CanManageDepartment(inactiveCeo, departmentId));

        var employeeOnly = Context(
            EmploymentStatus.Active.ToString(),
            activeDepartmentId: departmentId,
            roles: [new ActiveRoleGrant("Employee", null)]);
        Assert.False(ServiceManagementAccess.CanManageDepartment(employeeOnly, departmentId));
    }

    private static CurrentEmployeeAuthorizationContext Context(
        string employmentStatus,
        Guid? activeDepartmentId,
        ImmutableArray<ActiveRoleGrant> roles) =>
        new(
            Guid.NewGuid(),
            employmentStatus,
            activeDepartmentId,
            roles,
            ImmutableArray<ActiveOrganizationalGroup>.Empty);
}

[Collection(PostgreSqlCollection.Name)]
public sealed class DepartmentServiceManagementTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Service_lifecycle_create_draft_publish_unpublish_archive_restore()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = Actor();
        IServiceManagementCommands commands = new ServiceManagementCommandHandler(database);
        IServiceManagementQueries queries = new ServiceManagementQueryHandler(database);

        var created = await commands.CreateRootAsync(
            new CreateServiceRootCommand(
                FoundationReferenceData.Departments.ItSolutionsId,
                "managed-consulting",
                "Managed Consulting",
                "Initial description for consulting.",
                10),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, created.Error);
        Assert.NotNull(created.Value);
        Assert.NotEqual(Guid.Empty, created.Value.RowVersion);
        Assert.False(created.Value.IsPublished);
        Assert.NotNull(created.Value.ActiveDraft);
        Assert.Null(created.Value.Published);

        var draft = await commands.SaveDraftAsync(
            created.Value.Id,
            new SaveServiceDraftCommand(created.Value.RowVersion, "Managed Consulting v2", "Updated consulting description."),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, draft.Error);
        Assert.NotEqual(created.Value.RowVersion, draft.Value!.RowVersion);
        Assert.Equal("Managed Consulting v2", draft.Value.ActiveDraft!.Title);
        Assert.Equal("Managed Consulting", draft.Value.Title);

        var published = await commands.PublishAsync(
            created.Value.Id,
            new PublishServiceCommand(draft.Value.RowVersion, draft.Value.ActiveDraft.RevisionId),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, published.Error);
        Assert.True(published.Value!.IsPublished);
        Assert.Equal("Managed Consulting v2", published.Value.Title);
        Assert.Equal("Updated consulting description.", published.Value.Description);
        Assert.NotNull(published.Value.Published);
        Assert.Equal(draft.Value.ActiveDraft.RevisionId, published.Value.Published!.RevisionId);

        var publication = await database.Set<ServicePublicationEvent>()
            .SingleAsync(
                evt => evt.ServiceId == created.Value.Id,
                TestContext.Current.CancellationToken);
        Assert.Equal(PublicationActorKinds.Human, publication.ActorKind);
        Assert.Equal(InternalPublicationActor.LocalTenantId, publication.EntraTenantId);
        Assert.Equal(actor.EmployeeId, publication.ActorObjectId);
        Assert.Equal(actor.CorrelationId, publication.CorrelationId);

        var unpublished = await commands.UnpublishAsync(
            created.Value.Id,
            new UnpublishServiceCommand(published.Value.RowVersion),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, unpublished.Error);
        Assert.False(unpublished.Value!.IsPublished);
        Assert.NotNull(unpublished.Value.Published);
        Assert.Equal(published.Value.Published!.RevisionId, unpublished.Value.Published!.RevisionId);

        var archived = await commands.ArchiveAsync(
            created.Value.Id,
            new ArchiveServiceCommand(unpublished.Value.RowVersion),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, archived.Error);
        Assert.True(archived.Value!.IsArchived);
        Assert.False(archived.Value.IsPublished);

        var restored = await commands.RestoreDraftAsync(
            created.Value.Id,
            new RestoreServiceCommand(archived.Value.RowVersion, archived.Value.Published!.RevisionId),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, restored.Error);
        Assert.False(restored.Value!.IsArchived);
        Assert.NotNull(restored.Value.ActiveDraft);
        Assert.NotEqual(archived.Value.Published!.RevisionId, restored.Value.ActiveDraft!.RevisionId);
        Assert.Equal(archived.Value.Published.Title, restored.Value.ActiveDraft.Title);
    }

    [Fact]
    public async Task Service_writes_reject_slug_and_version_conflicts()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = Actor();
        IServiceManagementCommands commands = new ServiceManagementCommandHandler(database);
        IServiceManagementQueries queries = new ServiceManagementQueryHandler(database);

        var first = await commands.CreateRootAsync(
            new CreateServiceRootCommand(
                FoundationReferenceData.Departments.ItSolutionsId,
                "shared-slug",
                "First",
                "First service description.",
                1),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, first.Error);

        var slugConflict = await commands.CreateRootAsync(
            new CreateServiceRootCommand(
                FoundationReferenceData.Departments.ItSolutionsId,
                "shared-slug",
                "Second",
                "Second service description.",
                2),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.Conflict, slugConflict.Error);
        Assert.Equal("slug_conflict", slugConflict.ErrorCode);

        var versionConflict = await commands.SaveDraftAsync(
            first.Value!.Id,
            new SaveServiceDraftCommand(Guid.NewGuid(), "Changed", "Changed description text."),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.Conflict, versionConflict.Error);
        Assert.Equal("version_conflict", versionConflict.ErrorCode);

        var notPublished = await commands.UnpublishAsync(
            first.Value.Id,
            new UnpublishServiceCommand(first.Value.RowVersion),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.Conflict, notPublished.Error);
        Assert.Equal("not_published", notPublished.ErrorCode);
    }

    [Fact]
    public async Task Service_catalog_save_publish_and_validation()
    {
        await using var database = _testDatabase.CreateDbContext();
        var actor = Actor();
        IServiceManagementCommands commands = new ServiceManagementCommandHandler(database);
        IServiceManagementQueries queries = new ServiceManagementQueryHandler(database);
        var departmentId = FoundationReferenceData.Departments.MarketingId;

        var missing = await queries.GetCatalogAsync(departmentId, actor, TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.NotFound, missing.Error);

        var alpha = await commands.CreateRootAsync(
            new CreateServiceRootCommand(departmentId, "alpha", "Alpha", "Alpha description body.", 0),
            actor,
            TestContext.Current.CancellationToken);
        var beta = await commands.CreateRootAsync(
            new CreateServiceRootCommand(departmentId, "beta", "Beta", "Beta description body.", 1),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, alpha.Error);
        Assert.Equal(ServiceOperationError.None, beta.Error);

        var badVersion = await commands.SaveCatalogDraftAsync(
            departmentId,
            new SaveServiceCatalogDraftCommand(Guid.NewGuid(), [alpha.Value!.Id, beta.Value!.Id]),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.Conflict, badVersion.Error);
        Assert.Equal("version_conflict", badVersion.ErrorCode);

        var duplicateIds = await commands.SaveCatalogDraftAsync(
            departmentId,
            new SaveServiceCatalogDraftCommand(Guid.Empty, [alpha.Value.Id, alpha.Value.Id]),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.Validation, duplicateIds.Error);
        Assert.Equal("invalid_service_ids", duplicateIds.ErrorCode);

        var archived = await commands.ArchiveAsync(
            beta.Value.Id,
            new ArchiveServiceCommand(beta.Value.RowVersion),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, archived.Error);

        var unknownOrArchived = await commands.SaveCatalogDraftAsync(
            departmentId,
            new SaveServiceCatalogDraftCommand(Guid.Empty, [alpha.Value.Id, archived.Value!.Id]),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.Validation, unknownOrArchived.Error);
        Assert.Equal("unknown_or_archived_service", unknownOrArchived.ErrorCode);

        var saved = await commands.SaveCatalogDraftAsync(
            departmentId,
            new SaveServiceCatalogDraftCommand(Guid.Empty, [alpha.Value.Id]),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, saved.Error);
        Assert.NotEqual(Guid.Empty, saved.Value!.RowVersion);
        Assert.NotNull(saved.Value.ActiveDraft);
        Assert.Equal([new InternalServiceCatalogEntryDto(alpha.Value.Id, 0)], saved.Value.ActiveDraft!.Entries);

        var published = await commands.PublishCatalogAsync(
            departmentId,
            new PublishServiceCatalogCommand(saved.Value.RowVersion, saved.Value.ActiveDraft.RevisionId),
            actor,
            TestContext.Current.CancellationToken);
        Assert.Equal(ServiceOperationError.None, published.Error);
        Assert.NotNull(published.Value!.Published);
        Assert.Equal(saved.Value.ActiveDraft.RevisionId, published.Value.Published!.RevisionId);

        var catalogEvent = await database.Set<ServiceCatalogPublicationEvent>()
            .SingleAsync(
                evt => evt.ServiceCatalogId == published.Value.Id,
                TestContext.Current.CancellationToken);
        Assert.Equal(PublicationActorKinds.Human, catalogEvent.ActorKind);
        Assert.Equal(InternalPublicationActor.LocalTenantId, catalogEvent.EntraTenantId);
        Assert.Equal(actor.EmployeeId, catalogEvent.ActorObjectId);
    }

    private static ServiceActor Actor() => new(Guid.NewGuid(), Guid.NewGuid());
}
