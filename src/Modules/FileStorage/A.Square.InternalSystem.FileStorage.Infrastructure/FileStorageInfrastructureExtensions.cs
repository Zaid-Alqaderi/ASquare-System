using Amazon.Runtime;
using Amazon.S3;
using A.Square.InternalSystem.FileStorage.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

/// <summary>
/// Selects how File Storage adapters are validated for a process.
/// </summary>
public enum FileStorageCompositionKind
{
    /// <summary>
    /// API Host: Backblaze B2 and scanner configuration are validated at startup.
    /// </summary>
    ApplicationHost = 0,

    /// <summary>
    /// CLI/tools: the same adapters are registered but nothing is validated or touched until used, so
    /// DI validates without B2 credentials or a scanner.
    /// </summary>
    ToolingHost = 1,
}

public static class FileStorageInfrastructureExtensions
{
    public static IServiceCollection AddFileStorageInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment) =>
        AddFileStorageInfrastructure(
            services,
            configuration,
            environment,
            FileStorageCompositionKind.ApplicationHost);

    public static IServiceCollection AddFileStorageInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment,
        FileStorageCompositionKind compositionKind)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        var relaxed = environment.IsDevelopment() || environment.IsEnvironment("Testing");

        services.AddOptions<FileStorageOptions>()
            .Bind(configuration.GetSection(FileStorageOptions.SectionName));

        services.TryAddSingleton(TimeProvider.System);

        if (compositionKind == FileStorageCompositionKind.ApplicationHost)
        {
            services.AddOptions<FileStorageOptions>()
                .Validate(
                    options => ScannerConfigurationIsValid(options.Scanner, relaxed),
                    "FileStorage:Scanner requires Provider=ClamAv with Host, a Port from 1 to 65535 and "
                    + "TimeoutSeconds of at least 1 outside Development/Testing (the Development provider is not allowed there).")
                .Validate(
                    options => BackblazeB2ConfigurationIsValid(options.BackblazeB2),
                    "FileStorage:BackblazeB2 requires KeyId, ApplicationKey, BucketName, Endpoint and Region "
                    + "in every environment — there is no local-disk fallback.")
                .ValidateOnStart();
        }

        // The single object store for Files Repository, Reports, Chat attachments, Website Submissions
        // and Profiles avatars: Backblaze B2 over its S3-compatible API, in every environment including
        // Development/Testing. File bytes never touch local disk.
        services.AddSingleton<IAmazonS3>(provider =>
        {
            var b2 = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value.BackblazeB2;
            var credentials = new BasicAWSCredentials(b2.KeyId, b2.ApplicationKey);
            var config = new AmazonS3Config
            {
                ServiceURL = $"https://{b2.Endpoint}",
                ForcePathStyle = true,
                AuthenticationRegion = b2.Region,
            };
            return new AmazonS3Client(credentials, config);
        });
        services.AddSingleton<IFileObjectStore>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value;
            return new BackblazeB2ObjectStore(
                provider.GetRequiredService<IAmazonS3>(),
                options.BackblazeB2.BucketName!,
                options.ContainerName,
                provider.GetRequiredService<ILogger<BackblazeB2ObjectStore>>());
        });

        // One scanner. ClamAV everywhere; the EICAR-aware development scanner only in Development/Testing.
        services.AddSingleton<IFileScanner>(provider =>
        {
            var scanner = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value.Scanner;
            if (ScannerConfigurationIsValid(scanner, relaxed: false))
            {
                return ActivatorUtilities.CreateInstance<ClamAvFileScanner>(provider);
            }

            if (relaxed && IsRelaxedProvider(scanner))
            {
                return new DevelopmentFileScanner();
            }

            throw new InvalidOperationException(
                "File scanning requires FileStorage:Scanner:Provider=ClamAv with Host, Port and TimeoutSeconds outside Development/Testing.");
        });

        return services;
    }

    private static bool BackblazeB2ConfigurationIsValid(BackblazeB2Options b2) =>
        !string.IsNullOrWhiteSpace(b2.KeyId)
        && !string.IsNullOrWhiteSpace(b2.ApplicationKey)
        && !string.IsNullOrWhiteSpace(b2.BucketName)
        && !string.IsNullOrWhiteSpace(b2.Endpoint)
        && !string.IsNullOrWhiteSpace(b2.Region);

    private static bool ScannerConfigurationIsValid(FileScannerOptions scanner, bool relaxed)
    {
        if (string.Equals(scanner.Provider?.Trim(), FileScannerOptions.ClamAvProvider, StringComparison.OrdinalIgnoreCase))
        {
            return !string.IsNullOrWhiteSpace(scanner.Host)
                && scanner.Port is >= 1 and <= 65535
                && scanner.TimeoutSeconds >= 1;
        }

        return relaxed && IsRelaxedProvider(scanner);
    }

    private static bool IsRelaxedProvider(FileScannerOptions scanner)
    {
        var provider = scanner.Provider?.Trim();
        return string.IsNullOrWhiteSpace(provider)
            || string.Equals(provider, FileScannerOptions.DevelopmentProvider, StringComparison.OrdinalIgnoreCase);
    }
}
