using A.Square.PublicApi.Modules.CompanyContent.Application;
using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.CompanyContent.Infrastructure;
using A.Square.PublicApi.Persistence;
using A.Square.PublicApi.Persistence.ContentBaseline;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class GetSiteProfilePostgreSqlTests
{
    private const string DraftChecksum =
        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";

    private readonly PostgreSqlFixture _fixture;

    public GetSiteProfilePostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Query_returns_published_revision_values_blocks_and_catalog_contacts()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IGetSiteProfileQuery>();

        var result = await query.ExecuteAsync(CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(RedesignedContentBaselineManifest.CompanyName, result.Name);
        Assert.Equal(RedesignedContentBaselineManifest.CompanyTagline, result.Tagline);
        Assert.Equal(RedesignedContentBaselineManifest.CompanyDefinition, result.Definition);
        Assert.Equal(RedesignedContentBaselineManifest.CompanyStory, result.Story);
        Assert.Equal(RedesignedContentBaselineManifest.CompanyVision, result.Vision);
        Assert.Null(result.HomeHeroHeadline);
        Assert.Null(result.HomeHeroBody);

        Assert.Equal(
            RedesignedContentBaselineManifest.Values
                .Select(value => (value.Title, value.Description, value.DisplayOrder))
                .ToArray(),
            result.Values.Select(value => (value.Title, value.Description, value.DisplayOrder)).ToArray());

        Assert.Equal(
            RedesignedContentBaselineManifest.HomeBlocks
                .Select(block => (block.Kind, block.Title, block.Description, block.DisplayOrder))
                .ToArray(),
            result.HomeBlocks.Select(block => (block.Kind, block.Title, block.Description, block.DisplayOrder)).ToArray());

        Assert.Equal(2, result.ContactChannels.Count);
        Assert.Equal(RedesignedContentBaselineManifest.OfficialEmail, result.ContactChannels[0].Value);
        Assert.Equal(RedesignedContentBaselineManifest.InstagramHandle, result.ContactChannels[1].Value);
        Assert.Equal(0, result.ContactChannels[0].DisplayOrder);
        Assert.Equal(1, result.ContactChannels[1].DisplayOrder);
    }

    [Fact]
    public async Task Query_returns_null_when_only_unpublished_profile_exists()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var updated = await dbContext.Set<CompanyProfile>()
            .Where(profile => profile.Id == CompanyProfileSeedData.PublishedProfileId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(profile => profile.IsPublished, false),
                CancellationToken.None);
        Assert.Equal(1, updated);

        var query = scope.ServiceProvider.GetRequiredService<IGetSiteProfileQuery>();
        var result = await query.ExecuteAsync(CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Query_ignores_legacy_values_json_and_root_name()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var updated = await dbContext.Set<CompanyProfile>()
            .Where(profile => profile.Id == CompanyProfileSeedData.PublishedProfileId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(profile => profile.ValuesJson, (string?)null)
                    .SetProperty(profile => profile.Name, "ROOT NAME MUST NOT APPEAR"),
                CancellationToken.None);
        Assert.Equal(1, updated);

        var query = scope.ServiceProvider.GetRequiredService<IGetSiteProfileQuery>();
        var result = await query.ExecuteAsync(CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(RedesignedContentBaselineManifest.CompanyName, result.Name);
        Assert.Equal(6, result.Values.Count);
        Assert.DoesNotContain(result.Values, value => value.Title == "ROOT NAME MUST NOT APPEAR");
    }

    [Fact]
    public async Task Query_does_not_return_a_newer_unlinked_draft_revision()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var draftRevisionId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01");
        dbContext.Set<CompanyProfileRevision>().Add(new CompanyProfileRevision
        {
            Id = draftRevisionId,
            CompanyProfileId = CompanyProfileSeedData.PublishedProfileId,
            SchemaVersion = 1,
            ContentChecksum = DraftChecksum,
            Name = "DRAFT NAME MUST NOT APPEAR",
            Tagline = "DRAFT TAGLINE MUST NOT APPEAR",
            Definition = RedesignedContentBaselineManifest.CompanyDefinition,
            Story = RedesignedContentBaselineManifest.CompanyStory,
            Vision = RedesignedContentBaselineManifest.CompanyVision,
            HomeHeroHeadline = "DRAFT HEADLINE MUST NOT APPEAR",
            HomeHeroBody = "DRAFT BODY MUST NOT APPEAR",
            CreatedAt = RedesignedContentBaselineManifest.SeedTimestamp,
        });
        await dbContext.SaveChangesAsync(CancellationToken.None);

        var pointerUpdated = await dbContext.Set<CompanyProfile>()
            .Where(profile => profile.Id == CompanyProfileSeedData.PublishedProfileId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(profile => profile.ActiveDraftRevisionId, draftRevisionId),
                CancellationToken.None);
        Assert.Equal(1, pointerUpdated);

        var query = scope.ServiceProvider.GetRequiredService<IGetSiteProfileQuery>();
        var result = await query.ExecuteAsync(CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(RedesignedContentBaselineManifest.CompanyName, result.Name);
        Assert.Equal(RedesignedContentBaselineManifest.CompanyTagline, result.Tagline);
        Assert.Null(result.HomeHeroHeadline);
        Assert.DoesNotContain("DRAFT", result.Name, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Query_excludes_unpublished_catalog_members()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await TestContactChannelData.UnpublishAllAsync(dbContext);

        var query = scope.ServiceProvider.GetRequiredService<IGetSiteProfileQuery>();
        var result = await query.ExecuteAsync(CancellationToken.None);

        Assert.NotNull(result);
        Assert.Empty(result.ContactChannels);
    }

    [Fact]
    public async Task Query_propagates_cancellation()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IGetSiteProfileQuery>();

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => query.ExecuteAsync(cancellation.Token));
    }
}
