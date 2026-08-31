using System.Net;
using A.Square.InternalApi.Modules.ContentGovernance.Application;
using A.Square.PublicApi.Modules.CompanyContent.Application;
using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.ContentGovernance.Domain;
using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace A.Square.InternalApi.IntegrationTests;

[Collection(InternalPostgreSqlCollection.Name)]
public sealed class ContentManagementPostgreSqlTests(InternalPostgreSqlFixture fixture)
{
    private static readonly ContentActorContext Actor = new(
        Guid.Parse("71000000-0000-0000-0000-000000000001"),
        Guid.Parse("72000000-0000-0000-0000-000000000001"),
        Guid.Parse("73000000-0000-0000-0000-000000000001"));

    [Fact]
    public async Task Site_draft_is_isolated_then_publish_atomically_changes_public_projection()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(
            fixture.Container.GetConnectionString());
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IContentManagementService>();
        var publicQuery = scope.ServiceProvider.GetRequiredService<IGetSiteProfileQuery>();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var initial = (await service.GetSiteAsync(CancellationToken.None)).Value!;
        var initialPublic = await publicQuery.ExecuteAsync(CancellationToken.None);
        var draftCommand = DraftFrom(initial.Published!, "<script>alert('stored')</script>") with
        {
            ExpectedVersion = initial.RowVersion,
        };

        var saved = await service.SaveSiteDraftAsync(draftCommand, Actor, CancellationToken.None);

        Assert.Equal(ContentOperationError.None, saved.Error);
        Assert.Equal(initial.RowVersion + 1, saved.Value!.RowVersion);
        Assert.NotEqual(initial.Published!.RevisionId, saved.Value.ActiveDraft!.RevisionId);
        Assert.Equal(initialPublic!.Tagline, (await publicQuery.ExecuteAsync(CancellationToken.None))!.Tagline);
        Assert.Equal(
            ContentOperationError.Conflict,
            (await service.SaveSiteDraftAsync(draftCommand, Actor, CancellationToken.None)).Error);

        var published = await service.PublishSiteAsync(
            new PublishContentCommand(saved.Value.ActiveDraft.RevisionId, saved.Value.RowVersion),
            Actor,
            CancellationToken.None);

        Assert.Equal(ContentOperationError.None, published.Error);
        Assert.Equal("<script>alert('stored')</script>", (await publicQuery.ExecuteAsync(CancellationToken.None))!.Tagline);
        var root = await dbContext.Set<CompanyProfile>().AsNoTracking().SingleAsync();
        var publicationEvent = await dbContext.Set<CompanyProfilePublicationEvent>()
            .AsNoTracking()
            .SingleAsync(item => item.Id == root.PublishedEventId);
        var audit = await dbContext.Set<ContentAuthorizationAuditEvent>()
            .AsNoTracking()
            .SingleAsync(item => item.Action == "Publish" && item.RevisionId == root.PublishedRevisionId);
        Assert.Equal(Actor.TenantId, publicationEvent.EntraTenantId);
        Assert.Equal(Actor.ObjectId, publicationEvent.ActorObjectId);
        Assert.Equal(Actor.CorrelationId, publicationEvent.CorrelationId);
        Assert.Equal(Actor.ObjectId, audit.ActorObjectId);

        var history = await service.GetSiteHistoryAsync(1, 25, CancellationToken.None);
        var publishedHistory = Assert.Single(
            history.Value!.Items,
            item => item.RevisionId == root.PublishedRevisionId);
        Assert.Equal(publicationEvent.Id, publishedHistory.PublicationEventId);
        Assert.Equal(Actor.TenantId, publishedHistory.PublishedByTenantId);
        Assert.Equal(Actor.ObjectId, publishedHistory.PublishedByObjectId);

        using var response = await harness.Client.GetAsync("/api/v1/content/site");
        var json = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\\u003Cscript", json, StringComparison.Ordinal);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());

