using A.Square.InternalSystem.Modules.Files.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Modules.Files.Infrastructure;

public static class FilesInfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddFilesInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environment);

        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        services.AddSingleton<FileVisibilityPolicy>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value;
            return new FileVisibilityPolicy
            {
                AdministrationCommitteeCode = options.AdministrationCommitteeCode,
            };
        });
        services.AddSingleton<IEntityModelContributor, FilesEntityModelContributor>();
        services.AddSingleton<FileUploadPolicy>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value;
            var allowedExtensions = options.AllowedExtensions ?? [];
            var allowedContentTypes = options.AllowedContentTypes ?? [];
            return new FileUploadPolicy
            {
                MaxFileSizeBytes = options.MaxFileSizeBytes,
                MaxOriginalFileNameLength = options.MaxOriginalFileNameLength,
                MaxDisplayNameLength = options.MaxDisplayNameLength,
                MaxDescriptionLength = options.MaxDescriptionLength,
                AllowedExtensions = allowedExtensions
                    .Select(extension => extension.StartsWith('.') ? extension.ToLowerInvariant() : $".{extension.ToLowerInvariant()}")
                    .ToHashSet(StringComparer.OrdinalIgnoreCase),
                AllowedContentTypes = allowedContentTypes
                    .Select(contentType => contentType.Trim().ToLowerInvariant())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase),
            };
        });
        services.AddSingleton<FileValidator>();
        services.AddSingleton<IArchivedFileAccessPolicy, PendingArchivedFileAccessPolicy>();
        services.AddScoped<IFilesRepository, EfFilesRepository>();
        services.AddScoped<EfEmployeeAuthorization>();
        services.AddScoped<IEmployeeAuthorization>(provider => provider.GetRequiredService<EfEmployeeAuthorization>());
        services.AddScoped<IEmployeeIdentityResolver>(provider => provider.GetRequiredService<EfEmployeeAuthorization>());
        services.AddScoped<IFilesService, FileRepositoryService>();
        services.AddSingleton<IFileObjectStore>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<FileStorageOptions>>();
            if (!options.Value.UseDevelopmentEmulator
                && !Uri.TryCreate(options.Value.ServiceUri, UriKind.Absolute, out _))
            {
                return new UnconfiguredFileObjectStore();
            }

            try
            {
                var client = AzureBlobFileObjectStore.CreateClient(options.Value, environment);
                return new AzureBlobFileObjectStore(
                    client,
                    options,
                    provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<AzureBlobFileObjectStore>>());
            }
            catch (InvalidOperationException)
            {
                return new UnconfiguredFileObjectStore();
            }
        });
        services.AddSingleton<IFileScanner>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<FileStorageOptions>>().Value;
            return environment.IsDevelopment()
                ? new DevelopmentCleanFileScanner(options.AllowDevelopmentCleanScan)
                : new FailClosedFileScanner();
        });

        return services;
    }
}
