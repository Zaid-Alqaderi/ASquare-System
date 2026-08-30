using System.Security.Cryptography;
using System.Text;
using A.Square.PublicApi.Modules.Submissions.Application;
using A.Square.PublicApi.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

public static class SubmissionsInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddSubmissionsInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddSingleton<IEntityModelContributor, SubmissionsEntityModelContributor>();
        services.Configure<SubmissionsOptions>(configuration.GetSection(SubmissionsOptions.SectionName));

        services.AddSingleton<ISubmissionLaunchCapabilities, UnimplementedSubmissionLaunchCapabilities>();
        services.AddSingleton<ISubmissionPermitGate, InProcessSubmissionPermitGate>();
        services.AddSingleton<SubmissionCleanupSupervisor>();
        services.AddSingleton<ISubmissionCleanupSupervisor>(provider =>
            provider.GetRequiredService<SubmissionCleanupSupervisor>());
        services.AddHostedService<SubmissionCleanupSupervisorHostedService>();
        services.AddSingleton<IAcceptanceDbSessionFactory, AcceptanceDbSessionFactory>();
        services.AddHealthChecks()
            .AddCheck<QuarantineReconciliationHealthCheck>(
                "quarantine-reconciliation",
                tags: ["reconciliation"]);
        services.AddSingleton<QuarantineBlobContainerReadiness>();
        services.AddSingleton<IQuarantineBlobReadiness>(provider =>
            provider.GetRequiredService<QuarantineBlobContainerReadiness>());
        services.AddHostedService<QuarantineBlobContainerReadinessHostedService>();
        services.AddSingleton<ConfigurationSubmissionReadiness>();
        services.AddSingleton<ISubmissionReadiness>(provider =>
            provider.GetRequiredService<ConfigurationSubmissionReadiness>());
        services.AddSingleton<ISubmissionTransportSettings>(provider =>
            provider.GetRequiredService<ConfigurationSubmissionReadiness>());
        services.AddSingleton<ISubmissionCleanupSettings>(provider =>
            provider.GetRequiredService<ConfigurationSubmissionReadiness>());
        services.AddSingleton<ISubmissionReferenceCodeGenerator, CryptographicSubmissionReferenceCodeGenerator>();
        services.AddSingleton<SqliteSpoolLedger>();
        services.AddSingleton<ISubmissionTempSpoolFactory, LocalSubmissionTempSpoolFactory>();
        services.AddHostedService<SubmissionTempSpoolReconciliationHostedService>();
        services.AddHostedService<QuarantineBlobReconciliationHostedService>();

        services.AddScoped<IGetSubmissionSettingsQuery, GetSubmissionSettingsQuery>();
        services.AddScoped<IApplicableOpportunityLookup, EfApplicableOpportunityLookup>();
        services.AddScoped<IPublishedDepartmentServiceLookup, EfPublishedDepartmentServiceLookup>();
        services.AddScoped<ICareerApplicationAcceptanceStore, EfCareerApplicationAcceptanceStore>();
        services.AddScoped<IServiceRequestAcceptanceStore, EfServiceRequestAcceptanceStore>();
        services.AddScoped<ICareerAcceptanceOutcomeResolver, CareerAcceptanceOutcomeResolver>();
        services.AddScoped<IServiceRequestAcceptanceOutcomeResolver, ServiceRequestAcceptanceOutcomeResolver>();
        services.AddScoped<IReferencedStorageKeyLookup, EfReferencedStorageKeyLookup>();
        services.AddScoped<IAcceptCareerApplication, AcceptCareerApplication>();
        services.AddScoped<IAcceptServiceRequest, AcceptServiceRequest>();

        services.AddHttpClient<ITurnstileVerifier, CloudflareTurnstileVerifier>(
            (provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<SubmissionsOptions>>().Value;
                var timeoutSeconds = options.Turnstile.TimeoutSeconds is > 0
                    ? options.Turnstile.TimeoutSeconds.Value
                    : 5;
                client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            });

        RegisterBlobStorage(services, environment);

        services.AddSingleton<IClientPartitionHasher, ClientPartitionHasher>();
        return services;
    }

    private static void RegisterBlobStorage(IServiceCollection services, IHostEnvironment environment)
    {
        services.AddSingleton<IQuarantineBlobStorage>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<SubmissionsOptions>>().Value;
            var logger = provider.GetRequiredService<ILogger<AzureQuarantineBlobStorage>>();
            if (environment.IsProduction())
            {
                if (options.Blob.UseDevelopmentEmulator
                    || !Uri.TryCreate(options.Blob.ServiceUri, UriKind.Absolute, out _))
                {
                    return new UnconfiguredQuarantineBlobStorage();
                }

                try
                {
                    return new AzureQuarantineBlobStorage(
                        AzureQuarantineBlobStorage.CreateProductionClient(options),
                        provider.GetRequiredService<IOptions<SubmissionsOptions>>(),
                        logger,
                        AzureQuarantineBlobStorage.CreateProductionReleaseClient(options));
                }
                catch (InvalidOperationException)
                {
                    // Invalid production URI must not prevent Host startup; readiness fails closed.
                    return new UnconfiguredQuarantineBlobStorage();
                }
            }

            var developmentClient = AzureQuarantineBlobStorage.TryCreateDevelopmentClient(options, environment);
            if (developmentClient is null)
            {
                return new UnconfiguredQuarantineBlobStorage();
            }

            return new AzureQuarantineBlobStorage(
                developmentClient,
                provider.GetRequiredService<IOptions<SubmissionsOptions>>(),
                logger,
                AzureQuarantineBlobStorage.TryCreateDevelopmentReleaseClient(options, environment));
        });
    }
}

internal sealed class ClientPartitionHasher : IClientPartitionHasher
{
    private readonly string _pepper;

    public ClientPartitionHasher(IOptions<SubmissionsOptions> options)
    {
        _pepper = options.Value.RateLimiting.PartitionPepper ?? string.Empty;
    }

    public string Hash(string? clientAddress)
    {
        var material = string.IsNullOrWhiteSpace(clientAddress) ? "unknown" : clientAddress.Trim();
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(material + "|" + _pepper));
        return Convert.ToHexString(bytes)[..16].ToLowerInvariant();
    }
}
