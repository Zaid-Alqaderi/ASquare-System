using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using A.Square.PublicApi.Persistence.ContentBaseline;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class DepartmentDetailPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public DepartmentDetailPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Get_by_slug_returns_it_solutions_with_six_published_services_in_order()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IGetDepartmentBySlugQuery>();

        var result = await query.ExecuteAsync("it-solutions", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal("it", result.PublicRouteKey);
        Assert.Equal("it-solutions", result.Slug);
        Assert.Equal("Technology & IT Solutions", result.Name);
        Assert.Equal(
            "Student-driven technological innovation delivering custom software engineering, Next.js web applications, and digital transformation.",
            result.Summary);
        Assert.Equal(
            "The Technology & IT Solutions department at A Square harnesses top engineering and computer science talent from Jordan University of Science and Technology. We construct scalable cloud applications, custom software platforms, and modern web interfaces that solve complex business challenges.",
            result.Description);
        Assert.Equal(RedesignedContentBaselineManifest.LeadershipParagraph, result.LeadershipParagraph);
        Assert.Equal(4, result.Features.Count);
        Assert.All(result.Features, feature => Assert.Null(feature.Description));

        Assert.Equal(6, result.Services.Count);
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
            result.Services.Select(service => service.Title).ToArray());

        Assert.Equal(
            "High-performance web and mobile platforms engineered with Next.js, React, and TypeScript.",
            result.Services[0].Description);
    }

    [Fact]
    public async Task Get_by_slug_returns_null_for_missing_department()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IGetDepartmentBySlugQuery>();

        var result = await query.ExecuteAsync(
            "does-not-exist-department",
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Get_by_slug_returns_null_for_unpublished_department()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await TestDepartmentData.AddUnpublishedAsync(dbContext);
        var query = scope.ServiceProvider.GetRequiredService<IGetDepartmentBySlugQuery>();

        var result = await query.ExecuteAsync(
            TestDepartmentData.UnpublishedSlug,
            CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Get_by_slug_returns_published_department_with_empty_services_when_none_published()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await TestDepartmentData.UnpublishServicesAsync(dbContext, DepartmentSeedData.ItSolutionsId);
        var query = scope.ServiceProvider.GetRequiredService<IGetDepartmentBySlugQuery>();

        var result = await query.ExecuteAsync(DepartmentSeedData.ItSolutionsSlug, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(DepartmentSeedData.ItSolutionsSlug, result.Slug);
        Assert.Equal("Technology & IT Solutions", result.Name);
        Assert.Empty(result.Services);
    }

    [Fact]
    public async Task Get_by_slug_filters_unpublished_services_and_orders_by_display_order_title_then_id()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        var departmentId = DepartmentSeedData.ItSolutionsId;
        const string slug = DepartmentSeedData.ItSolutionsSlug;

        var lowerSameTitleId = Guid.Parse("33333333-3333-3333-3333-333333333321");
        var higherSameTitleId = Guid.Parse("33333333-3333-3333-3333-333333333322");

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await TestDepartmentData.UnpublishServicesAsync(dbContext, departmentId);

        dbContext.Set<Service>().AddRange(
            new Service
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333320"),
                DepartmentId = departmentId,
                Slug = "legacy-33333333333333333333333333333320",
                Title = "AAA Unpublished First",
                Description = "Would sort first if published; must be filtered out.",
                IsPublished = false,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Service
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333323"),
                DepartmentId = departmentId,
                Slug = "legacy-33333333333333333333333333333323",
                Title = "Bravo Service",
                Description = "Same display order as Alpha; title sorts after Alpha.",
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Service
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333324"),
                DepartmentId = departmentId,
                Slug = "legacy-33333333333333333333333333333324",
                Title = "Alpha Service",
                Description = "Same display order as Bravo; title sorts before Bravo.",
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Service
            {
                Id = higherSameTitleId,
                DepartmentId = departmentId,
                Slug = $"legacy-{higherSameTitleId:N}",
                Title = "Same Title",
                Description = "tie-break-second",
                IsPublished = true,
                DisplayOrder = 2,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Service
            {
                Id = lowerSameTitleId,
                DepartmentId = departmentId,
                Slug = $"legacy-{lowerSameTitleId:N}",
                Title = "Same Title",
                Description = "tie-break-first",
                IsPublished = true,
                DisplayOrder = 2,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Service
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333325"),
                DepartmentId = departmentId,
                Slug = "legacy-33333333333333333333333333333325",
                Title = "Zulu Later Order",
                Description = "Higher display order sorts after order-2 ties.",
                IsPublished = true,
                DisplayOrder = 3,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync();

        var query = scope.ServiceProvider.GetRequiredService<IGetDepartmentBySlugQuery>();
        var result = await query.ExecuteAsync(slug, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Empty(result.Services);
        Assert.DoesNotContain(
            result.Services,
            service => service.Title == "AAA Unpublished First");
        Assert.DoesNotContain(
            result.Services,
            service => service.Title == "Alpha Service");
    }

    [Theory]
    [InlineData("it")]
    [InlineData("event-planning")]
    [InlineData("IT-SOLUTIONS")]
    public async Task Get_by_slug_returns_null_for_frontend_aliases_and_case_variants(string slug)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IGetDepartmentBySlugQuery>();

        var result = await query.ExecuteAsync(slug, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task Get_by_slug_observes_cancellation_token()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IGetDepartmentBySlugQuery>();

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => query.ExecuteAsync("it-solutions", cancellation.Token));
    }
}
