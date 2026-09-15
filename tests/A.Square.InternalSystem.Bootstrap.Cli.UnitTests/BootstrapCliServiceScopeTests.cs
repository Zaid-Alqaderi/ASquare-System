using A.Square.InternalSystem.Bootstrap.Cli;
using A.Square.InternalSystem.Employment.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Bootstrap.Cli.UnitTests;

public sealed class BootstrapCliServiceScopeTests
{
    [Fact]
    public void Root_provider_rejects_scoped_service_resolution()
    {
        using var host = CreateProbeHost();

        var exception = Assert.Throws<InvalidOperationException>(
            () => host.Services.GetRequiredService<ScopedProbe>());

        Assert.Contains("Cannot resolve scoped service", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("ICompanyWorkforceBootstrapService")]
    [InlineData("ICompanyIdentityLinkBootstrapService")]
    [InlineData("IDevelopmentSampleDataService")]
    [InlineData("InternalSystemDbContext")]
    public async Task Di_backed_command_helpers_resolve_named_scoped_dependencies_only_inside_scope(
        string dependencyName)
    {
        using var host = CreateProbeHost(services =>
        {
            services.AddScoped<ICompanyWorkforceBootstrapService, FakeWorkforceBootstrapService>();
            services.AddScoped<ICompanyIdentityLinkBootstrapService, FakeIdentityLinkBootstrapService>();
            services.AddScoped<IDevelopmentSampleDataService, FakeSampleDataService>();
            services.AddScoped<InternalSystemDbContextProbe>();
        });

        Assert.Throws<InvalidOperationException>(() => ResolveNamedFromRoot(host.Services, dependencyName));

        var resolvedInsideScope = false;
        await BootstrapCliServiceScope.ExecuteAsync(host, services =>
        {
            var value = ResolveNamedFromScope(services, dependencyName);
            Assert.NotNull(value);
            resolvedInsideScope = true;
            return Task.FromResult(0);
        });

        Assert.True(resolvedInsideScope);
    }

    [Fact]
    public async Task ExecuteAsync_disposes_scope_after_command_completes()
    {
        using var host = CreateProbeHost();

        ScopedProbe? captured = null;
        await BootstrapCliServiceScope.ExecuteAsync(host, services =>
        {
            captured = services.GetRequiredService<ScopedProbe>();
            Assert.False(captured.IsDisposed);
            return Task.FromResult(0);
        });

        Assert.NotNull(captured);
        Assert.True(captured.IsDisposed);
    }

    [Fact]
    public async Task ExecuteAsync_keeps_scope_alive_for_entire_async_command()
    {
        using var host = CreateProbeHost();

        await BootstrapCliServiceScope.ExecuteAsync(host, async services =>
        {
            var first = services.GetRequiredService<ScopedProbe>();
            await Task.Yield();
            var second = services.GetRequiredService<ScopedProbe>();
            Assert.Same(first, second);
            Assert.False(first.IsDisposed);
            return 0;
        });
    }

    [Theory]
    [InlineData(CompanyBootstrapOutcomeKind.Success, 0)]
    [InlineData(CompanyBootstrapOutcomeKind.UnexpectedFailure, 1)]
    [InlineData(CompanyBootstrapOutcomeKind.ValidationFailed, 2)]
    [InlineData(CompanyBootstrapOutcomeKind.DriftConflict, 3)]
    [InlineData(CompanyBootstrapOutcomeKind.EnvironmentRefused, 4)]
    [InlineData(CompanyBootstrapOutcomeKind.LockBusy, 5)]
    [InlineData(CompanyBootstrapOutcomeKind.PartialCompletion, 6)]
    public void Exit_code_mappings_remain_unchanged(CompanyBootstrapOutcomeKind outcome, int expected)
    {
        Assert.Equal(expected, BootstrapCliExitCodes.Map(outcome));
    }

    [Fact]
    public async Task Migrate_refuses_Production_before_database_work()
    {
        var previousDotnet = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        var previousAspNet = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Production");

        try
        {
            var exit = await Program.Main(["migrate", "--confirm-dev-migrate"]);
            Assert.Equal(4, exit);
        }
        finally
        {
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousDotnet);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", previousAspNet);
        }
    }

    [Fact]
    public void Program_source_never_resolves_scoped_services_from_root_provider()
    {
        var programPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "..",
            "..",
            "..",
            "..",
            "..",
            "src",
            "Tools",
            "A.Square.InternalSystem.Bootstrap.Cli",
            "Program.cs"));
        Assert.True(File.Exists(programPath), $"Missing Program.cs at {programPath}");

        var source = File.ReadAllText(programPath);
        Assert.DoesNotContain("host.Services.GetRequiredService", source, StringComparison.Ordinal);
        Assert.Contains("BootstrapCliServiceScope.ExecuteAsync", source, StringComparison.Ordinal);
        Assert.Contains("CreateAsyncScope", File.ReadAllText(Path.Combine(
            Path.GetDirectoryName(programPath)!,
            "BootstrapCliServiceScope.cs")), StringComparison.Ordinal);
    }

    private static IHost CreateProbeHost(Action<IServiceCollection>? configure = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Development,
        });
        builder.Services.AddScoped<ScopedProbe>();
        configure?.Invoke(builder.Services);
        return builder.Build();
    }

    private static object ResolveNamedFromRoot(IServiceProvider root, string dependencyName) =>
        dependencyName switch
        {
            "ICompanyWorkforceBootstrapService" => root.GetRequiredService<ICompanyWorkforceBootstrapService>(),
            "ICompanyIdentityLinkBootstrapService" => root.GetRequiredService<ICompanyIdentityLinkBootstrapService>(),
            "IDevelopmentSampleDataService" => root.GetRequiredService<IDevelopmentSampleDataService>(),
            "InternalSystemDbContext" => root.GetRequiredService<InternalSystemDbContextProbe>(),
            _ => throw new ArgumentOutOfRangeException(nameof(dependencyName), dependencyName, null),
        };

    private static object ResolveNamedFromScope(IServiceProvider scope, string dependencyName) =>
        ResolveNamedFromRoot(scope, dependencyName);

    private sealed class ScopedProbe : IAsyncDisposable, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class InternalSystemDbContextProbe;

    private sealed class FakeWorkforceBootstrapService : ICompanyWorkforceBootstrapService
    {
        public Task<CompanyBootstrapResult> ExecuteAsync(
            CompanyManifest manifest,
            CompanyBootstrapMode mode,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CompanyBootstrapResult.Success("fake", 0, 0));
    }

    private sealed class FakeIdentityLinkBootstrapService : ICompanyIdentityLinkBootstrapService
    {
        public Task<CompanyBootstrapResult> ExecuteAsync(
            CompanyManifest manifest,
            CompanyBootstrapMode mode,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(CompanyBootstrapResult.Success("fake", 0, 0));
    }

    private sealed class FakeSampleDataService : IDevelopmentSampleDataService
    {
        public Task<CompanyBootstrapResult> SeedAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(CompanyBootstrapResult.Success("fake", 0, 0));
    }
}
