using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Modules.Submissions.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.IntegrationTests;

/// <summary>
/// Registers the real cleanup supervisor for tests that resolve reconciliation dependencies from a
/// hand-built provider. The lifetime is stubbed so a degraded supervisor records the shutdown
/// request instead of tearing down the test host.
/// </summary>
internal static class CleanupSupervisorTestRegistration
{
    public static IServiceCollection AddCleanupSupervisorForTests(
        this IServiceCollection services,
        SubmissionsOptions options)
    {
        services.AddSingleton<IHostApplicationLifetime>(new RecordingLifetime());
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(Options.Create(options));
        services.AddSingleton<SubmissionCleanupSupervisor>(provider => new SubmissionCleanupSupervisor(
            Options.Create(options),
            provider.GetRequiredService<IHostApplicationLifetime>(),
            TimeProvider.System,
            NullLogger<SubmissionCleanupSupervisor>.Instance));
        services.AddSingleton<ISubmissionCleanupSupervisor>(provider =>
            provider.GetRequiredService<SubmissionCleanupSupervisor>());
        return services;
    }

    public static QuarantineBlobReconciliationHostedService CreateReconciliationService(
        IQuarantineBlobStorage blob,
        IServiceProvider services,
        SubmissionsOptions options,
        IReferencedStorageKeyLookup? lookup = null) =>
        CreateReconciliationService(
            blob,
            services.GetRequiredService<IAcceptanceDbSessionFactory>(),
            services.GetRequiredService<ISubmissionCleanupSupervisor>(),
            services.GetRequiredService<IHostEnvironment>(),
            options,
            lookup,
            services.GetService<ISubmissionAcceptanceTestCoordination>());

    public static IAcceptanceDbSessionFactory CreateOwnedSessions(
        string connectionString,
        SubmissionsOptions options,
        ISubmissionAcceptanceTestCoordination? coordination = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [$"ConnectionStrings:{PersistenceServiceCollectionExtensions.ConnectionStringName}"] =
                        connectionString,
                })
            .Build();
        return new AcceptanceDbSessionFactory(
            configuration,
            Options.Create(options),
            [],
            coordination is null
                ? Array.Empty<ISubmissionAcceptanceTestCoordination>()
                : [coordination]);
    }

    public static QuarantineBlobReconciliationHostedService CreateReconciliationService(
        IQuarantineBlobStorage blob,
        IAcceptanceDbSessionFactory sessions,
        ISubmissionCleanupSupervisor supervisor,
        IHostEnvironment environment,
        SubmissionsOptions options,
        IReferencedStorageKeyLookup? lookup = null,
        ISubmissionAcceptanceTestCoordination? coordination = null,
        ILogger<QuarantineBlobReconciliationHostedService>? logger = null) =>
        new(
            blob,
            sessions,
            supervisor,
            Options.Create(options),
            environment,
            logger ?? NullLogger<QuarantineBlobReconciliationHostedService>.Instance,
            lookup,
            coordination);

    public static QuarantineBlobReconciliationHostedService CreateReconciliationService(
        IQuarantineBlobStorage blob,
        string connectionString,
        SubmissionsOptions options,
        IHostEnvironment environment,
        IReferencedStorageKeyLookup? lookup = null,
        ISubmissionAcceptanceTestCoordination? coordination = null,
        ILogger<QuarantineBlobReconciliationHostedService>? logger = null)
    {
        var services = new ServiceCollection();
        services.AddCleanupSupervisorForTests(options);
        var provider = services.BuildServiceProvider();
        return CreateReconciliationService(
            blob,
            CreateOwnedSessions(connectionString, options, coordination),
            provider.GetRequiredService<ISubmissionCleanupSupervisor>(),
            environment,
            options,
            lookup,
            coordination,
            logger);
    }

    private sealed class RecordingLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;

        public CancellationToken ApplicationStopping => _stopping.Token;

        public CancellationToken ApplicationStopped => CancellationToken.None;

        public void StopApplication() => _stopping.Cancel();
    }

    internal sealed class TestHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = ".";

        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
