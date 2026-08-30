using A.Square.PublicApi.Modules.Departments.Application;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class ServicesListPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public ServicesListPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task List_services_returns_eighteen_published_services_across_departments_in_order()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IListServicesQuery>();

        var result = await query.ExecuteAsync(null, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(18, result.Count);

        Assert.Equal(
            Wp14ePublicContent.ServicesInCatalogOrder,
            result.Select(service => (service.DepartmentSlug, service.Title)).ToArray());

        Assert.All(
            result,
            service => Assert.Equal(Wp14ePublicContent.DepartmentName(service.DepartmentSlug), service.DepartmentName));

        Assert.Equal(
            new ServiceListItemDto(
                ServiceSeedData.WebAndMobileDevelopmentSlug,
                "Web & Mobile Development",
                "High-performance web and mobile platforms engineered with Next.js, React, and TypeScript.",
                "it-solutions",
                "Technology & IT Solutions"),
            result[0]);
    }

    [Fact]
    public async Task List_services_filters_marketing_to_six_published_services_in_order()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IListServicesQuery>();

        var result = await query.ExecuteAsync("marketing", CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(6, result.Count);
        Assert.All(result, service => Assert.Equal("marketing", service.DepartmentSlug));
        Assert.All(result, service => Assert.Equal("Business, Marketing & Media", service.DepartmentName));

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
            result.Select(service => service.Title).ToArray());

        Assert.Equal(
            "Performance marketing, targeted social ad campaigns, and conversion funnel optimization.",
            result[0].Description);
    }

    [Theory]
    [InlineData("does-not-exist-department")]
    [InlineData(TestDepartmentData.UnpublishedSlug)]
    [InlineData("it")]
    [InlineData("event-planning")]
    [InlineData("IT-SOLUTIONS")]
    public async Task List_services_returns_null_for_missing_unpublished_aliases_and_case_variants(
        string departmentSlug)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await TestDepartmentData.AddUnpublishedAsync(dbContext);
        var query = scope.ServiceProvider.GetRequiredService<IListServicesQuery>();

        var result = await query.ExecuteAsync(departmentSlug, CancellationToken.None);

        Assert.Null(result);
    }

    [Fact]
    public async Task List_services_returns_empty_list_for_published_department_with_no_published_services()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await TestDepartmentData.UnpublishServicesAsync(dbContext, DepartmentSeedData.ItSolutionsId);
        var query = scope.ServiceProvider.GetRequiredService<IListServicesQuery>();

        var result = await query.ExecuteAsync(DepartmentSeedData.ItSolutionsSlug, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Empty(result);
    }

    [Fact]
    public async Task List_services_filters_unpublished_and_orders_by_department_then_service_keys()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        var aaaDepartmentId = DepartmentSeedData.ItSolutionsId;
        var zzzDepartmentId = DepartmentSeedData.MarketingId;
        var hiddenDepartmentId = DepartmentSeedData.EventCoordinationId;

        var lowerSameTitleId = Guid.Parse("55555555-5555-5555-5555-555555555531");
        var higherSameTitleId = Guid.Parse("55555555-5555-5555-5555-555555555532");

        const string hiddenSlug = DepartmentSeedData.EventCoordinationSlug;

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        foreach (var service in await dbContext.Set<Service>().ToListAsync())
        {
            service.IsPublished = false;
        }

        var it = await dbContext.Set<Department>().SingleAsync(department => department.Id == aaaDepartmentId);
        var marketing = await dbContext.Set<Department>().SingleAsync(department => department.Id == zzzDepartmentId);
        var events = await dbContext.Set<Department>().SingleAsync(department => department.Id == hiddenDepartmentId);
        it.DisplayOrder = 80;
        marketing.DisplayOrder = 80;
        events.IsPublished = false;
        events.DisplayOrder = 79;

        dbContext.Set<Service>().AddRange(
            new Service
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555540"),
                DepartmentId = aaaDepartmentId,
                Slug = "legacy-55555555555555555555555555555540",
                Title = "AAA Would First",
                Description = "Would sort first if published; must be filtered out.",
                IsPublished = false,
                DisplayOrder = 0,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Service
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555541"),
                DepartmentId = aaaDepartmentId,
                Slug = "legacy-55555555555555555555555555555541",
                Title = "Bravo Service",
                Description = "Same display order as Alpha; title sorts after Alpha.",
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Service
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555542"),
                DepartmentId = aaaDepartmentId,
                Slug = "legacy-55555555555555555555555555555542",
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
                DepartmentId = aaaDepartmentId,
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
                DepartmentId = aaaDepartmentId,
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
                Id = Guid.Parse("55555555-5555-5555-5555-555555555543"),
                DepartmentId = zzzDepartmentId,
                Slug = "legacy-55555555555555555555555555555543",
                Title = "Zulu Only Service",
                Description = "Published service under later slug at the same department display order.",
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            },
            new Service
            {
                Id = Guid.Parse("55555555-5555-5555-5555-555555555544"),
                DepartmentId = hiddenDepartmentId,
                Slug = "legacy-55555555555555555555555555555544",
                Title = "Hidden Parent Service",
                Description = "Published service under unpublished parent; must stay hidden.",
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync();

        var query = scope.ServiceProvider.GetRequiredService<IListServicesQuery>();
        var result = await query.ExecuteAsync(null, CancellationToken.None);

        Assert.NotNull(result);
        Assert.DoesNotContain(result, service => service.Title == "AAA Would First");
        Assert.DoesNotContain(result, service => service.Title == "Alpha Service");
        Assert.DoesNotContain(result, service => service.Title == "Zulu Only Service");
        Assert.DoesNotContain(result, service => service.Title == "Hidden Parent Service");
        Assert.DoesNotContain(result, service => service.DepartmentSlug == hiddenSlug);
        Assert.Empty(result);
    }

    [Fact]
    public async Task List_services_observes_cancellation_token_on_filtered_department_lookup()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var query = scope.ServiceProvider.GetRequiredService<IListServicesQuery>();

        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => query.ExecuteAsync("it-solutions", cancellation.Token));
    }
}
