using A.Square.InternalSystem.Careers.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Website.Content.Infrastructure.Persistence.Seeding;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class InternalSystemWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string WorkerName = "identity-worker";
    public const string WorkerSecret = "functional-test-worker-secret-key";
    public const string MfaWorkerName = "mfa-worker";
    public const string MfaWorkerSecret = "functional-test-mfa-worker-secret-key";
    public const string MachineIdentityWorkerName = "machine-identity-worker";
    public const string MachineIdentityWorkerSecret = "functional-test-machine-identity-worker-secret-key";
    public const string MachineClientSecretPepperValue = "functional-test-machine-client-secret-pepper";

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("a_square_internal_functional_tests")
        .WithUsername("postgres")
        .WithPassword("testcontainers-only")
        .Build();

    private readonly SemaphoreSlim _seedGate = new(1, 1);
    private bool _identitySeeded;
    private bool _schemaMigrated;
    private bool _websiteContentSeeded;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync(TestContext.Current.CancellationToken);
        await MigrateStandaloneAsync(TestContext.Current.CancellationToken);
        _schemaMigrated = true;
    }

    public async Task EnsureSchemaMigratedAsync(CancellationToken cancellationToken)
    {
        await _seedGate.WaitAsync(cancellationToken);
        try
        {
            if (_schemaMigrated)
            {
                return;
            }

            await MigrateStandaloneAsync(cancellationToken);
            _schemaMigrated = true;
        }
        finally
        {
            _seedGate.Release();
        }
    }

    private async Task MigrateStandaloneAsync(CancellationToken cancellationToken)
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql(_container.GetConnectionString(), npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            })
            .Options;

        await using var context = new InternalSystemDbContext(
            options,
            InternalModelConfigurationCatalog.CreateApprovedContributors());
        await context.Database.MigrateAsync(cancellationToken);
    }

    public async Task EnsureIdentitySeedAsync(CancellationToken cancellationToken)
    {
        await EnsureSchemaMigratedAsync(cancellationToken);
        await _seedGate.WaitAsync(cancellationToken);
        try
        {
            if (_identitySeeded)
            {
                return;
            }

            await using var scope = Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IdentityWorkerSeeder>()
                .SeedAsync(
                    [
                        new IdentityWorkerSeed(WorkerName, WorkerSecret),
                        new IdentityWorkerSeed(MfaWorkerName, MfaWorkerSecret),
                        new IdentityWorkerSeed(MachineIdentityWorkerName, MachineIdentityWorkerSecret),
                    ],
                    cancellationToken);
            await scope.ServiceProvider.GetRequiredService<IdentityEmployeeSeeder>()
                .SeedAsync(cancellationToken);
            _identitySeeded = true;
        }
        finally
        {
            _seedGate.Release();
        }
    }

    public async Task EnsureWebsiteContentSeedAsync(CancellationToken cancellationToken)
    {
        await EnsureSchemaMigratedAsync(cancellationToken);
        await _seedGate.WaitAsync(cancellationToken);
        try
        {
            if (_websiteContentSeeded)
            {
                return;
            }

            await using var scope = Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<WebsitePublishedContentDevelopmentSeeder>()
                .SeedAsync(cancellationToken);
            await scope.ServiceProvider.GetRequiredService<CareersDevelopmentSeeder>()
                .SeedAsync(cancellationToken);
            _websiteContentSeeded = true;
        }
        finally
        {
            _seedGate.Release();
        }
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeContainerAndFactoryAsync());

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:InternalDatabase"] = _container.GetConnectionString(),
                [IdentityWorkerSeeder.NameConfigurationKey] = WorkerName,
                [IdentityWorkerSeeder.SecretConfigurationKey] = WorkerSecret,
                [MfaPendingProof.PrivateKeyConfigurationKey] = MfaPendingProofTests.CreatePrivateKeyPem(),
                [MachineClientSecretPepper.ConfigurationKey] = MachineClientSecretPepperValue,
                ["Resend:ApiKey"] = "functional-test-resend-api-key",
                ["Resend:FromEmail"] = "noreply@a-square.org",
                ["Resend:FromName"] = "A Square Tests",
                ["Submissions:Careers:Enabled"] = "false",
                ["Submissions:ServiceRequests:Enabled"] = "false",
                ["Submissions:MeetingBookings:Enabled"] = "false",
            }));
    }

    private async Task DisposeContainerAndFactoryAsync()
    {
        await _container.DisposeAsync();
        await base.DisposeAsync();
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HostCollection : ICollectionFixture<InternalSystemWebApplicationFactory>
{
    public const string Name = "Host foundation";
}
