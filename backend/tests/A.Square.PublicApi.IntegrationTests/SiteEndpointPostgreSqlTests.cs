using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.CompanyContent.Infrastructure;
using A.Square.PublicApi.Persistence;
using A.Square.PublicApi.Persistence.ContentBaseline;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class SiteEndpointPostgreSqlTests
{
    private const string SitePath = "/api/v1/site";

    private static readonly string[] ForbiddenFields =
    [
        "id",
        "isPublished",
        "createdAt",
        "updatedAt",
        "valuesJson",
        "iconName",
        "color",
        "accentBg",
        "features",
        "stats",
        "companyProfileId",
        "mission",
        "publishedRevisionId",
        "publishedEventId",
        "activeDraftRevisionId",
        "contentChecksum",
        "actorKind",
        "entraTenantId",
        "actorObjectId",
        "systemActorCode",
        "baselineId",
        "correlationId",
    ];

    private static readonly string[] PublicSitePropertyNames =
    [
        "name",
        "tagline",
        "definition",
        "story",
        "vision",
        "homeHeroHeadline",
        "homeHeroBody",
        "values",
        "homeBlocks",
        "contactChannels",
    ];

    private static readonly string[] PublicValuePropertyNames =
    [
        "title",
        "description",
        "displayOrder",
    ];

    private static readonly string[] PublicHomeBlockPropertyNames =
    [
        "kind",
        "title",
        "description",
        "displayOrder",
    ];

    private static readonly string[] PublicContactPropertyNames =
    [
        "channelType",
        "label",
        "value",
        "url",
        "displayOrder",
    ];

    private readonly PostgreSqlFixture _fixture;

    public SiteEndpointPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Site_endpoint_returns_exact_published_revision_contract_and_cache_policy()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync(SitePath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        PublicReadCacheAssert.SharedMaxAge(response.Headers.CacheControl, TimeSpan.FromSeconds(60));

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        AssertExactProperties(payload, PublicSitePropertyNames);
        AssertDoesNotExposeInternalOrPresentationFields(payload);
        Assert.False(payload.TryGetProperty("mission", out _));

        Assert.Equal(RedesignedContentBaselineManifest.CompanyName, payload.GetProperty("name").GetString());
        Assert.Equal(RedesignedContentBaselineManifest.CompanyTagline, payload.GetProperty("tagline").GetString());
        Assert.Equal(RedesignedContentBaselineManifest.CompanyDefinition, payload.GetProperty("definition").GetString());
        Assert.Equal(RedesignedContentBaselineManifest.CompanyStory, payload.GetProperty("story").GetString());
        Assert.Equal(RedesignedContentBaselineManifest.CompanyVision, payload.GetProperty("vision").GetString());
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("homeHeroHeadline").ValueKind);
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("homeHeroBody").ValueKind);

        var values = payload.GetProperty("values");
        Assert.Equal(JsonValueKind.Array, values.ValueKind);
        Assert.Equal(RedesignedContentBaselineManifest.Values.Length, values.GetArrayLength());
        Assert.Equal(
            RedesignedContentBaselineManifest.Values
                .Select(value => (value.Title, value.Description, value.DisplayOrder))
                .ToArray(),
            values.EnumerateArray()
                .Select(value => (
                    value.GetProperty("title").GetString()!,
                    value.GetProperty("description").GetString()!,
                    value.GetProperty("displayOrder").GetInt32()))
                .ToArray());

        foreach (var value in values.EnumerateArray())
        {
            AssertExactProperties(value, PublicValuePropertyNames);
            AssertDoesNotExposeInternalOrPresentationFields(value);
        }

        var homeBlocks = payload.GetProperty("homeBlocks");
        Assert.Equal(JsonValueKind.Array, homeBlocks.ValueKind);
        Assert.Equal(RedesignedContentBaselineManifest.HomeBlocks.Length, homeBlocks.GetArrayLength());
        Assert.Equal(
            RedesignedContentBaselineManifest.HomeBlocks
                .Select(block => (block.Kind, block.Title, block.Description, block.DisplayOrder))
                .ToArray(),
            homeBlocks.EnumerateArray()
                .Select(block => (
                    block.GetProperty("kind").GetString()!,
                    block.GetProperty("title").GetString()!,
                    block.GetProperty("description").GetString()!,
                    block.GetProperty("displayOrder").GetInt32()))
                .ToArray());

        foreach (var block in homeBlocks.EnumerateArray())
        {
            AssertExactProperties(block, PublicHomeBlockPropertyNames);
            AssertDoesNotExposeInternalOrPresentationFields(block);
        }

        var contactChannels = payload.GetProperty("contactChannels");
        Assert.Equal(JsonValueKind.Array, contactChannels.ValueKind);
        Assert.Equal(2, contactChannels.GetArrayLength());
        Assert.Equal(
            new[]
            {
                (ContactChannelTypes.Email, "Email", RedesignedContentBaselineManifest.OfficialEmail, RedesignedContentBaselineManifest.OfficialEmailMailto, 0),
                (ContactChannelTypes.Social, "Instagram", RedesignedContentBaselineManifest.InstagramHandle, RedesignedContentBaselineManifest.InstagramUrl, 1),
            },
            contactChannels.EnumerateArray()
                .Select(channel => (
                    channel.GetProperty("channelType").GetString()!,
                    channel.GetProperty("label").GetString()!,
                    channel.GetProperty("value").GetString()!,
                    channel.GetProperty("url").GetString()!,
                    channel.GetProperty("displayOrder").GetInt32()))
                .ToArray());

        foreach (var channel in contactChannels.EnumerateArray())
        {
            AssertExactProperties(channel, PublicContactPropertyNames);
            AssertDoesNotExposeInternalOrPresentationFields(channel);
        }

        var body = payload.GetRawText();
        Assert.DoesNotContain("linkedin", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("it-department@asquare.org", body, StringComparison.Ordinal);
        Assert.DoesNotContain("a-square.com", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Irbid", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Site_endpoint_excludes_root_channels_that_are_not_in_the_published_catalog()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            dbContext.Set<ContactChannel>().Add(
                TestContactChannelData.Create(
                    Guid.Parse("77777777-7777-7777-7777-777777777701"),
                    "tmp-leaked-phone",
                    ContactChannelTypes.Phone,
                    "Phone Leak",
                    "http-test-only-catalog-excluded-phone",
                    null,
                    true,
                    0));
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }

        using var response = await harness.Client.GetAsync(SitePath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PublicReadCacheAssert.SharedMaxAge(response.Headers.CacheControl, TimeSpan.FromSeconds(60));
        Assert.False(body.Contains("http-test-only-catalog-excluded-phone", StringComparison.Ordinal));
        Assert.False(body.Contains("Phone Leak", StringComparison.Ordinal));

        using var document = JsonDocument.Parse(body);
        var contactChannels = document.RootElement.GetProperty("contactChannels");
        Assert.Equal(2, contactChannels.GetArrayLength());
        Assert.Equal(
            RedesignedContentBaselineManifest.OfficialEmail,
            contactChannels[0].GetProperty("value").GetString());
        Assert.Equal(
            RedesignedContentBaselineManifest.InstagramHandle,
            contactChannels[1].GetProperty("value").GetString());
    }

    [Fact]
    public async Task Site_endpoint_does_not_empty_values_when_legacy_values_json_is_null()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            var updated = await dbContext.Set<CompanyProfile>()
                .Where(profile => profile.Id == CompanyProfileSeedData.PublishedProfileId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(profile => profile.ValuesJson, (string?)null),
                    CancellationToken.None);
            Assert.Equal(1, updated);
        }

        using var response = await harness.Client.GetAsync(SitePath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        PublicReadCacheAssert.SharedMaxAge(response.Headers.CacheControl, TimeSpan.FromSeconds(60));

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(6, payload.GetProperty("values").GetArrayLength());
        Assert.Equal(2, payload.GetProperty("contactChannels").GetArrayLength());
    }

    [Fact]
    public async Task Site_endpoint_returns_safe_not_found_when_profile_is_unpublished()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            var updated = await dbContext.Set<CompanyProfile>()
                .Where(profile => profile.Id == CompanyProfileSeedData.PublishedProfileId)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(profile => profile.IsPublished, false),
                    CancellationToken.None);
            Assert.Equal(1, updated);
        }

        using var response = await harness.Client.GetAsync(SitePath);
        await AssertSafeNotFoundAsync(response);
    }

    [Fact]
    public async Task Site_endpoint_returns_safe_not_found_when_profile_is_archived()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            var updated = await dbContext.Set<CompanyProfile>()
                .Where(profile => profile.Id == CompanyProfileSeedData.PublishedProfileId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(profile => profile.IsPublished, false)
                        .SetProperty(profile => profile.IsArchived, true),
                    CancellationToken.None);
            Assert.Equal(1, updated);
        }

        using var response = await harness.Client.GetAsync(SitePath);
        await AssertSafeNotFoundAsync(response);
    }

    private static async Task AssertSafeNotFoundAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertProblemJson(response.Content.Headers.ContentType);

        Assert.NotNull(response.Headers.CacheControl);
        Assert.True(response.Headers.CacheControl.NoStore);
        Assert.False(response.Headers.CacheControl.Public);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        Assert.Equal("ASQ-NOT-FOUND", root.GetProperty("errorCode").GetString());

        var traceId = root.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));

        AssertNoDetail(root);
        Assert.False(body.Contains("stack", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("exception", StringComparison.OrdinalIgnoreCase));

        Assert.False(body.Contains(RedesignedContentBaselineManifest.CompanyName, StringComparison.Ordinal));
        Assert.False(body.Contains(RedesignedContentBaselineManifest.CompanyTagline, StringComparison.Ordinal));
        Assert.False(body.Contains(RedesignedContentBaselineManifest.MissionTitle, StringComparison.Ordinal));
        Assert.False(body.Contains("isPublished", StringComparison.Ordinal));
        Assert.False(body.Contains("valuesJson", StringComparison.Ordinal));
    }

    private static void AssertExactProperties(JsonElement element, params string[] expectedNames)
    {
        Assert.Equal(JsonValueKind.Object, element.ValueKind);

        var actualNames = element.EnumerateObject()
            .Select(property => property.Name)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(expectedNames.Length, actualNames.Count);
        Assert.True(actualNames.SetEquals(expectedNames));
    }

    private static void AssertDoesNotExposeInternalOrPresentationFields(JsonElement element)
    {
        foreach (var field in ForbiddenFields)
        {
            Assert.False(element.TryGetProperty(field, out _));
        }
    }

    private static void AssertProblemJson(MediaTypeHeaderValue? contentType)
    {
        Assert.NotNull(contentType);
        Assert.Equal("application/problem+json", contentType.MediaType);
    }

    private static void AssertNoDetail(JsonElement root)
    {
        if (root.TryGetProperty("detail", out var detail))
        {
            Assert.True(
                detail.ValueKind is JsonValueKind.Null
                    || (detail.ValueKind is JsonValueKind.String
                        && string.IsNullOrWhiteSpace(detail.GetString())));
        }
    }
}
