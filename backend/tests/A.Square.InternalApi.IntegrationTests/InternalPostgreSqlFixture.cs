using System.Security.Claims;
using System.Text.Encodings.Web;
using A.Square.InternalApi.Authorization;
using A.Square.InternalApi.Host;
using A.Square.InternalApi.Modules.ContentGovernance.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Testcontainers.PostgreSql;

namespace A.Square.InternalApi.IntegrationTests;

public sealed class InternalPostgreSqlFixture : IAsyncLifetime
{
    public PostgreSqlContainer Container { get; } = new PostgreSqlBuilder()
        .WithImage("postgres:18")
        .WithDatabase("asquare_internal_test")
        .WithUsername("asquare")
        .WithPassword("asquare_dev")
        .Build();

    public Task InitializeAsync() => Container.StartAsync();

    public async Task DisposeAsync() => await Container.DisposeAsync();
}

[CollectionDefinition(Name)]
public sealed class InternalPostgreSqlCollection : ICollectionFixture<InternalPostgreSqlFixture>
{
    public const string Name = "internal-postgresql";
}

internal sealed class InternalPostgreSqlHarness : IAsyncDisposable
{
    private InternalPostgreSqlHarness(InternalPostgreSqlFactory factory, HttpClient client)
    {
        Factory = factory;
        Client = client;
    }

    public InternalPostgreSqlFactory Factory { get; }

    public HttpClient Client { get; }

    public static async Task<InternalPostgreSqlHarness> CreateAsync(
        string connectionString,
        bool contentMutationsReady = true)
    {
        var factory = new InternalPostgreSqlFactory(connectionString, contentMutationsReady);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
        });

        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.ExecuteSqlRawAsync(
            """
            DROP SCHEMA IF EXISTS public CASCADE;
            CREATE SCHEMA public;
            """);
        await dbContext.Database.MigrateAsync();
        return new InternalPostgreSqlHarness(factory, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }
}

internal sealed class InternalPostgreSqlFactory(
    string connectionString,
    bool contentMutationsReady) :
    WebApplicationFactory<InternalApiAssemblyMarker>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting(
            $"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}",
            connectionString);
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                [$"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}"] =
                    connectionString,
            }));
        builder.ConfigureTestServices(services =>
        {
            if (contentMutationsReady)
            {
                services.RemoveAll<IContentMutationReadiness>();
                services.AddSingleton<IContentMutationReadiness, IntegrationContentMutationReadiness>();
            }
            services.AddSingleton<IInternalAuthenticationAdapter, IntegrationAuthenticationAdapter>();
            services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = IntegrationAuthenticationHandler.SchemeName;
                    options.DefaultChallengeScheme = IntegrationAuthenticationHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, IntegrationAuthenticationHandler>(
                    IntegrationAuthenticationHandler.SchemeName,
                    _ => { });
        });
    }
}

internal sealed class IntegrationContentMutationReadiness : IContentMutationReadiness
{
    public ValueTask<bool> IsReadyAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(true);
}

internal sealed class IntegrationAuthenticationAdapter : IInternalAuthenticationAdapter
{
    private static readonly Guid TenantId = Guid.Parse("71000000-0000-0000-0000-000000000001");
    private static readonly Guid ObjectId = Guid.Parse("72000000-0000-0000-0000-000000000001");

    public string ProviderName => "integration-test-only";

    public ValueTask<InternalActor?> ResolveActorAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        InternalActor.TryCreate(
            TenantId,
            ObjectId,
            "Integration actor",
            BusinessRole.Administration,
            [],
            [],
            out var actor);
        return ValueTask.FromResult(actor);
    }
}

internal sealed class IntegrationAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    internal const string SchemeName = "InternalIntegrationTest";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new[] { new Claim(ClaimTypes.NameIdentifier, "integration-test-actor") };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
}