        using var excessivePageResponse = await harness.Client.GetAsync(
            "/api/v1/content/site/history?page=2147483647&pageSize=100");
        Assert.Equal(HttpStatusCode.BadRequest, excessivePageResponse.StatusCode);
    }

    [Fact]
    public async Task Restore_copies_history_and_immutable_rows_reject_update_with_ASQ01()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(
            fixture.Container.GetConnectionString());
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IContentManagementService>();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var initial = (await service.GetSiteAsync(CancellationToken.None)).Value!;
        var historicalId = initial.Published!.RevisionId;

        var restored = await service.RestoreSiteDraftAsync(
            new RestoreContentCommand(historicalId, initial.RowVersion),
            Actor,
            CancellationToken.None);

        Assert.Equal(ContentOperationError.None, restored.Error);
        Assert.NotEqual(historicalId, restored.Value!.ActiveDraft!.RevisionId);
        Assert.Equal(initial.Published.Tagline, restored.Value.ActiveDraft.Tagline);
        var restoreAudit = await dbContext.Set<ContentAuthorizationAuditEvent>()
            .AsNoTracking()
            .SingleAsync(item => item.Action == "Restore");
        Assert.Equal(restored.Value.ActiveDraft.RevisionId, restoreAudit.RevisionId);

        var exception = await Assert.ThrowsAsync<PostgresException>(() =>
            dbContext.Database.ExecuteSqlRawAsync(
                "UPDATE company_profile_revisions SET tagline = 'mutated' WHERE id = {0}",
                historicalId));
        Assert.Equal("ASQ01", exception.SqlState);
    }

    [Fact]
    public async Task Concurrent_site_saves_allow_one_writer_and_reject_the_other()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(
            fixture.Container.GetConnectionString());
        long version;
        SiteRevisionDto published;
        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var current = (await scope.ServiceProvider.GetRequiredService<IContentManagementService>()
                .GetSiteAsync(CancellationToken.None)).Value!;
            version = current.RowVersion;
            published = current.Published!;
        }

        async Task<ContentOperationError> SaveAsync(string tagline)
        {
            await using var scope = harness.Factory.Services.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<IContentManagementService>();
            return (await service.SaveSiteDraftAsync(
                DraftFrom(published, tagline) with { ExpectedVersion = version },
                Actor with { CorrelationId = Guid.NewGuid() },
                CancellationToken.None)).Error;
        }

        var outcomes = await Task.WhenAll(SaveAsync("Editor one"), SaveAsync("Editor two"));

        Assert.Single(outcomes, outcome => outcome == ContentOperationError.None);
        Assert.Single(outcomes, outcome => outcome == ContentOperationError.Conflict);
    }

    [Fact]
    public async Task Department_draft_does_not_leak_and_publish_preserves_stable_route_identity()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(
            fixture.Container.GetConnectionString());
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IContentManagementService>();
        var publicQuery = scope.ServiceProvider.GetRequiredService<IGetDepartmentBySlugQuery>();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var root = await dbContext.Set<Department>()
            .AsNoTracking()
            .SingleAsync(item => item.Slug == "it-solutions");
        var current = (await service.GetDepartmentAsync(root.Id, CancellationToken.None)).Value!;
        var original = await publicQuery.ExecuteAsync(root.Slug, CancellationToken.None);
        var revision = current.Published!;
        var command = new SaveDepartmentDraftCommand(
            current.RowVersion,
            "Draft department name",
            revision.Summary,
            revision.Description,
            revision.Tagline,
            revision.ShortDescription,
            revision.ListingTitle,
            revision.ListingBody,
            revision.LeadershipParagraph,
            revision.Features);

        var saved = await service.SaveDepartmentDraftAsync(root.Id, command, Actor, CancellationToken.None);
        Assert.Equal(original!.Name, (await publicQuery.ExecuteAsync(root.Slug, CancellationToken.None))!.Name);

        var published = await service.PublishDepartmentAsync(
            root.Id,
            new PublishContentCommand(saved.Value!.ActiveDraft!.RevisionId, saved.Value.RowVersion),
            Actor,
            CancellationToken.None);

        Assert.Equal(ContentOperationError.None, published.Error);
        Assert.Equal("Draft department name", (await publicQuery.ExecuteAsync(root.Slug, CancellationToken.None))!.Name);
        var unchangedRoot = await dbContext.Set<Department>().AsNoTracking().SingleAsync(item => item.Id == root.Id);
        Assert.Equal("it-solutions", unchangedRoot.Slug);
        Assert.Equal("it", unchangedRoot.PublicRouteKey);

        var unpublished = await service.UnpublishDepartmentAsync(
            root.Id,
            new UnpublishContentCommand(published.Value!.RowVersion),
            Actor with { CorrelationId = Guid.NewGuid() },
            CancellationToken.None);

        Assert.Equal(ContentOperationError.None, unpublished.Error);
        Assert.Null(await publicQuery.ExecuteAsync(root.Slug, CancellationToken.None));
        Assert.Null(unpublished.Value!.Published);
    }

    [Fact]
    public async Task Catalog_publish_rejects_unapproved_order_and_accepts_locked_order()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(
            fixture.Container.GetConnectionString());
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IContentManagementService>();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        var bySlug = await dbContext.Set<Department>()
            .AsNoTracking()
            .ToDictionaryAsync(item => item.Slug, item => item.Id);
        var current = (await service.GetCatalogAsync(
            ContentCatalogKind.Departments,
            CancellationToken.None)).Value!;
        var unapproved = new[]
        {
            bySlug["marketing"],
            bySlug["it-solutions"],
            bySlug["event-coordination"],
        };
        var draft = await service.SaveCatalogDraftAsync(
            ContentCatalogKind.Departments,
            new SaveCatalogDraftCommand(current.RowVersion, unapproved),
            Actor,
            CancellationToken.None);

        var rejected = await service.PublishCatalogAsync(
            ContentCatalogKind.Departments,
            new PublishContentCommand(draft.Value!.ActiveDraft!.RevisionId, draft.Value.RowVersion),
            Actor,
            CancellationToken.None);
        Assert.Equal(ContentOperationError.Validation, rejected.Error);

        var approved = new[]
        {
            bySlug["it-solutions"],
            bySlug["marketing"],
            bySlug["event-coordination"],
        };
        var approvedDraft = await service.SaveCatalogDraftAsync(
            ContentCatalogKind.Departments,
            new SaveCatalogDraftCommand(draft.Value.RowVersion, approved),
            Actor with { CorrelationId = Guid.NewGuid() },
            CancellationToken.None);
        var published = await service.PublishCatalogAsync(
            ContentCatalogKind.Departments,
            new PublishContentCommand(
                approvedDraft.Value!.ActiveDraft!.RevisionId,
                approvedDraft.Value.RowVersion),
            Actor with { CorrelationId = Guid.NewGuid() },
            CancellationToken.None);
        Assert.Equal(ContentOperationError.None, published.Error);
    }

    [Fact]
    public async Task Missing_content_readiness_fails_mutations_closed()
    {
        await using var harness = await InternalPostgreSqlHarness.CreateAsync(
            fixture.Container.GetConnectionString(),
            contentMutationsReady: false);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IContentManagementService>();
        var current = (await service.GetSiteAsync(CancellationToken.None)).Value!;

        var result = await service.SaveSiteDraftAsync(
            DraftFrom(current.Published!, "Blocked") with { ExpectedVersion = current.RowVersion },
            Actor,
            CancellationToken.None);

        Assert.Equal(ContentOperationError.DependencyUnavailable, result.Error);
    }

    private static SaveSiteDraftCommand DraftFrom(SiteRevisionDto revision, string tagline) => new(
        0,
        revision.Name,
        tagline,
        revision.Definition,
        revision.Story,
        revision.Vision,
        revision.HomeHeroHeadline,
        revision.HomeHeroBody,
        revision.HomeBlocks,
        revision.Values);
}
