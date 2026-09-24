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
        var probeRoot = Path.Combine(
            Path.GetTempPath(),
            "a-square-bootstrap-files-probe",
            Guid.NewGuid().ToString("N"));
        Assert.False(Directory.Exists(probeRoot));

        using var host = BuildBootstrapHost(probeRoot);

        Assert.False(Directory.Exists(probeRoot));

        using var scope = host.Services.CreateScope();
        var store = scope.ServiceProvider.GetRequiredService<IFileObjectStore>();
        var scanner = scope.ServiceProvider.GetRequiredService<IFileScanner>();
        var commands = scope.ServiceProvider.GetRequiredService<IFilesRepositoryCommandService>();
        var queries = scope.ServiceProvider.GetRequiredService<IFilesRepositoryQueryService>();
        var workforce = scope.ServiceProvider.GetRequiredService<ICompanyWorkforceBootstrapService>();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();

        Assert.IsType<LocalFileSystemObjectStore>(store);
        Assert.IsType<DevelopmentFileScanner>(scanner);
        Assert.NotNull(commands);
        Assert.NotNull(queries);
        Assert.NotNull(workforce);
        Assert.NotNull(database);
        Assert.False(Directory.Exists(probeRoot));
    }

    [Fact]
    public void Migrate_and_workforce_dependencies_resolve_without_usable_file_store()
    {
        using var host = BuildBootstrapHost(localRootProbe: null);
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.IsType<LocalFileSystemObjectStore>(services.GetRequiredService<IFileObjectStore>());
        Assert.IsType<DevelopmentFileScanner>(services.GetRequiredService<IFileScanner>());
        var database = services.GetRequiredService<InternalSystemDbContext>();
        Assert.Contains(
            database.Database.GetMigrations(),
            migrationId => migrationId.Contains("AddFilesRepository", StringComparison.Ordinal));
        Assert.NotNull(services.GetRequiredService<ICompanyWorkforceBootstrapService>());
        Assert.NotNull(services.GetRequiredService<IFilesRepositoryCommandService>());
        Assert.NotNull(services.GetRequiredService<IFilesRepositoryQueryService>());
    }

    [Fact]
    public async Task Building_bootstrap_provider_does_not_create_default_local_storage_directory()
    {
        var defaultRoot = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "A-Square-InternalSystem",
            "file-storage");
        var marker = Path.Combine(defaultRoot, $".bootstrap-composition-probe-{Guid.NewGuid():N}");
        var existedBefore = Directory.Exists(defaultRoot);

        using (BuildBootstrapHost(localRootProbe: null))
        {
            Assert.Equal(existedBefore, Directory.Exists(defaultRoot));
            Assert.False(File.Exists(marker));
        }

        Assert.Equal(existedBefore, Directory.Exists(defaultRoot));
        Assert.False(File.Exists(marker));
        await Task.CompletedTask;
    }

    private static IHost BuildBootstrapHost(string? localRootProbe)
    {
        var previousConnection = Environment.GetEnvironmentVariable("ConnectionStrings__InternalDatabase");
        var previousDotnet = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        var previousAspNet = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", Environments.Development);
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", Environments.Development);
        Environment.SetEnvironmentVariable(
            "ConnectionStrings__InternalDatabase",
            "Host=127.0.0.1;Port=5433;Database=a_square_bootstrap_composition_probe;Username=probe;Password=probe");
        if (localRootProbe is not null)
        {
            Environment.SetEnvironmentVariable("FileStorage__RootPath", localRootProbe);
        }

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
            Environment.SetEnvironmentVariable("FileStorage__RootPath", null);
        }
    }
}
