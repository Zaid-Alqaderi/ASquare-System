using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.CompanyContent.Infrastructure;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Portfolio.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class PublicUrlConstraintsPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public PublicUrlConstraintsPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://example.com")]
    [InlineData("https://sub.example.com:8443/path?q=value#section")]
    public async Task Portfolio_external_url_accepts_null_or_canonical_absolute_https(string? url)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        dbContext.Set<PortfolioItem>().Add(CreatePortfolioItem(url));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(
            url,
            await dbContext.Set<PortfolioItem>()
                .Select(item => item.ExternalUrl)
                .SingleAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("HTTPS://example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/plain,unsafe")]
    [InlineData("file:///tmp/file")]
    [InlineData("/relative/path")]
    [InlineData("//example.com/path")]
    [InlineData(" https://example.com")]
    [InlineData("https://example.com/path with space")]
    [InlineData("https://example.com/path\r\n")]
    public async Task Portfolio_external_url_rejects_non_https_or_noncanonical_forms(string url)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        dbContext.Set<PortfolioItem>().Add(CreatePortfolioItem(url));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));

        Assert.NotNull(exception.InnerException);
        Assert.Contains(
            "ck_portfolio_items_external_url_https",
            exception.InnerException.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ContactChannelTypes.Email, null)]
    [InlineData(ContactChannelTypes.Email, "mailto:team@example.com")]
    [InlineData(ContactChannelTypes.Phone, "tel:+962790000000")]
    [InlineData(ContactChannelTypes.Social, "https://social.example.com/asquare")]
    [InlineData(ContactChannelTypes.Address, "https://maps.example.com/location?q=asquare")]
    public async Task Contact_channel_url_accepts_null_or_type_appropriate_scheme(
        string channelType,
        string? url)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        dbContext.Set<ContactChannel>().Add(CreateContactChannel(channelType, url));

        await dbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(
            url,
            await dbContext.Set<ContactChannel>()
                .Where(channel => channel.Id == Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"))
                .Select(channel => channel.Url)
                .SingleAsync(CancellationToken.None));
    }

    [Theory]
    [InlineData(ContactChannelTypes.Email, "https://example.com")]
    [InlineData(ContactChannelTypes.Email, "mailto:")]
    [InlineData(ContactChannelTypes.Phone, "mailto:team@example.com")]
    [InlineData(ContactChannelTypes.Phone, "tel:+962 79 000 0000")]
    [InlineData(ContactChannelTypes.Social, "mailto:team@example.com")]
    [InlineData(ContactChannelTypes.Social, "http://social.example.com")]
    [InlineData(ContactChannelTypes.Social, "/relative/profile")]
    [InlineData(ContactChannelTypes.Address, "javascript:alert(1)")]
    [InlineData(ContactChannelTypes.Address, "data:text/plain,unsafe")]
    [InlineData(ContactChannelTypes.Address, "file:///tmp/location")]
    [InlineData(ContactChannelTypes.Address, "//maps.example.com")]
    [InlineData(ContactChannelTypes.Address, " https://maps.example.com")]
    [InlineData(ContactChannelTypes.Address, "https://maps.example.com/path\r\n")]
    public async Task Contact_channel_url_rejects_incompatible_or_unsafe_schemes(
        string channelType,
        string url)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);
        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        dbContext.Set<ContactChannel>().Add(CreateContactChannel(channelType, url));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));

        Assert.NotNull(exception.InnerException);
        Assert.Contains(
            "ck_contact_channels_url_scheme",
            exception.InnerException.Message,
            StringComparison.Ordinal);
    }

    private static PortfolioItem CreatePortfolioItem(string? url) =>
        new()
        {
            Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1"),
            DepartmentId = DepartmentSeedData.ItSolutionsId,
            Title = "Temporary URL Constraint Portfolio Item",
            Summary = "Temporary item used for PostgreSQL URL constraint verification.",
            Details = "Temporary item used for PostgreSQL URL constraint verification.",
            ExternalUrl = url,
            IsFeatured = false,
            IsPublished = false,
            DisplayOrder = 0,
            CreatedAt = DepartmentSeedData.SeedTimestamp,
            UpdatedAt = DepartmentSeedData.SeedTimestamp,
        };

    private static ContactChannel CreateContactChannel(string channelType, string? url) =>
        TestContactChannelData.Create(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2"),
            "tmp-url-check",
            channelType,
            "Temporary URL Constraint Channel",
            "temporary-value",
            url,
            false,
            9);
}
