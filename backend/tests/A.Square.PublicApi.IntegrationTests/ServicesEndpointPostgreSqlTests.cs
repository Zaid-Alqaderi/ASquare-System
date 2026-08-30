using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ServicesEndpointPostgreSqlTests
{
    private static readonly string[] ForbiddenFields =
    [
        "id",
        "departmentId",
        "isPublished",
        "displayOrder",
        "createdAt",
        "updatedAt",
        "iconName",
        "color",
        "accentBg",
        "features",
        "stats",
    ];

    private static readonly string[] PublicServicePropertyNames =
    [
        "slug",
        "title",
        "description",
        "departmentSlug",
        "departmentName",
    ];

    private readonly PostgreSqlFixture _fixture;

    public ServicesEndpointPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Services_endpoint_returns_eighteen_published_services_with_public_contract_and_cache_policy()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync("/api/v1/services");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertPublicReadCache(response.Headers.CacheControl);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, payload.ValueKind);
        Assert.Equal(18, payload.GetArrayLength());

        Assert.Equal(
            Wp14ePublicContent.ServicesInCatalogOrder,
            payload.EnumerateArray()
                .Select(service => (
                    service.GetProperty("departmentSlug").GetString()!,
                    service.GetProperty("title").GetString()!))
                .ToArray());

        Assert.Equal(
            new[]
            {
                ServiceSeedData.WebAndMobileDevelopmentSlug,
                ServiceSeedData.SoftwareEngineeringSlug,
                ServiceSeedData.UiUxAndProductDesignSlug,
                ServiceSeedData.TechnicalSolutionsSlug,
                ServiceSeedData.DigitalTransformationSlug,
                ServiceSeedData.SecurityAndCodeAuditsSlug,
                ServiceSeedData.DigitalGrowthAndCampaignsSlug,
                ServiceSeedData.SocialMediaManagementSlug,
                ServiceSeedData.BrandingAndMediaIdentitySlug,
                ServiceSeedData.ContentCreationAndCopywritingSlug,
                ServiceSeedData.BusinessAndMarketResearchSlug,
                ServiceSeedData.PrAndBrandActivationsSlug,
                ServiceSeedData.CorporateAndCampusEventsSlug,
                ServiceSeedData.ConferencesAndExposSlug,
                ServiceSeedData.WorkshopsAndMasterclassesSlug,
                ServiceSeedData.LaunchEventsAndUnveilingsSlug,
                ServiceSeedData.EventCoordinationAndLogisticsSlug,
                ServiceSeedData.StageAndExperientialBrandingSlug,
            },
            payload.EnumerateArray()
                .Select(service => service.GetProperty("slug").GetString())
                .ToArray());

        foreach (var service in payload.EnumerateArray())
        {
            AssertExactProperties(service, PublicServicePropertyNames);
            AssertDoesNotExposeInternalOrPresentationFields(service);
            Assert.Equal(
                Wp14ePublicContent.DepartmentName(service.GetProperty("departmentSlug").GetString()!),
                service.GetProperty("departmentName").GetString());
        }

        var first = payload[0];
        Assert.Equal(ServiceSeedData.WebAndMobileDevelopmentSlug, first.GetProperty("slug").GetString());
        Assert.Equal("Web & Mobile Development", first.GetProperty("title").GetString());
        Assert.Equal(
            "High-performance web and mobile platforms engineered with Next.js, React, and TypeScript.",
            first.GetProperty("description").GetString());
        Assert.Equal("it-solutions", first.GetProperty("departmentSlug").GetString());
        Assert.Equal("Technology & IT Solutions", first.GetProperty("departmentName").GetString());
    }

    [Fact]
    public async Task Services_endpoint_filters_marketing_to_six_published_services_in_order()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync("/api/v1/services?department=marketing");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertPublicReadCache(response.Headers.CacheControl);

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Array, payload.ValueKind);
        Assert.Equal(6, payload.GetArrayLength());

        Assert.Equal(
            new[]
            {
                "Digital Growth & Campaigns",
                "Social Media Management",
                "Branding & Media Identity",
                "Content Creation & Copywriting",
                "Business & Market Research",
                "PR & Brand Activations",
            },
            payload.EnumerateArray()
                .Select(service => service.GetProperty("title").GetString())
                .ToArray());

        foreach (var service in payload.EnumerateArray())
        {
            AssertExactProperties(service, PublicServicePropertyNames);
            AssertDoesNotExposeInternalOrPresentationFields(service);
            Assert.Equal("marketing", service.GetProperty("departmentSlug").GetString());
            Assert.Equal("Business, Marketing & Media", service.GetProperty("departmentName").GetString());
        }

        Assert.Equal(
            "Performance marketing, targeted social ad campaigns, and conversion funnel optimization.",
            payload[0].GetProperty("description").GetString());
    }

    [Fact]
    public async Task Services_endpoint_returns_empty_array_for_published_department_with_no_published_services()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            await TestDepartmentData.UnpublishServicesAsync(dbContext, DepartmentSeedData.ItSolutionsId);
        }

        using var response = await harness.Client.GetAsync($"/api/v1/services?department={DepartmentSeedData.ItSolutionsSlug}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        AssertPublicReadCache(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        var payload = document.RootElement;

        Assert.Equal(JsonValueKind.Array, payload.ValueKind);
        Assert.Equal(0, payload.GetArrayLength());
        Assert.False(body.Contains(ServiceSeedData.WebAndMobileDevelopmentTitle, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("does-not-exist-department")]
    [InlineData(TestDepartmentData.UnpublishedSlug)]
    [InlineData("it")]
    [InlineData("event-planning")]
    [InlineData("IT-SOLUTIONS")]
    public async Task Services_endpoint_returns_safe_not_found_for_invalid_department_filters(string departmentSlug)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            await TestDepartmentData.AddUnpublishedAsync(dbContext);
        }

        var requestPath = $"/api/v1/services?department={departmentSlug}";
        using var response = await harness.Client.GetAsync(requestPath);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        AssertProblemJson(response.Content.Headers.ContentType);
        AssertNoStore(response.Headers.CacheControl);

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        Assert.Equal("ASQ-NOT-FOUND", root.GetProperty("errorCode").GetString());

        var traceId = root.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));

        AssertNoDetail(root);
        Assert.DoesNotContain(departmentSlug, GetStringValues(root), StringComparer.Ordinal);
        Assert.False(body.Contains(requestPath, StringComparison.Ordinal));
        Assert.False(body.Contains(TestDepartmentData.UnpublishedName, StringComparison.Ordinal));
        Assert.False(body.Contains("stack", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("exception", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("/api/v1/services?department=")]
    [InlineData("/api/v1/services?department=%20%20%20")]
    [InlineData("/api/v1/services?department=REJECTED-FIRST&department=REJECTED-SECOND")]
    [InlineData("/api/v1/services?department=REJECTED-SAME&department=REJECTED-SAME")]
    public async Task Services_endpoint_returns_safe_validation_for_malformed_department_filters(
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

        var traceId = root.GetProperty("traceId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(traceId));

        var errors = root.GetProperty("errors");
        Assert.Equal(JsonValueKind.Object, errors.ValueKind);
        Assert.True(errors.TryGetProperty("department", out var departmentErrors));
        Assert.Equal(JsonValueKind.Array, departmentErrors.ValueKind);
        Assert.NotEmpty(departmentErrors.EnumerateArray());

        foreach (var message in departmentErrors.EnumerateArray())
        {
            Assert.Equal(JsonValueKind.String, message.ValueKind);
            Assert.False(string.IsNullOrWhiteSpace(message.GetString()));
        }

        var stringValues = GetStringValues(root);
        Assert.DoesNotContain("REJECTED-FIRST", stringValues, StringComparer.Ordinal);
        Assert.DoesNotContain("REJECTED-SECOND", stringValues, StringComparer.Ordinal);
        Assert.DoesNotContain("REJECTED-SAME", stringValues, StringComparer.Ordinal);

        AssertNoDetail(root);
        Assert.False(body.Contains("stack", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("exception", StringComparison.OrdinalIgnoreCase));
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

    private static void AssertPublicReadCache(CacheControlHeaderValue? cacheControl) =>
        PublicReadCacheAssert.SharedMaxAge(cacheControl, TimeSpan.FromSeconds(300));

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
