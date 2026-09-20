using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Application;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;

namespace A.Square.InternalSystem.FunctionalTests;

public sealed class InternalSystemWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithDatabase("a_square_internal_functional_tests")
        .WithUsername("postgres")
        .WithPassword("testcontainers-only")
        .Build();

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync(TestContext.Current.CancellationToken);
        await using var context = CreateDbContext(_container.GetConnectionString());
        await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
    }

    ValueTask IAsyncDisposable.DisposeAsync() => new(DisposeContainerAndFactoryAsync());

    public WebApplicationFactory<Program> WithVerifiedIdentity(string provider, string? tenantId, string subjectId) =>
        WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IExternalRequestIdentityAccessor>();
                services.AddSingleton<IExternalRequestIdentityAccessor>(
                    new VerifiedExternalRequestIdentityAccessor(provider, tenantId, subjectId));
            }));

    /// <summary>
    /// Same verified-identity override as <see cref="WithVerifiedIdentity"/>, plus a recording decorator around
    /// <see cref="IProfileUpdateService"/>. Target-loading mutators (<c>UpdateSelfAsync</c>/<c>UpdateAsCeoAsync</c>)
    /// increment <see cref="ProfileUpdateCallRecorder.TargetMutatingCalls"/>; Denied-only recording increments
    /// <see cref="ProfileUpdateCallRecorder.DeniedCalls"/>. Proves auth-before-load without production test hooks.
    /// </summary>
    public (WebApplicationFactory<Program> Factory, ProfileUpdateCallRecorder Recorder) WithVerifiedIdentityAndUpdateRecorder(
        string provider,
        string? tenantId,
        string subjectId)
    {
        var recorder = new ProfileUpdateCallRecorder();
        var factory = WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IExternalRequestIdentityAccessor>();
                services.AddSingleton<IExternalRequestIdentityAccessor>(
                    new VerifiedExternalRequestIdentityAccessor(provider, tenantId, subjectId));
                services.AddSingleton(recorder);
                services.RemoveAll<IProfileUpdateService>();
                services.AddScoped<DatabaseProfileUpdateService>();
                services.AddScoped<IProfileUpdateService>(sp =>
                    new RecordingProfileUpdateService(
                        sp.GetRequiredService<DatabaseProfileUpdateService>(),
                        sp.GetRequiredService<ProfileUpdateCallRecorder>()));
            }));
        return (factory, recorder);
    }

    public string FileStorageRootPath { get; } =
        Path.Combine(Path.GetTempPath(), "a-square-functional-files", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(FileStorageRootPath);
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:InternalDatabase"] = _container.GetConnectionString(),
                ["FileStorage:UseLocalFileSystem"] = "true",
                ["FileStorage:AllowDevelopmentCleanScan"] = "true",
                ["FileStorage:ContainerName"] = "internal-files",
                ["FileStorage:LocalRootPath"] = FileStorageRootPath,
            }));
    }

    private static InternalSystemDbContext CreateDbContext(string connectionString)
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql(connectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            })
            .Options;
        return new InternalSystemDbContext(options, InternalModelConfigurationCatalog.CreateApprovedContributors());
    }

    private async Task DisposeContainerAndFactoryAsync()
    {
        await _container.DisposeAsync();
        await base.DisposeAsync();
    }
}

internal sealed class VerifiedExternalRequestIdentityAccessor(
    string provider,
    string? tenantId,
    string subjectId) : IExternalRequestIdentityAccessor
{
    public ValueTask<ExternalRequestIdentity> ReadAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(new ExternalRequestIdentity(true, provider, tenantId, subjectId));
}

/// <summary>
/// Counts profile update-service entry points. Target-mutating methods load the profile; Denied does not.
/// </summary>
public sealed class ProfileUpdateCallRecorder
{
    private int _targetMutatingCalls;
    private int _deniedCalls;

    public int TargetMutatingCalls => Volatile.Read(ref _targetMutatingCalls);

    public int DeniedCalls => Volatile.Read(ref _deniedCalls);

    public void MarkTargetMutating() => Interlocked.Increment(ref _targetMutatingCalls);

    public void MarkDenied() => Interlocked.Increment(ref _deniedCalls);
}

internal sealed class RecordingProfileUpdateService(
    IProfileUpdateService inner,
    ProfileUpdateCallRecorder recorder) : IProfileUpdateService
{
    public Task<ProfileUpdateResult> UpdateSelfAsync(
        Guid callerEmployeeId,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken = default)
    {
        recorder.MarkTargetMutating();
        return inner.UpdateSelfAsync(callerEmployeeId, patch, cancellationToken);
    }

    public Task<ProfileUpdateResult> UpdateAsCeoAsync(
        Guid callerEmployeeId,
        Guid targetEmployeeId,
        ProfilePatchDocument patch,
        CancellationToken cancellationToken = default)
    {
        recorder.MarkTargetMutating();
        return inner.UpdateAsCeoAsync(callerEmployeeId, targetEmployeeId, patch, cancellationToken);
    }

    public Task<ProfileUpdateResult> RecordUnauthorizedCrossEditAsync(
        Guid actorEmployeeId,
        Guid opaqueResourceId,
        CancellationToken cancellationToken = default)
    {
        recorder.MarkDenied();
        return inner.RecordUnauthorizedCrossEditAsync(actorEmployeeId, opaqueResourceId, cancellationToken);
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class HostCollection : ICollectionFixture<InternalSystemWebApplicationFactory>
{
    public const string Name = "Host foundation";
}
