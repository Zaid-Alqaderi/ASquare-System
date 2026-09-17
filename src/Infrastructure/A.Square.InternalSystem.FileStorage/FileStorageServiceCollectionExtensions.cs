using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.FileStorage;

public static class FileStorageServiceCollectionExtensions
{
    public static IServiceCollection AddFileStorageInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.AddOptions<FileStorageOptions>()
            .Bind(configuration.GetSection(FileStorageOptions.SectionName))
            .PostConfigure(options =>
            {
                var combined = Path.IsPathRooted(options.RootPath)
                    ? options.RootPath
                    : Path.Combine(environment.ContentRootPath, options.RootPath);
                options.ResolvedRootFullPath = Path.GetFullPath(combined);
            })
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.RootPath),
                "FileStorage:RootPath must be supplied through configuration.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.ResolvedRootFullPath),
                "FileStorage root path could not be resolved.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        return services;
    }
}
