using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class CareersEndpointPostgreSqlTests
{
    private static readonly DateTimeOffset FixedNow =
        new(2026, 8, 15, 12, 0, 0, TimeSpan.Zero);

    private static readonly string[] ForbiddenFields =
    [
        "id",
        "departmentId",
        "status",
        "publishedAt",
        "displayOrder",
        "createdAt",
        "updatedAt",
        "opportunityId",
        "skillId",
        "skillName",
        "applicantName",
        "email",
        "phone",
        "resume",
        "resumeFile",
        "referenceCode",
        "applicationId",
        "privacyConsent",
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

    private static readonly string[] PublicListItemPropertyNames =
    [
        "title",
        "slug",
        "summary",
        "engagementType",
        "deadline",
        "departmentSlug",
        "departmentName",
    ];

    private static readonly string[] PublicDetailPropertyNames =
    [
        "title",
        "slug",
        "summary",
        "description",
        "engagementType",
        "deadline",
        "departmentSlug",
        "departmentName",
        "skills",
    ];

    private readonly PostgreSqlFixture _fixture;

    public CareersEndpointPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Career_opportunities_endpoint_returns_empty_page_for_zero_production_seed_with_cache_policy()
    {
        await using var harness = await CreateHarnessAsync();

        using var response = await harness.Client.GetAsync("/api/v1/career-opportunities");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertPublicThirtySecondCache(response.Headers.CacheControl);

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
    public async Task Career_opportunities_endpoint_returns_visible_items_and_hides_non_public_states()
    {
        await using var harness = await CreateHarnessAsync();
        await SeedVisibilityFixtureAsync(harness);

        using var response = await harness.Client.GetAsync("/api/v1/career-opportunities");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertPublicThirtySecondCache(response.Headers.CacheControl);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        AssertExactProperties(payload, PublicPagePropertyNames);

        var items = payload.GetProperty("items");
        Assert.Equal(4, items.GetArrayLength());
        Assert.Equal(4, payload.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, payload.GetProperty("totalPages").GetInt32());

        Assert.Equal(
            new[]
            {
                "Alpha Visible",
                "Beta Visible Future Deadline",
                "Deadline Equals Now",
                "Published Equals Now",
            },
            items.EnumerateArray().Select(item => item.GetProperty("title").GetString()).ToArray());

        foreach (var item in items.EnumerateArray())
        {
            AssertExactProperties(item, PublicListItemPropertyNames);
            AssertDoesNotExposeInternalOrPresentationFields(item);
        }

        var alpha = items[0];
        Assert.Equal("alpha-visible", alpha.GetProperty("slug").GetString());
        Assert.Equal("Alpha summary", alpha.GetProperty("summary").GetString());
        Assert.Equal(EngagementTypes.Internship, alpha.GetProperty("engagementType").GetString());
        Assert.Equal(JsonValueKind.Null, alpha.GetProperty("deadline").ValueKind);
        Assert.Equal("it-solutions", alpha.GetProperty("departmentSlug").GetString());
        Assert.Equal("IT Solutions", alpha.GetProperty("departmentName").GetString());

        var beta = items[1];
        Assert.Equal("beta-visible-future-deadline", beta.GetProperty("slug").GetString());
        Assert.Equal(EngagementTypes.FullTime, beta.GetProperty("engagementType").GetString());
        Assert.Equal("2026-12-31T23:59:59+00:00", beta.GetProperty("deadline").GetString());
        Assert.Equal("marketing", beta.GetProperty("departmentSlug").GetString());
        Assert.Equal("Marketing", beta.GetProperty("departmentName").GetString());

        Assert.Equal("2026-08-15T12:00:00+00:00", items[2].GetProperty("deadline").GetString());
        Assert.Equal(JsonValueKind.Null, items[3].GetProperty("deadline").ValueKind);

        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Hidden Draft", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden Closed", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden Archived", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden Future Published", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden Expired", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden Parent", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Career_opportunities_endpoint_filters_by_department_and_engagement_type()
    {
        await using var harness = await CreateHarnessAsync();
        await SeedVisibilityFixtureAsync(harness);

        using var departmentResponse = await harness.Client.GetAsync(
            "/api/v1/career-opportunities?department=marketing");
        Assert.Equal(HttpStatusCode.OK, departmentResponse.StatusCode);
        AssertPublicThirtySecondCache(departmentResponse.Headers.CacheControl);
        var departmentPayload = await departmentResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, departmentPayload.GetProperty("totalCount").GetInt32());
        Assert.Equal(
            "Beta Visible Future Deadline",
            departmentPayload.GetProperty("items")[0].GetProperty("title").GetString());

        using var emptyMatchResponse = await harness.Client.GetAsync(
            "/api/v1/career-opportunities?department=marketing&engagementType=contract");
        Assert.Equal(HttpStatusCode.OK, emptyMatchResponse.StatusCode);
        AssertPublicThirtySecondCache(emptyMatchResponse.Headers.CacheControl);
        var emptyMatchPayload = await emptyMatchResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, emptyMatchPayload.GetProperty("items").GetArrayLength());
        Assert.Equal(0, emptyMatchPayload.GetProperty("totalCount").GetInt32());
        Assert.Equal(0, emptyMatchPayload.GetProperty("totalPages").GetInt32());

        foreach (var engagementType in EngagementTypes.All)
        {
            using var engagementResponse = await harness.Client.GetAsync(
                $"/api/v1/career-opportunities?engagementType={engagementType}");
            Assert.Equal(HttpStatusCode.OK, engagementResponse.StatusCode);
            var engagementPayload = await engagementResponse.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(engagementPayload.GetProperty("totalCount").GetInt32() >= 1);
            Assert.All(
                engagementPayload.GetProperty("items").EnumerateArray(),
                item => Assert.Equal(engagementType, item.GetProperty("engagementType").GetString()));
        }
    }

    [Theory]
    [InlineData("does-not-exist-department")]
    [InlineData(TestDepartmentData.UnpublishedSlug)]
    [InlineData("it")]
    [InlineData("event-planning")]
    [InlineData("IT-SOLUTIONS")]
    public async Task Career_opportunities_endpoint_returns_safe_not_found_for_invalid_department_filters(
        string departmentSlug)
    {
        await using var harness = await CreateHarnessAsync();

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            await TestDepartmentData.AddUnpublishedAsync(dbContext);
        }

        var requestPath = $"/api/v1/career-opportunities?department={departmentSlug}";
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
    [InlineData("/api/v1/career-opportunities?department=")]
    [InlineData("/api/v1/career-opportunities?department=%20%20%20")]
    [InlineData("/api/v1/career-opportunities?department=REJECTED-FIRST&department=REJECTED-SECOND")]
    [InlineData("/api/v1/career-opportunities?engagementType=")]
    [InlineData("/api/v1/career-opportunities?engagementType=%20")]
    [InlineData("/api/v1/career-opportunities?engagementType=freelance")]
    [InlineData("/api/v1/career-opportunities?engagementType=Internship")]
    [InlineData("/api/v1/career-opportunities?engagementType=FULL-TIME")]
    [InlineData("/api/v1/career-opportunities?engagementType=internship&engagementType=full-time")]
    [InlineData("/api/v1/career-opportunities?page=")]
    [InlineData("/api/v1/career-opportunities?page=0")]
    [InlineData("/api/v1/career-opportunities?page=-1")]
    [InlineData("/api/v1/career-opportunities?page=%201")]
    [InlineData("/api/v1/career-opportunities?page=%2B1")]
    [InlineData("/api/v1/career-opportunities?page=1.5")]
    [InlineData("/api/v1/career-opportunities?page=abc")]
    [InlineData("/api/v1/career-opportunities?page=1&page=2")]
    [InlineData("/api/v1/career-opportunities?pageSize=")]
    [InlineData("/api/v1/career-opportunities?pageSize=0")]
    [InlineData("/api/v1/career-opportunities?pageSize=51")]
    [InlineData("/api/v1/career-opportunities?pageSize=12.0")]
    [InlineData("/api/v1/career-opportunities?pageSize=2147483648")]
    [InlineData("/api/v1/career-opportunities?pageSize=12&pageSize=12")]
    public async Task Career_opportunities_endpoint_returns_safe_validation_for_malformed_filters(
        string requestPath)
    {
        await using var harness = await CreateHarnessAsync();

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

    [Fact]
    public async Task Career_opportunities_endpoint_applies_deterministic_ordering_and_pagination_metadata()
    {
        await using var harness = await CreateHarnessAsync();
        await SeedOrderingFixtureAsync(harness);

        using var defaultResponse = await harness.Client.GetAsync("/api/v1/career-opportunities");
        Assert.Equal(HttpStatusCode.OK, defaultResponse.StatusCode);
        var defaultPage = await defaultResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, defaultPage.GetProperty("page").GetInt32());
        Assert.Equal(12, defaultPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(5, defaultPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, defaultPage.GetProperty("totalPages").GetInt32());

        using var firstPageResponse = await harness.Client.GetAsync(
            "/api/v1/career-opportunities?page=1&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, firstPageResponse.StatusCode);
        AssertPublicThirtySecondCache(firstPageResponse.Headers.CacheControl);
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
            "/api/v1/career-opportunities?page=2&pageSize=2");
        var secondPage = await secondPageResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            new[] { "Order B1", "Order C1" },
            secondPage.GetProperty("items").EnumerateArray()
                .Select(item => item.GetProperty("title").GetString())
                .ToArray());

        using var beyondPageResponse = await harness.Client.GetAsync(
            "/api/v1/career-opportunities?page=9&pageSize=2");
        Assert.Equal(HttpStatusCode.OK, beyondPageResponse.StatusCode);
        AssertPublicThirtySecondCache(beyondPageResponse.Headers.CacheControl);
        var beyondPage = await beyondPageResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, beyondPage.GetProperty("items").GetArrayLength());
        Assert.Equal(9, beyondPage.GetProperty("page").GetInt32());
        Assert.Equal(2, beyondPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(5, beyondPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(3, beyondPage.GetProperty("totalPages").GetInt32());

        // Large page values must not overflow Skip; treat as beyond-last-page empty success.
        using var overflowPageResponse = await harness.Client.GetAsync(
            "/api/v1/career-opportunities?page=2147483647&pageSize=50");
        Assert.Equal(HttpStatusCode.OK, overflowPageResponse.StatusCode);
        AssertPublicThirtySecondCache(overflowPageResponse.Headers.CacheControl);
        var overflowPage = await overflowPageResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, overflowPage.GetProperty("items").GetArrayLength());
        Assert.Equal(2147483647, overflowPage.GetProperty("page").GetInt32());
        Assert.Equal(50, overflowPage.GetProperty("pageSize").GetInt32());
        Assert.Equal(5, overflowPage.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, overflowPage.GetProperty("totalPages").GetInt32());
    }

    [Fact]
    public async Task Career_opportunity_detail_returns_exact_fields_and_ordered_skills()
    {
        await using var harness = await CreateHarnessAsync();
        await SeedDetailFixtureAsync(harness);

        using var response = await harness.Client.GetAsync(
            "/api/v1/career-opportunities/detail-with-skills");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertPublicThirtySecondCache(response.Headers.CacheControl);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        AssertExactProperties(payload, PublicDetailPropertyNames);
        AssertDoesNotExposeInternalOrPresentationFields(payload);

        Assert.Equal("Detail With Skills", payload.GetProperty("title").GetString());
        Assert.Equal("detail-with-skills", payload.GetProperty("slug").GetString());
        Assert.Equal("Detail summary", payload.GetProperty("summary").GetString());
        Assert.Equal("Full detail description", payload.GetProperty("description").GetString());
        Assert.Equal(EngagementTypes.PartTime, payload.GetProperty("engagementType").GetString());
        Assert.Equal("2026-11-01T00:00:00+00:00", payload.GetProperty("deadline").GetString());
        Assert.Equal("it-solutions", payload.GetProperty("departmentSlug").GetString());
        Assert.Equal("IT Solutions", payload.GetProperty("departmentName").GetString());

        Assert.Equal(
            new[] { "Azure", "C#", "PostgreSQL", "Zeta", "Zeta" },
            payload.GetProperty("skills").EnumerateArray()
                .Select(skill => skill.GetString())
                .ToArray());

        using var emptySkillsResponse = await harness.Client.GetAsync(
            "/api/v1/career-opportunities/detail-without-skills");
        Assert.Equal(HttpStatusCode.OK, emptySkillsResponse.StatusCode);
        AssertPublicThirtySecondCache(emptySkillsResponse.Headers.CacheControl);
        var emptySkillsPayload = await emptySkillsResponse.Content.ReadFromJsonAsync<JsonElement>();
        AssertExactProperties(emptySkillsPayload, PublicDetailPropertyNames);
        Assert.Equal(JsonValueKind.Array, emptySkillsPayload.GetProperty("skills").ValueKind);
        Assert.Equal(0, emptySkillsPayload.GetProperty("skills").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, emptySkillsPayload.GetProperty("deadline").ValueKind);
    }

    [Theory]
    [InlineData("hidden-draft")]
    [InlineData("hidden-closed")]
    [InlineData("hidden-archived")]
    [InlineData("hidden-future-published")]
    [InlineData("hidden-expired")]
    [InlineData("hidden-parent")]
    [InlineData("does-not-exist")]
    [InlineData("DETAIL-WITH-SKILLS")]
    [InlineData("Detail-With-Skills")]
    public async Task Career_opportunity_detail_returns_safe_not_found_for_hidden_and_unknown_slugs(
        string slug)
    {
        await using var harness = await CreateHarnessAsync();
        await SeedVisibilityFixtureAsync(harness);
        await SeedDetailFixtureAsync(harness);

        using var response = await harness.Client.GetAsync($"/api/v1/career-opportunities/{slug}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertProblemJson(response.Content.Headers.ContentType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        Assert.Equal("ASQ-NOT-FOUND", root.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("traceId").GetString()));
        AssertNoDetail(root);
        Assert.DoesNotContain(slug, GetStringValues(root), StringComparer.Ordinal);
        Assert.False(body.Contains("stack", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("exception", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task Career_opportunities_endpoints_reject_mutation_methods(string method)
    {
        await using var harness = await CreateHarnessAsync();

        using var listRequest = new HttpRequestMessage(
            new HttpMethod(method),
            "/api/v1/career-opportunities");
        using var listResponse = await harness.Client.SendAsync(listRequest);
        Assert.False(listResponse.IsSuccessStatusCode);

        using var detailRequest = new HttpRequestMessage(
            new HttpMethod(method),
            "/api/v1/career-opportunities/example-opportunity");
        using var detailResponse = await harness.Client.SendAsync(detailRequest);
        Assert.False(detailResponse.IsSuccessStatusCode);
    }

    private Task<MigratedHarness> CreateHarnessAsync() =>
        MigratedHarness.CreateAsync(_fixture.ConnectionString, new FixedTimeProvider(FixedNow));

    private static async Task SeedVisibilityFixtureAsync(MigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await TestDepartmentData.UnpublishHiddenParentAsync(dbContext);

        var publishedPast = FixedNow.AddDays(-30);
        var futurePublished = FixedNow.AddDays(7);
        var futureDeadline = new DateTimeOffset(2026, 12, 31, 23, 59, 59, TimeSpan.Zero);
        var expiredDeadline = FixedNow.AddDays(-1);

        dbContext.Set<CareerOpportunity>().AddRange(
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888801"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Alpha Visible",
                Slug = "alpha-visible",
                Summary = "Alpha summary",
                Description = "Alpha description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888802"),
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Beta Visible Future Deadline",
                Slug = "beta-visible-future-deadline",
                Summary = "Beta summary",
                Description = "Beta description",
                EngagementType = EngagementTypes.FullTime,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = futureDeadline,
                DisplayOrder = 2,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888803"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Deadline Equals Now",
                Slug = "deadline-equals-now",
                Summary = "Boundary deadline summary",
                Description = "Boundary deadline description",
                EngagementType = EngagementTypes.Contract,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = FixedNow,
                DisplayOrder = 3,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888804"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Published Equals Now",
                Slug = "published-equals-now",
                Summary = "Boundary published summary",
                Description = "Boundary published description",
                EngagementType = EngagementTypes.PartTime,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = FixedNow,
                Deadline = null,
                DisplayOrder = 4,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888811"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Hidden Draft",
                Slug = "hidden-draft",
                Summary = "Hidden draft summary",
                Description = "Hidden draft description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Draft,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888812"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Hidden Closed",
                Slug = "hidden-closed",
                Summary = "Hidden closed summary",
                Description = "Hidden closed description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Closed,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888813"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Hidden Archived",
                Slug = "hidden-archived",
                Summary = "Hidden archived summary",
                Description = "Hidden archived description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Archived,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888814"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Hidden Future Published",
                Slug = "hidden-future-published",
                Summary = "Hidden future summary",
                Description = "Hidden future description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = futurePublished,
                Deadline = null,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888815"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Hidden Expired",
                Slug = "hidden-expired",
                Summary = "Hidden expired summary",
                Description = "Hidden expired description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = expiredDeadline,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = Guid.Parse("88888888-8888-8888-8888-888888888816"),
                DepartmentId = TestDepartmentData.HiddenParentDepartmentId,
                Title = "Hidden Parent",
                Slug = "hidden-parent",
                Summary = "Hidden parent summary",
                Description = "Hidden parent description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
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

        var publishedPast = FixedNow.AddDays(-10);

        dbContext.Set<CareerOpportunity>().AddRange(
            new CareerOpportunity
            {
                Id = idA2,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Order A",
                Slug = "order-a-late",
                Summary = "late-id",
                Description = "d",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = idA1,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Order A",
                Slug = "order-a-early",
                Summary = "early-id",
                Description = "d",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = idB1,
                DepartmentId = DepartmentSeedData.EventCoordinationId,
                Title = "Order B1",
                Slug = "order-b1",
                Summary = "s",
                Description = "d",
                EngagementType = EngagementTypes.FullTime,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = idC2,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Order C2",
                Slug = "order-c2",
                Summary = "s",
                Description = "d",
                EngagementType = EngagementTypes.PartTime,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 2,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = idC1,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Order C1",
                Slug = "order-c1",
                Summary = "s",
                Description = "d",
                EngagementType = EngagementTypes.Contract,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });

        await dbContext.SaveChangesAsync();
    }

    private static async Task SeedDetailFixtureAsync(MigratedHarness harness)
    {
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var withSkillsId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa01");
        var withoutSkillsId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaa02");
        var publishedPast = FixedNow.AddDays(-5);
        var deadline = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

        dbContext.Set<CareerOpportunity>().AddRange(
            new CareerOpportunity
            {
                Id = withSkillsId,
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Detail With Skills",
                Slug = "detail-with-skills",
                Summary = "Detail summary",
                Description = "Full detail description",
                EngagementType = EngagementTypes.PartTime,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = deadline,
                DisplayOrder = 10,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new CareerOpportunity
            {
                Id = withoutSkillsId,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Detail Without Skills",
                Slug = "detail-without-skills",
                Summary = "No skills summary",
                Description = "No skills description",
                EngagementType = EngagementTypes.Contract,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = publishedPast,
                Deadline = null,
                DisplayOrder = 11,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });

        // display_order, then skill_name, then internal id (identical names prove id tie-breaker stability).
        dbContext.Set<OpportunitySkill>().AddRange(
            new OpportunitySkill
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb02"),
                OpportunityId = withSkillsId,
                SkillName = "C#",
                DisplayOrder = 1,
            },
            new OpportunitySkill
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb01"),
                OpportunityId = withSkillsId,
                SkillName = "Azure",
                DisplayOrder = 1,
            },
            new OpportunitySkill
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb03"),
                OpportunityId = withSkillsId,
                SkillName = "PostgreSQL",
                DisplayOrder = 2,
            },
            new OpportunitySkill
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb05"),
                OpportunityId = withSkillsId,
                SkillName = "Zeta",
                DisplayOrder = 3,
            },
            new OpportunitySkill
            {
                Id = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbb04"),
                OpportunityId = withSkillsId,
                SkillName = "Zeta",
                DisplayOrder = 3,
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

    private static void AssertPublicThirtySecondCache(CacheControlHeaderValue? cacheControl)
    {
        Assert.NotNull(cacheControl);
        Assert.True(cacheControl.Public);
        Assert.Equal(TimeSpan.Zero, cacheControl.MaxAge);
        Assert.Equal(TimeSpan.FromSeconds(30), cacheControl.SharedMaxAge);
        Assert.True(cacheControl.MustRevalidate);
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
