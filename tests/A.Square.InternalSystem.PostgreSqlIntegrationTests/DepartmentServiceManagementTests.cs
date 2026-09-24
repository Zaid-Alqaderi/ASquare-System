using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Application.ServiceManagement;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Organization.Infrastructure.ServiceManagement;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Services.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class DepartmentServiceManagementTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private static readonly Guid Department = FoundationReferenceData.Departments.ItSolutionsId;
    private static readonly ServiceActor Actor = new(Guid.NewGuid(), Guid.NewGuid());

    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Service_lifecycle_creates_drafts_publishes_unpublishes_archives_and_restores()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = Value(await Run(s => s.CreateRootAsync(new CreateServiceRootCommand(Department, "web-apps", " Web apps ", "Custom web apps.", 5), Actor, ct)));
        Assert.Equal("Web apps", created.Title);
        Assert.False(created.IsPublished);
        Assert.NotNull(created.ActiveDraft);
        Assert.Null(created.Published);

        var drafted = Value(await Run(s => s.SaveDraftAsync(created.Id, new SaveServiceDraftCommand(created.RowVersion, "Web applications", "Bespoke web applications."), Actor, ct)));
        Assert.Equal(created.RowVersion + 1, drafted.RowVersion);
        Assert.NotEqual(created.ActiveDraft!.RevisionId, drafted.ActiveDraft!.RevisionId);
        Assert.Equal(Actor.EmployeeId, drafted.ActiveDraft.CreatedByEmployeeId);

        var published = Value(await Run(s => s.PublishAsync(created.Id, new PublishServiceCommand(drafted.RowVersion, drafted.ActiveDraft.RevisionId), Actor, ct)));
        Assert.True(published.IsPublished);
        Assert.Equal("Web applications", published.Title);
        Assert.Equal(drafted.ActiveDraft.RevisionId, published.Published!.RevisionId);

        await using (var db = _testDatabase.CreateDbContext())
        {
            var evt = await db.Set<ServicePublicationEvent>().SingleAsync(e => e.ServiceId == created.Id, ct);
            Assert.Equal(Actor.EmployeeId, evt.ActorObjectId);
            Assert.Equal(Actor.CorrelationId, evt.CorrelationId);
        }

        var unpublished = Value(await Run(s => s.UnpublishAsync(created.Id, new UnpublishServiceCommand(published.RowVersion), Actor, ct)));
        Assert.False(unpublished.IsPublished);

        var archived = Value(await Run(s => s.ArchiveAsync(created.Id, new ArchiveServiceCommand(unpublished.RowVersion), Actor, ct)));
        Assert.True(archived.IsArchived);
        Assert.Equal(
            ServiceOperationError.Conflict,
            (await Run(s => s.SaveDraftAsync(created.Id, new SaveServiceDraftCommand(archived.RowVersion, "x", "y"), Actor, ct))).Error);

        var restored = Value(await Run(s => s.RestoreDraftAsync(created.Id, new RestoreServiceCommand(archived.RowVersion, created.ActiveDraft.RevisionId), Actor, ct)));
        Assert.False(restored.IsArchived);
        Assert.Equal("Web apps", restored.ActiveDraft!.Title);
    }

    [Fact]
    public async Task Service_operations_reject_stale_versions_duplicate_slugs_and_bad_input()
    {
        var ct = TestContext.Current.CancellationToken;
        var created = Value(await Run(s => s.CreateRootAsync(new CreateServiceRootCommand(Department, "consulting", "Consulting", "Advice.", 0), Actor, ct)));

        Assert.Equal(
            "slug_conflict",
            (await Run(s => s.CreateRootAsync(new CreateServiceRootCommand(Department, "consulting", "Other", "Other.", 1), Actor, ct))).ErrorCode);
        Assert.Equal(
            "invalid_slug",
            (await Run(s => s.CreateRootAsync(new CreateServiceRootCommand(Department, "Not Kebab", "T", "D", 1), Actor, ct))).ErrorCode);
        Assert.Equal(
            ServiceOperationError.NotFound,
            (await Run(s => s.CreateRootAsync(new CreateServiceRootCommand(Guid.NewGuid(), "x", "T", "D", 1), Actor, ct))).Error);
        Assert.Equal(
            "version_conflict",
            (await Run(s => s.SaveDraftAsync(created.Id, new SaveServiceDraftCommand(created.RowVersion + 5, "T", "D"), Actor, ct))).ErrorCode);
        Assert.Equal(
            "revision_not_found",
            (await Run(s => s.PublishAsync(created.Id, new PublishServiceCommand(created.RowVersion, Guid.NewGuid()), Actor, ct))).ErrorCode);
        Assert.Equal(
            ServiceOperationError.NotFound,
            (await Run(s => s.GetAsync(Guid.NewGuid(), ct))).Error);

        var list = Value(await Run(s => s.ListByDepartmentAsync(Department, ct)));
        Assert.Contains(list, item => item.Id == created.Id);
    }

    [Fact]
    public async Task Catalog_draft_and_publish_round_trip_in_order()
    {
        var ct = TestContext.Current.CancellationToken;
        var first = Value(await Run(s => s.CreateRootAsync(new CreateServiceRootCommand(Department, "cat-a", "A", "A.", 0), Actor, ct)));
        var second = Value(await Run(s => s.CreateRootAsync(new CreateServiceRootCommand(Department, "cat-b", "B", "B.", 1), Actor, ct)));

        Assert.Equal(ServiceOperationError.NotFound, (await Run(s => s.GetCatalogAsync(Department, ct))).Error);

        var draft = Value(await Run(s => s.SaveCatalogDraftAsync(Department, new SaveServiceCatalogDraftCommand(0, [second.Id, first.Id]), Actor, ct)));
        Assert.Equal([second.Id, first.Id], draft.ActiveDraft!.Entries.Select(entry => entry.ServiceId).ToArray());
        Assert.Null(draft.Published);

        var redraft = Value(await Run(s => s.SaveCatalogDraftAsync(Department, new SaveServiceCatalogDraftCommand(draft.RowVersion, [first.Id]), Actor, ct)));
        Assert.Single(redraft.ActiveDraft!.Entries);
        Assert.Equal(
            "version_conflict",
            (await Run(s => s.SaveCatalogDraftAsync(Department, new SaveServiceCatalogDraftCommand(draft.RowVersion, [first.Id]), Actor, ct))).ErrorCode);
        Assert.Equal(
            "invalid_service_ids",
            (await Run(s => s.SaveCatalogDraftAsync(Department, new SaveServiceCatalogDraftCommand(redraft.RowVersion, [first.Id, first.Id]), Actor, ct))).ErrorCode);
        Assert.Equal(
            "unknown_or_archived_service",
            (await Run(s => s.SaveCatalogDraftAsync(Department, new SaveServiceCatalogDraftCommand(redraft.RowVersion, [Guid.NewGuid()]), Actor, ct))).ErrorCode);

        var published = Value(await Run(s => s.PublishCatalogAsync(Department, new PublishServiceCatalogCommand(redraft.RowVersion, redraft.ActiveDraft.RevisionId), Actor, ct)));
        Assert.Equal(redraft.ActiveDraft.RevisionId, published.Published!.RevisionId);
    }

    [Fact]
    public void Only_the_ceo_or_the_matching_head_may_manage_a_department()
    {
        var other = Guid.NewGuid();

        Assert.True(ServiceManagementAccess.CanManageDepartment(Employee(("CEO", null)), Department));
        Assert.True(ServiceManagementAccess.CanManageDepartment(Employee(("HeadOfDepartment", Department)), Department));
        Assert.False(ServiceManagementAccess.CanManageDepartment(Employee(("HeadOfDepartment", other)), Department));
        Assert.False(ServiceManagementAccess.CanManageDepartment(Employee(("Administration", null)), Department));
        Assert.False(ServiceManagementAccess.CanManageDepartment(Employee(("Employee", null)), Department));
        Assert.False(ServiceManagementAccess.CanManageDepartment(Employee(("CEO", null), status: "Deactivated"), Department));
        Assert.True(ServiceManagementAccess.CanManageAnyDepartment(Employee(("HeadOfDepartment", other))));
        Assert.False(ServiceManagementAccess.CanManageAnyDepartment(Employee(("Employee", null))));
    }

    private static CurrentEmployeeAuthorizationContext Employee((string Code, Guid? Scope) role, string status = "Active") =>
        new(
            Guid.NewGuid(),
            status,
            null,
            [new ActiveRoleGrant(role.Code, role.Scope)],
            ImmutableArray<ActiveOrganizationalGroup>.Empty);

    private static T Value<T>(ServiceOperationResult<T> result)
    {
        Assert.True(result.Error == ServiceOperationError.None, $"{result.Error}: {result.ErrorCode}");
        return result.Value!;
    }

    /// <summary>Each call gets a fresh context, like a separate HTTP request.</summary>
    private async Task<ServiceOperationResult<T>> Run<T>(
        Func<IServiceManagementService, Task<ServiceOperationResult<T>>> operation)
    {
        await using var db = _testDatabase.CreateDbContext();
        return await operation(new EfServiceManagementService(db, TimeProvider.System));
    }
}
