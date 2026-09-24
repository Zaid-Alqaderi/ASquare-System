using A.Square.InternalSystem.FileStorage.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

/// <summary>
/// Selects how File Storage adapters are validated for a process.
/// </summary>
public enum FileStorageCompositionKind
{
    /// <summary>
    /// API Host: storage root and scanner configuration are validated at startup.
    /// </summary>
    ApplicationHost = 0,

    /// <summary>
    /// CLI/tools: the same adapters are registered but nothing is validated or touched until used, so
    /// DI validates without a storage root or a scanner.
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
            .Bind(configuration.GetSection(FileStorageOptions.SectionName))
            .PostConfigure(options =>
            {
                if (string.IsNullOrWhiteSpace(options.RootPath))
                {
                    return;
                }

                var combined = Path.IsPathRooted(options.RootPath)
                    ? options.RootPath
                    : Path.Combine(environment.ContentRootPath, options.RootPath);
                options.ResolvedRootFullPath = Path.GetFullPath(combined);
            });

        services.TryAddSingleton(TimeProvider.System);

        if (compositionKind == FileStorageCompositionKind.ApplicationHost)
        {
            services.AddOptions<FileStorageOptions>()
                .Validate(
                    options => !string.IsNullOrWhiteSpace(options.RootPath),
                    "FileStorage:RootPath must be supplied through configuration.")
                .Validate(
                    options => !string.IsNullOrWhiteSpace(options.ResolvedRootFullPath),
                    "FileStorage root path could not be resolved.")
                .Validate(
                    options => ScannerConfigurationIsValid(options.Scanner, relaxed),
                    "FileStorage:Scanner requires Provider=ClamAv with Host, a Port from 1 to 65535 and "
                    + "TimeoutSeconds of at least 1 outside Development/Testing (the Development provider is not allowed there).")
                .ValidateOnStart();
        }

        // One object store, the local /storage implementation, in every environment including Production.
        services.AddSingleton<IFileObjectStore>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value;
            return new LocalFileSystemObjectStore(options.ResolvedRootFullPath, options.ContainerName);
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
