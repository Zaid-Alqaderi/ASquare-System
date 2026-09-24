using A.Square.InternalSystem.FileStorage;
using A.Square.InternalSystem.FileStorage.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FileStorage.Infrastructure;

/// <summary>
/// Selects how File Storage adapters are composed for a process.
/// </summary>
public enum FileStorageCompositionKind
{
    /// <summary>
    /// API Host: Development/Testing may use the local-filesystem adapter; Production uses Azure or fails closed.
    /// </summary>
    ApplicationHost = 0,

    /// <summary>
    /// CLI/tools: always register fail-closed adapters so DI validates without Azure or local roots.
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

        if (compositionKind == FileStorageCompositionKind.ToolingHost)
        {
            services.AddSingleton<IFileObjectStore, UnconfiguredFileObjectStore>();
            services.AddSingleton<IFileScanner, FailClosedFileScanner>();
            return services;
        }

        services.AddOptions<FileStorageOptions>()
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.RootPath),
                "FileStorage:RootPath must be supplied through configuration.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ResolvedRootFullPath),
                "FileStorage root path could not be resolved.")
            .ValidateOnStart();

        services.AddSingleton<IFileStorage, LocalFileStorage>();

        services.AddSingleton<IFileObjectStore>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value;
            var allowLocalAdapter = environment.IsDevelopment() || environment.IsEnvironment("Testing");

            // Production never uses the local-filesystem adapter, even if misconfigured.
            if (allowLocalAdapter)
            {
                var root = options.LocalRootPath;
                if (string.IsNullOrWhiteSpace(root))
                {
                    root = !string.IsNullOrWhiteSpace(options.ResolvedRootFullPath)
                        ? options.ResolvedRootFullPath
                        : Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "A-Square-InternalSystem",
                            "file-storage");
                }

                return new LocalFileSystemObjectStore(root, options.ContainerName);
            }

            if (options.UseLocalFileSystem ||
                !Uri.TryCreate(options.ServiceUri, UriKind.Absolute, out _))
            {
                return new UnconfiguredFileObjectStore();
            }

            try
            {
                var client = AzureBlobFileObjectStore.CreateClient(options, environment);
                return new AzureBlobFileObjectStore(
                    client,
                    provider.GetRequiredService<IOptions<FileStorageOptions>>(),
                    provider.GetRequiredService<ILogger<AzureBlobFileObjectStore>>());
            }
            catch (InvalidOperationException)
            {
                return new UnconfiguredFileObjectStore();
            }
        });

        services.AddSingleton<IFileScanner>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value;
            // Development clean scanner is never registered outside Development/Testing.
            if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
            {
                return new DevelopmentCleanFileScanner(options.AllowDevelopmentCleanScan);
            }

            return new FailClosedFileScanner();
        });

        return services;
    }
}
