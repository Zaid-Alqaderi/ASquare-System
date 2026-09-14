using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Persistence;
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

    public async ValueTask InitializeAsync() => await _container.StartAsync(TestContext.Current.CancellationToken);

    public async Task EnsureIdentitySeedAsync(CancellationToken cancellationToken)
    {
        await _seedGate.WaitAsync(cancellationToken);
        try
        {
            if (_identitySeeded)
            {
                return;
            }

            await using var scope = Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            await database.Database.MigrateAsync(cancellationToken);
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
