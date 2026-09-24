using A.Square.InternalSystem.Bootstrap.Cli;
using A.Square.InternalSystem.Employment.Application;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace A.Square.InternalSystem.Bootstrap.Cli.UnitTests;

public sealed class BootstrapEmploymentPortalCompositionTests
{
    [Fact]
    public void Bootstrap_composition_resolves_employment_portal_and_organization_migration()
    {
        using var host = BuildBootstrapHost();
        using var scope = host.Services.CreateScope();
        var services = scope.ServiceProvider;

        Assert.NotNull(services.GetRequiredService<ICompanyWorkforceBootstrapService>());
        Assert.NotNull(services.GetRequiredService<IEmploymentPortalCommandService>());
        Assert.NotNull(services.GetRequiredService<IEmploymentPortalQueryService>());

        var database = services.GetRequiredService<InternalSystemDbContext>();
        Assert.Contains(
            database.Database.GetMigrations(),
            migrationId => migrationId.Contains("OrganizationEmploymentOperations", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Bootstrap_cli_help_exits_zero()
    {
        var previousOut = Console.Out;
        var previousErr = Console.Error;
        await using var stdout = new StringWriter();
        await using var stderr = new StringWriter();
        Console.SetOut(stdout);
        Console.SetError(stderr);
        try
        {
            var exitCode = await Program.Main(["--help"]);
            Assert.Equal(0, exitCode);
            var combined = stdout.ToString() + stderr.ToString();
            Assert.Contains("company-workforce", combined, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            Console.SetOut(previousOut);
            Console.SetError(previousErr);
        }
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
            "Host=127.0.0.1;Port=5433;Database=a_square_bootstrap_ep_probe;Username=probe;Password=probe");

        try
        {
            return Program.CreateHostBuilderForTests().Build();
        }
        finally
        {
            Environment.SetEnvironmentVariable("ConnectionStrings__InternalDatabase", previousConnection);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", previousDotnet);
            Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", previousAspNet);
        }
    }
}
