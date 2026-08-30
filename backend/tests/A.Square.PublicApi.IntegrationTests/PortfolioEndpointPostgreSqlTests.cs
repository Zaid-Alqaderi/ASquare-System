using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Portfolio.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class PortfolioEndpointPostgreSqlTests
{
    private static readonly string[] ForbiddenFields =
    [
        "id",
        "departmentId",
        "isPublished",
        "displayOrder",
        "createdAt",
        "updatedAt",
        "clientName",
        "status",
        "technologies",
        "tags",
        "metrics",
        "media",
        "storageKey",
        "mediaType",
        "altText",
        "iconName",
        "color",
        "accentBg",
    ];

    private static readonly string[] PublicPagePropertyNames =
    [
        "items",
        "page",
        "pageSize",
        "totalCount",
        "totalPages",
    ];

    private static readonly string[] PublicItemPropertyNames =
    [
        "title",
        "summary",
        "details",
        "externalUrl",
        "completedOn",
        "isFeatured",
        "departmentSlug",
        "departmentName",
    ];

    private readonly PostgreSqlFixture _fixture;

    public PortfolioEndpointPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Portfolio_endpoint_returns_empty_page_for_zero_production_seed_with_cache_policy()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync("/api/v1/portfolio");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertPublicFiveMinuteCache(response.Headers.CacheControl);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        AssertExactProperties(payload, PublicPagePropertyNames);
        Assert.Equal(JsonValueKind.Array, payload.GetProperty("items").ValueKind);
        Assert.Equal(0, payload.GetProperty("items").GetArrayLength());
        Assert.Equal(1, payload.GetProperty("page").GetInt32());
        Assert.Equal(12, payload.GetProperty("pageSize").GetInt32());
        Assert.Equal(0, payload.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, payload.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Portfolio_endpoint_returns_published_items_hides_unpublished_and_projects_optional_nulls()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await SeedVisibilityFixtureAsync(harness);

        using var response = await harness.Client.GetAsync("/api/v1/portfolio");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertPublicFiveMinuteCache(response.Headers.CacheControl);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        AssertExactProperties(payload, PublicPagePropertyNames);

        var items = payload.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal(2, payload.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, payload.GetProperty("totalPages").GetInt32());

        Assert.Equal(
            new[] { "Alpha Visible", "Beta Visible" },
            items.EnumerateArray().Select(item => item.GetProperty("title").GetString()).ToArray());

        foreach (var item in items.EnumerateArray())
        {
            AssertExactProperties(item, PublicItemPropertyNames);
            AssertDoesNotExposeInternalOrPresentationFields(item);
        }

        var alpha = items[0];
        Assert.Equal("Alpha summary", alpha.GetProperty("summary").GetString());
        Assert.Equal("Alpha details", alpha.GetProperty("details").GetString());
        Assert.Equal(JsonValueKind.Null, alpha.GetProperty("externalUrl").ValueKind);
        Assert.Equal(JsonValueKind.Null, alpha.GetProperty("completedOn").ValueKind);
        Assert.False(alpha.GetProperty("isFeatured").GetBoolean());
        Assert.Equal("it-solutions", alpha.GetProperty("departmentSlug").GetString());
        Assert.Equal("IT Solutions", alpha.GetProperty("departmentName").GetString());

        var beta = items[1];
        Assert.Equal("https://example.com/beta", beta.GetProperty("externalUrl").GetString());
        Assert.Equal("2026-03-01", beta.GetProperty("completedOn").GetString());
        Assert.True(beta.GetProperty("isFeatured").GetBoolean());
        Assert.Equal("marketing", beta.GetProperty("departmentSlug").GetString());
        Assert.Equal("Marketing", beta.GetProperty("departmentName").GetString());

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Hidden Unpublished", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden Parent", body, StringComparison.Ordinal);
        Assert.DoesNotContain("storageKey", body, StringComparison.Ordinal);
        Assert.DoesNotContain("test/hidden-media.png", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Portfolio_endpoint_filters_by_department_and_featured()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await SeedVisibilityFixtureAsync(harness);

        using var departmentResponse = await harness.Client.GetAsync(
            "/api/v1/portfolio?department=marketing");
        Assert.Equal(HttpStatusCode.OK, departmentResponse.StatusCode);
        var departmentPayload = await departmentResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, departmentPayload.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            "Beta Visible",
            departmentPayload.GetProperty("items")[0].GetProperty("title").GetString());

        using var featuredTrueResponse = await harness.Client.GetAsync(
            "/api/v1/portfolio?featured=true");
        var featuredTruePayload = await featuredTrueResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, featuredTruePayload.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            "Beta Visible",
            featuredTruePayload.GetProperty("items")[0].GetProperty("title").GetString());

        using var featuredFalseResponse = await harness.Client.GetAsync(
            "/api/v1/portfolio?featured=false");
        var featuredFalsePayload = await featuredFalseResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, featuredFalsePayload.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            "Alpha Visible",
            featuredFalsePayload.GetProperty("items")[0].GetProperty("title").GetString());

        using var emptyMatchResponse = await harness.Client.GetAsync(
            "/api/v1/portfolio?department=it-solutions&featured=true");
        Assert.Equal(HttpStatusCode.OK, emptyMatchResponse.StatusCode);
        AssertPublicFiveMinuteCache(emptyMatchResponse.Headers.CacheControl);
        var emptyMatchPayload = await emptyMatchResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, emptyMatchPayload.GetProperty("items").GetArrayLength());
        Assert.Equal(0, emptyMatchPayload.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, emptyMatchPayload.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Portfolio_endpoint_applies_deterministic_ordering_and_pagination_metadata()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await SeedOrderingFixtureAsync(harness);

        using var firstPageResponse = await harness.Client.GetAsync(
            "/api/v1/portfolio?page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, firstPageResponse.StatusCode);
        var firstPage = await firstPageResponse.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(1, firstPage.GetProperty("page").GetInt32());
        Assert.Equal(2, firstPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(5, firstPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(3, firstPage.GetProperty("totalPages").GetInt32());

        // Identical title/department/display_order: internal ID is the final tie-breaker.
        Assert.Equal(
            new[] { ("Order A", "early-id"), ("Order A", "late-id") },
            firstPage.GetProperty("items").EnumerateArray()
                .Select(item => (
                    item.GetProperty("title").GetString()!,
                    item.GetProperty("summary").GetString()!))
                .ToArray());

        using var secondPageResponse = await harness.Client.GetAsync(
            "/api/v1/portfolio?page=2&pageSize=2");
        var secondPage = await secondPageResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            new[] { "Order B1", "Order C1" },
            secondPage.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("title").GetString())
                .ToArray());

        using var beyondPageResponse = await harness.Client.GetAsync(
            "/api/v1/portfolio?page=9&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, beyondPageResponse.StatusCode);
        AssertPublicFiveMinuteCache(beyondPageResponse.Headers.CacheControl);
        var beyondPage = await beyondPageResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, beyondPage.GetProperty("items").GetArrayLength());
        Assert.Equal(9, beyondPage.GetProperty("page").GetInt32());
        Assert.Equal(2, beyondPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(5, beyondPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(3, beyondPage.GetProperty("totalPages").GetInt32());

        // Large page values must not overflow Skip; treat as beyond-last-page empty success.
        using var overflowPageResponse = await harness.Client.GetAsync(
            "/api/v1/portfolio?page=2147483647&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, overflowPageResponse.StatusCode);
        AssertPublicFiveMinuteCache(overflowPageResponse.Headers.CacheControl);
        var overflowPage = await overflowPageResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, overflowPage.GetProperty("items").GetArrayLength());
        Assert.Equal(2147483647, overflowPage.GetProperty("page").GetInt32());
        Assert.Equal(50, overflowPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(5, overflowPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, overflowPage.GetProperty("totalPages").GetInt32());
    }

    [Theory]
    [InlineData("does-not-exist-department")]
    [InlineData(TestDepartmentData.UnpublishedSlug)]
    [InlineData("it")]
    [InlineData("event-planning")]
    [InlineData("IT-SOLUTIONS")]
    public async Task Portfolio_endpoint_returns_safe_not_found_for_invalid_department_filters(
        string departmentSlug)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            await TestDepartmentData.AddUnpublishedAsync(dbContext);
        }

        var requestPath = $"/api/v1/portfolio?department={departmentSlug}";
        using var response = await harness.Client.GetAsync(requestPath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertProblemJson(response.Content.Headers.ContentType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal("ASQ-NOT-FOUND", root.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));
        AssertNoDetail(root);
        Assert.DoesNotContain(departmentSlug, GetStringValues(root), StringComparer.Ordinal);
    }

    [Theory]
    [InlineData("/api/v1/portfolio?department=")]
    [InlineData("/api/v1/portfolio?department=%20%20%20")]
    [InlineData("/api/v1/portfolio?department=REJECTED-FIRST&department=REJECTED-SECOND")]
    [InlineData("/api/v1/portfolio?featured=")]
    [InlineData("/api/v1/portfolio?featured=%20")]
    [InlineData("/api/v1/portfolio?featured=maybe")]
    [InlineData("/api/v1/portfolio?featured=1")]
    [InlineData("/api/v1/portfolio?featured=True")]
    [InlineData("/api/v1/portfolio?featured=FALSE")]
    [InlineData("/api/v1/portfolio?featured=true&featured=false")]
    [InlineData("/api/v1/portfolio?page=")]
    [InlineData("/api/v1/portfolio?page=0")]
    [InlineData("/api/v1/portfolio?page=-1")]
    [InlineData("/api/v1/portfolio?page=%201")]
    [InlineData("/api/v1/portfolio?page=%2B1")]
    [InlineData("/api/v1/portfolio?page=abc")]
    [InlineData("/api/v1/portfolio?page=1&page=2")]
    [InlineData("/api/v1/portfolio?pageSize=")]
    [InlineData("/api/v1/portfolio?pageSize=0")]
    [InlineData("/api/v1/portfolio?pageSize=51")]
    [InlineData("/api/v1/portfolio?pageSize=abc")]
    [InlineData("/api/v1/portfolio?pageSize=12&pageSize=12")]
    public async Task Portfolio_endpoint_returns_safe_validation_for_malformed_filters(
        string requestPath)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync(requestPath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertProblemJson(response.Content.Headers.ContentType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal("ASQ-VALIDATION", root.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));
        Assert.Equal(JsonValueKind.Object, root.GetProperty("errors").ValueKind);
        AssertNoDetail(root);
        Assert.DoesNotContain("REJECTED-FIRST", GetStringValues(root), StringComparer.Ordinal);
        Assert.DoesNotContain("REJECTED-SECOND", GetStringValues(root), StringComparer.Ordinal);
    }

    private static async Task SeedVisibilityFixtureAsync(MigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await TestDepartmentData.UnpublishHiddenParentAsync(dbContext);

        var publishedAlphaId = Guid.Parse("88888888-8888-8888-8888-888888888801");
        var publishedBetaId = Guid.Parse("88888888-8888-8888-8888-888888888802");
        var unpublishedItemId = Guid.Parse("88888888-8888-8888-8888-888888888803");
        var unpublishedParentItemId = Guid.Parse("88888888-8888-8888-8888-888888888804");
        var mediaId = Guid.Parse("88888888-8888-8888-8888-888888888811");

        dbContext.Set<PortfolioItem>().AddRange(
            new PortfolioItem
            {
                Id = publishedAlphaId,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Alpha Visible",
                Summary = "Alpha summary",
                Details = "Alpha details",
                ExternalUrl = null,
                CompletedOn = null,
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new PortfolioItem
            {
                Id = publishedBetaId,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Beta Visible",
                Summary = "Beta summary",
                Details = "Beta details",
                ExternalUrl = "https://example.com/beta",
                CompletedOn = new DateOnly(2026, 3, 1),
                IsFeatured = true,
                IsPublished = true,
                DisplayOrder = 2,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new PortfolioItem
            {
                Id = unpublishedItemId,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Hidden Unpublished",
                Summary = "Hidden summary",
                Details = "Hidden details",
                IsFeatured = true,
                IsPublished = false,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new PortfolioItem
            {
                Id = unpublishedParentItemId,
                DepartmentId = TestDepartmentData.HiddenParentDepartmentId,
                Title = "Hidden Parent",
                Summary = "Hidden parent summary",
                Details = "Hidden parent details",
                IsFeatured = true,
                IsPublished = true,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });

        dbContext.Set<PortfolioMedia>().Add(
            new PortfolioMedia
            {
                Id = mediaId,
                PortfolioItemId = publishedAlphaId,
                StorageKey = "test/hidden-media.png",
                MediaType = "image/png",
                AltText = "Must not appear in public JSON",
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
            });

        await dbContext.SaveChangesAsync();
    }

    private static async Task SeedOrderingFixtureAsync(MigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        // Same display_order across departments proves department display_order then slug tie-breakers.
        // Identical title within one department proves the internal ID tie-breaker.
        var idA1 = Guid.Parse("99999999-9999-9999-9999-999999999901");
        var idA2 = Guid.Parse("99999999-9999-9999-9999-999999999902");
        var idB1 = Guid.Parse("99999999-9999-9999-9999-999999999903");
        var idC1 = Guid.Parse("99999999-9999-9999-9999-999999999904");
        var idC2 = Guid.Parse("99999999-9999-9999-9999-999999999905");

        dbContext.Set<PortfolioItem>().AddRange(
            new PortfolioItem
            {
                Id = idA2,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Order A",
                Summary = "late-id",
                Details = "d",
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new PortfolioItem
            {
                Id = idA1,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Order A",
                Summary = "early-id",
                Details = "d",
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new PortfolioItem
            {
                Id = idB1,
                DepartmentId = DepartmentSeedData.EventCoordinationId,
                Title = "Order B1",
                Summary = "s",
                Details = "d",
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new PortfolioItem
            {
                Id = idC2,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Order C2",
                Summary = "s",
                Details = "d",
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = 2,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new PortfolioItem
            {
                Id = idC1,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Order C1",
                Summary = "s",
                Details = "d",
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });

        await dbContext.SaveChangesAsync();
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

    private static void AssertPublicFiveMinuteCache(CacheControlHeaderValue? cacheControl)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl.Public);
        Assert.Equal(TimeSpan.FromMinutes(5), cacheControl.MaxAge);
        Assert.False(cacheControl.NoStore);
    }

    private static void AssertNoStore(CacheControlHeaderValue? cacheControl)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl.NoStore);
        Assert.False(cacheControl.Public);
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

    private static List<string> GetStringValues(JsonElement element)
    {
        var values = new List<string>();
        CollectStringValues(element, values);
        return values;
    }

    private static void CollectStringValues(JsonElement element, List<string> values)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                var value = element.GetString();
                if (!string.IsNullOrEmpty(value))
                {
                    values.Add(value);
                }

                break;
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    CollectStringValues(property.Value, values);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    CollectStringValues(item, values);
                }

                break;
        }
    }
}
