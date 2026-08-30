using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using A.Square.PublicApi.Persistence.ContentBaseline;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class DepartmentDetailEndpointPostgreSqlTests
{
    private static readonly string[] ForbiddenFields =
    [
        "id",
        "departmentId",
        "isPublished",
        "createdAt",
        "updatedAt",
        "iconName",
        "color",
        "accentBg",
        "stats",
        "publishedRevisionId",
        "publishedEventId",
        "activeDraftRevisionId",
        "contentChecksum",
        "actorKind",
        "entraTenantId",
    ];

    private readonly PostgreSqlFixture _fixture;

    public DepartmentDetailEndpointPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Department_detail_endpoint_returns_it_solutions_with_public_contract_and_cache_policy()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        using var response = await harness.Client.GetAsync("/api/v1/departments/it-solutions");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        PublicReadCacheAssert.SharedMaxAge(response.Headers.CacheControl, TimeSpan.FromSeconds(300));

        var payload = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Object, payload.ValueKind);
        AssertExactProperties(
            payload,
            "publicRouteKey",
            "slug",
            "name",
            "summary",
            "description",
            "tagline",
            "shortDescription",
            "listingTitle",
            "listingBody",
            "leadershipParagraph",
            "displayOrder",
            "features",
            "services");

        Assert.Equal("it", payload.GetProperty("publicRouteKey").GetString());
        Assert.Equal("it-solutions", payload.GetProperty("slug").GetString());
        Assert.Equal("Technology & IT Solutions", payload.GetProperty("name").GetString());
        Assert.Equal(
            "Student-driven technological innovation delivering custom software engineering, Next.js web applications, and digital transformation.",
            payload.GetProperty("summary").GetString());
        Assert.Equal(
            "The Technology & IT Solutions department at A Square harnesses top engineering and computer science talent from Jordan University of Science and Technology. We construct scalable cloud applications, custom software platforms, and modern web interfaces that solve complex business challenges.",
            payload.GetProperty("description").GetString());
        Assert.Equal(
            "Building Modern Software, Web Apps & Cloud Infrastructure",
            payload.GetProperty("tagline").GetString());
        Assert.Equal(
            RedesignedContentBaselineManifest.LeadershipParagraph,
            payload.GetProperty("leadershipParagraph").GetString());
        Assert.Equal(0, payload.GetProperty("displayOrder").GetInt32());

        AssertDoesNotExposeInternalOrPresentationFields(payload);

        var features = payload.GetProperty("features");
        Assert.Equal(JsonValueKind.Array, features.ValueKind);
        Assert.Equal(4, features.GetArrayLength());
        foreach (var feature in features.EnumerateArray())
        {
            AssertExactProperties(feature, "title", "description", "displayOrder");
            Assert.Equal(JsonValueKind.Null, feature.GetProperty("description").ValueKind);
            Assert.False(string.IsNullOrWhiteSpace(feature.GetProperty("title").GetString()));
        }

        var services = payload.GetProperty("services");
        Assert.Equal(JsonValueKind.Array, services.ValueKind);
        Assert.Equal(6, services.GetArrayLength());

        Assert.Equal(
            new[]
            {
                "Web & Mobile Development",
                "Software Engineering",
                "UI/UX & Product Design",
                "Technical Solutions",
                "Digital Transformation",
                "Security & Code Audits",
            },
            services.EnumerateArray()
                .Select(service => service.GetProperty("title").GetString())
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
            },
            services.EnumerateArray()
                .Select(service => service.GetProperty("slug").GetString())
                .ToArray());

        Assert.Equal(
            "High-performance web and mobile platforms engineered with Next.js, React, and TypeScript.",
            services[0].GetProperty("description").GetString());

        foreach (var service in services.EnumerateArray())
        {
            AssertExactProperties(service, "slug", "title", "description", "displayOrder");
            AssertDoesNotExposeInternalOrPresentationFields(service);
        }
    }

    [Theory]
    [InlineData("does-not-exist-department")]
    [InlineData(TestDepartmentData.UnpublishedSlug)]
    [InlineData("it")]
    [InlineData("event-planning")]
    [InlineData("IT-SOLUTIONS")]
    public async Task Department_detail_endpoint_returns_safe_not_found_for_invalid_slugs(string slug)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            await TestDepartmentData.AddUnpublishedAsync(dbContext);
        }

        var requestPath = $"/api/v1/departments/{slug}";
        using var response = await harness.Client.GetAsync(requestPath);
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
        Assert.DoesNotContain(slug, GetStringValues(root), StringComparer.Ordinal);
        Assert.False(body.Contains(requestPath, StringComparison.Ordinal));
        Assert.False(body.Contains("isPublished", StringComparison.Ordinal));
        Assert.False(body.Contains("displayOrder", StringComparison.Ordinal));
        Assert.False(body.Contains(TestDepartmentData.UnpublishedName, StringComparison.Ordinal));
        Assert.False(body.Contains("stack", StringComparison.OrdinalIgnoreCase));
        Assert.False(body.Contains("exception", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Department_detail_endpoint_returns_empty_services_when_none_are_published()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using (var scope = harness.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
            await TestDepartmentData.UnpublishServicesAsync(dbContext, DepartmentSeedData.ItSolutionsId);
        }

        using var response = await harness.Client.GetAsync($"/api/v1/departments/{DepartmentSeedData.ItSolutionsSlug}");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        PublicReadCacheAssert.SharedMaxAge(response.Headers.CacheControl, TimeSpan.FromSeconds(300));

        using var document = JsonDocument.Parse(body);
        var payload = document.RootElement;

        Assert.Equal(DepartmentSeedData.ItSolutionsSlug, payload.GetProperty("slug").GetString());
        Assert.Equal("Technology & IT Solutions", payload.GetProperty("name").GetString());

        var services = payload.GetProperty("services");
        Assert.Equal(JsonValueKind.Array, services.ValueKind);
        Assert.Equal(0, services.GetArrayLength());
        Assert.False(body.Contains(ServiceSeedData.WebAndMobileDevelopmentTitle, StringComparison.Ordinal));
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
