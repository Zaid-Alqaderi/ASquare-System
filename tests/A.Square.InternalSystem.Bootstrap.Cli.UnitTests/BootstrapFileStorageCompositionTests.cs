using A.Square.InternalSystem.Bootstrap.Cli;
using A.Square.InternalSystem.Employment.Application;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Infrastructure;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Bootstrap.Cli.UnitTests;

public sealed class BootstrapFileStorageCompositionTests
{
    [Fact]
    public void Bootstrap_composition_root_builds_and_resolves_files_services_without_touching_storage()
    {
        using var host = BuildBootstrapHost();

        using var scope = host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IFileObjectStore>();
        var scanner = scope.ServiceProvider.GetRequiredService<IFileScanner>();
        var commands = scope.ServiceProvider.GetRequiredService<IFilesRepositoryCommandService>();
        var queries = scope.ServiceProvider.GetRequiredService<IFilesRepositoryQueryService>();
        var workforce = scope.ServiceProvider.GetRequiredService<ICompanyWorkforceBootstrapService>();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();

        Assert.IsType<BackblazeB2ObjectStore>(store);
        Assert.IsType<DevelopmentFileScanner>(scanner);
        Assert.NotNull(commands);
        Assert.NotNull(queries);
        Assert.NotNull(workforce);
        Assert.NotNull(database);
    }

    [Fact]
    public void Migrate_and_workforce_dependencies_resolve_without_usable_file_store()
    {
        using var host = BuildBootstrapHost();
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.IsType<BackblazeB2ObjectStore>(services.GetRequiredService<IFileObjectStore>());
        Assert.IsType<DevelopmentFileScanner>(services.GetRequiredService<IFileScanner>());
        var database = services.GetRequiredService<InternalSystemDbContext>();
        Assert.Contains(
            database.Database.GetMigrations(),
            migrationId => migrationId.Contains("AddFilesRepository", StringComparison.Ordinal));
        Assert.NotNull(services.GetRequiredService<ICompanyWorkforceBootstrapService>());
        Assert.NotNull(services.GetRequiredService<IFilesRepositoryCommandService>());
        Assert.NotNull(services.GetRequiredService<IFilesRepositoryQueryService>());
    }

    private static IHost BuildBootstrapHost()
    {
        var previousConnection = Environment.GetEnvironmentVariable("ConnectionStrings__InternalDatabase");
        var previousDotnet = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        var previousAspNet = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", Environments.Development);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", Environments.Development);
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__InternalDatabase",
            "Host=127.0.0.1;Port=5433;Database=a_square_bootstrap_composition_probe;Username=probe;Password=probe");

        // Tooling composition never validates or calls out to B2 (see FileStorageCompositionKind.ToolingHost),
        // but IFileObjectStore still resolves to BackblazeB2ObjectStore, whose constructor requires a
        // non-empty bucket name; these placeholders satisfy that without any network access.
        Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__KeyId", "test-key-id");
        Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__ApplicationKey", "test-application-key");
        Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__BucketName", "test-bucket");
        Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__Endpoint", "s3.us-west-002.backblazeb2.com");
        Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__Region", "us-west-002");

        try
        {
            var builder = Program.CreateHostBuilderForTests();
            return builder.Build();
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__InternalDatabase", previousConnection);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousDotnet);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", previousAspNet);
            Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__KeyId", null);
            Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__ApplicationKey", null);
            Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__BucketName", null);
            Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__Endpoint", null);
            Environment.SetEnvironmentVariable("FileStorage__BackblazeB2__Region", null);
        }
    }
}
