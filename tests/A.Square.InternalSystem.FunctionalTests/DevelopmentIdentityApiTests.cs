using System.Net;
using System.Net.Http.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Host;
using A.Square.InternalSystem.Host.DevelopmentIdentity;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Profiles.Application;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.FunctionalTests;

[Collection(DevelopmentIdentityCollection.Name)]
public sealed class DevelopmentIdentityApiTests(DevelopmentIdentityWebApplicationFactory factory)
{
    private const string HeaderName = DevelopmentIdentityOptions.DefaultEmployeeNumberHeaderName;

    [Fact]
    public async Task Disabled_adapter_ignores_development_header_and_stays_unauthenticated()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await factory.SeedActiveEmployeeAsync(employeeNumber: $"DEV-{Guid.NewGuid():N}"[..20]);

        await using var disabledFactory = factory.CreateHostFactory(
            environmentName: Environments.Development,
            enabled: false,
            remoteIp: IPAddress.Loopback);
        using var client = disabledFactory.CreateClient();
        client.DefaultRequestHeaders.Add(HeaderName, employee.EmployeeNumber);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/profiles/me", cancellationToken)).StatusCode);

        using var scope = disabledFactory.Services.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IExternalRequestIdentityAccessor>();
        Assert.IsType<UnauthenticatedExternalRequestIdentityAccessor>(accessor);
        var identity = await accessor.ReadAsync(cancellationToken);
        Assert.False(identity.IsAuthenticated);
    }

    [Fact]
    public async Task Missing_header_returns_unauthenticated()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateLoopbackClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/profiles/me", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Duplicate_header_returns_unauthenticated()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await factory.SeedActiveEmployeeAsync(employeeNumber: $"DUP-{Guid.NewGuid():N}"[..20]);
        using var client = factory.CreateLoopbackClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/profiles/me");
        request.Headers.TryAddWithoutValidation(HeaderName, employee.EmployeeNumber);
        request.Headers.TryAddWithoutValidation(HeaderName, employee.EmployeeNumber);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request, cancellationToken)).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad number")]
    [InlineData("has\tcontrol")]
    public async Task Empty_or_malformed_employee_number_returns_unauthenticated(string value)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateLoopbackClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation(HeaderName, value);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/profiles/me", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Unknown_employee_returns_same_unauthenticated_response()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateLoopbackClient();
        client.DefaultRequestHeaders.Add(HeaderName, $"UNKNOWN-{Guid.NewGuid():N}"[..24]);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/profiles/me", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Inactive_employee_returns_same_unauthenticated_response()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var inactive = await factory.SeedEmployeeAsync(
            employeeNumber: $"INACT-{Guid.NewGuid():N}"[..20],
            status: EmploymentStatus.Deactivated,
            roleId: FoundationReferenceData.Roles.EmployeeId);

        using var client = factory.CreateLoopbackClient();
        client.DefaultRequestHeaders.Add(HeaderName, inactive.EmployeeNumber);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/profiles/me", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Active_employee_over_loopback_is_authenticated_as_that_employee()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await factory.SeedActiveEmployeeAsync(employeeNumber: $"ACT-{Guid.NewGuid():N}"[..20]);

        using var client = factory.CreateLoopbackClient();
        client.DefaultRequestHeaders.Add(HeaderName, employee.EmployeeNumber);

        using var response = await client.GetAsync("/api/v1/profiles/me", cancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        Assert.Equal(employee.EmployeeId, document.RootElement.GetProperty("employeeId").GetGuid());
    }

    [Fact]
    public async Task Non_loopback_request_returns_unauthenticated()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await factory.SeedActiveEmployeeAsync(employeeNumber: $"REMOTE-{Guid.NewGuid():N}"[..20]);

        await using var remoteFactory = factory.CreateHostFactory(
            environmentName: Environments.Development,
            enabled: true,
            remoteIp: IPAddress.Parse("203.0.113.10"));
        using var client = remoteFactory.CreateClient();
        client.DefaultRequestHeaders.Add(HeaderName, employee.EmployeeNumber);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/profiles/me", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Forged_role_employee_id_email_and_identity_headers_do_not_grant_access()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var client = factory.CreateLoopbackClient();
        client.DefaultRequestHeaders.Add("X-Role", "CEO");
        client.DefaultRequestHeaders.Add("X-Employee-Id", Guid.NewGuid().ToString("D"));
        client.DefaultRequestHeaders.Add("X-Employee-Number", "forged");
        client.DefaultRequestHeaders.Add("CF-Access-Authenticated-User-Email", "ceo@example.test");
        client.DefaultRequestHeaders.Add("X-Subject", Guid.NewGuid().ToString("N"));

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/profiles/me", cancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Persisted_database_remains_authority_for_roles_and_active_status()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ordinary = await factory.SeedActiveEmployeeAsync(
            employeeNumber: $"ORD-{Guid.NewGuid():N}"[..20],
            roleId: FoundationReferenceData.Roles.EmployeeId);
        var target = await factory.SeedActiveEmployeeAsync(
            employeeNumber: $"TGT-{Guid.NewGuid():N}"[..20],
            roleId: FoundationReferenceData.Roles.EmployeeId);
        var ceo = await factory.SeedActiveEmployeeAsync(
            employeeNumber: $"CEO-{Guid.NewGuid():N}"[..20],
            roleId: FoundationReferenceData.Roles.CeoId);

        using (var ordinaryClient = factory.CreateLoopbackClient())
        {
            ordinaryClient.DefaultRequestHeaders.Add(HeaderName, ordinary.EmployeeNumber);
            using var denied = await ordinaryClient.PatchAsync(
                $"/api/v1/profiles/{target.EmployeeId}",
                JsonContent.Create(new { professionalBiography = "should-deny", rowVersion = await factory.ReadRowVersionAsync(target.EmployeeId) }),
                cancellationToken);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }

        using var ceoClient = factory.CreateLoopbackClient();
        ceoClient.DefaultRequestHeaders.Add(HeaderName, ceo.EmployeeNumber);
        using var allowed = await ceoClient.PatchAsync(
            $"/api/v1/profiles/{target.EmployeeId}",
            JsonContent.Create(new
            {
                professionalBiography = "ceo-dev-edit",
                rowVersion = await factory.ReadRowVersionAsync(target.EmployeeId),
            }),
            cancellationToken);
        Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
    }

    [Fact]
    public async Task Development_authentication_does_not_create_identity_links()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var employee = await factory.SeedActiveEmployeeAsync(
            employeeNumber: $"NOLINK-{Guid.NewGuid():N}"[..20],
            createIdentityLink: false);

        Assert.Equal(0, await factory.CountIdentityLinksAsync(employee.EmployeeId));

        using var client = factory.CreateLoopbackClient();
        client.DefaultRequestHeaders.Add(HeaderName, employee.EmployeeNumber);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.GetAsync("/api/v1/profiles/me", cancellationToken)).StatusCode);

        Assert.Equal(0, await factory.CountIdentityLinksAsync(employee.EmployeeId));
    }
}

[Collection(HostCollection.Name)]
public sealed class DevelopmentIdentityProductionRegistrationTests(InternalSystemWebApplicationFactory factory)
{
    [Fact]
    public void Testing_host_keeps_unauthenticated_fail_closed_accessor()
    {
        using var scope = factory.Services.CreateScope();
        var accessor = scope.ServiceProvider.GetRequiredService<IExternalRequestIdentityAccessor>();
        Assert.IsType<UnauthenticatedExternalRequestIdentityAccessor>(accessor);
    }

    [Fact]
    public async Task Existing_anonymous_and_forged_header_paths_remain_unauthorized()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var anonymous = factory.CreateClient();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);

        using var forged = factory.CreateClient();
        forged.DefaultRequestHeaders.Add(DevelopmentIdentityOptions.DefaultEmployeeNumberHeaderName, "E-001");
        forged.DefaultRequestHeaders.Add("X-Role", "CEO");
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await forged.GetAsync("/api/v1/profiles", cancellationToken)).StatusCode);
    }
}

public sealed class DevelopmentIdentityStartupGuardTests
{
    [Fact]
    public void Enabling_adapter_outside_Development_fails_startup()
    {
        using var productionFactory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(Environments.Production);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:InternalDatabase"] =
                        "Host=127.0.0.1;Port=1;Database=unused;Username=none;Password=none;Timeout=1",
                    ["DevelopmentIdentity:Enabled"] = "true",
                }));
        });

        var exception = Assert.Throws<OptionsValidationException>(() =>
        {
            _ = productionFactory.Services.GetRequiredService<IOptions<DevelopmentIdentityOptions>>().Value;
        });
        Assert.Contains("DevelopmentIdentity:Enabled", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Development", exception.Message, StringComparison.Ordinal);
    }
}

public sealed class DevelopmentIdentityWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly Testcontainers.PostgreSql.PostgreSqlContainer _container =
        new Testcontainers.PostgreSql.PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("a_square_internal_dev_identity_tests")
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

    public HttpClient CreateLoopbackClient() => CreateClient();

    public WebApplicationFactory<Program> CreateHostFactory(
        string environmentName,
        bool enabled,
        IPAddress remoteIp) =>
        WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environmentName);
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:InternalDatabase"] = _container.GetConnectionString(),
                    ["DevelopmentIdentity:Enabled"] = enabled ? "true" : "false",
                    ["DevelopmentIdentity:EmployeeNumberHeaderName"] =
                        DevelopmentIdentityOptions.DefaultEmployeeNumberHeaderName,
                }));
            // Prefer IStartupFilter: additional builder.Configure callbacks replace the WebApplication pipeline.
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<IStartupFilter>(new FixedRemoteIpStartupFilter(remoteIp));
            });
        });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environments.Development);
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:InternalDatabase"] = _container.GetConnectionString(),
                ["DevelopmentIdentity:Enabled"] = "true",
                ["DevelopmentIdentity:EmployeeNumberHeaderName"] =
                    DevelopmentIdentityOptions.DefaultEmployeeNumberHeaderName,
            }));
    }

    public Task<SeededDevelopmentEmployee> SeedActiveEmployeeAsync(
        string employeeNumber,
        Guid? roleId = null,
        bool createIdentityLink = false) =>
        SeedEmployeeAsync(
            employeeNumber,
            EmploymentStatus.Active,
            roleId ?? FoundationReferenceData.Roles.EmployeeId,
            createIdentityLink);

    public async Task<SeededDevelopmentEmployee> SeedEmployeeAsync(
        string employeeNumber,
        EmploymentStatus status,
        Guid? roleId,
        bool createIdentityLink = false)
    {
        await using var scope = Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var provisioning = scope.ServiceProvider.GetRequiredService<IEmployeeProfileProvisioningService>();

        var workEmail = $"{Guid.NewGuid():N}@example.test";
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = employeeNumber,
            DisplayName = $"Dev Identity {employeeNumber}",
            WorkEmail = workEmail,
            NormalizedWorkEmail = workEmail.ToUpperInvariant(),
            EmploymentStatus = status,
            HiredAt = DateTimeOffset.UtcNow,
            ActivatedAt = status == EmploymentStatus.Active ? DateTimeOffset.UtcNow : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? DateTimeOffset.UtcNow : null,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);

        if (createIdentityLink)
        {
            database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                IdentityProvider = "test-provider",
                TenantId = "test-tenant",
                SubjectId = Guid.NewGuid().ToString("N"),
                LinkedAt = DateTimeOffset.UtcNow,
            });
        }

        if (roleId is not null)
        {
            if (roleId == FoundationReferenceData.Roles.CeoId)
            {
                var activeCeoAssignments = await database.EmployeeRoleAssignments
                    .Where(assignment =>
                        assignment.RoleId == FoundationReferenceData.Roles.CeoId &&
                        assignment.EndedAt == null)
                    .ToListAsync(TestContext.Current.CancellationToken);
                foreach (var assignment in activeCeoAssignments)
                {
                    assignment.EndedAt = DateTimeOffset.UtcNow;
                }
            }

            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = roleId.Value,
                ScopeDepartmentId = null,
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = DateTimeOffset.UtcNow,
            });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        await provisioning.ProvisionEmptyProfileAsync(employee.Id, TestContext.Current.CancellationToken);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        return new SeededDevelopmentEmployee(employee.Id, employee.EmployeeNumber);
    }

    public async Task<Guid> ReadRowVersionAsync(Guid employeeId)
    {
        await using var scope = Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        return await database.EmployeeProfiles
            .Where(profile => profile.EmployeeId == employeeId)
            .Select(profile => profile.RowVersion)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    public async Task<int> CountIdentityLinksAsync(Guid? employeeId = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var query = database.EmployeeIdentityLinks.AsQueryable();
        if (employeeId is not null)
        {
            query = query.Where(link => link.EmployeeId == employeeId.Value);
        }

        return await query.CountAsync(TestContext.Current.CancellationToken);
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

public sealed record SeededDevelopmentEmployee(Guid EmployeeId, string EmployeeNumber);

[CollectionDefinition(DevelopmentIdentityCollection.Name, DisableParallelization = true)]
public sealed class DevelopmentIdentityCollection : ICollectionFixture<DevelopmentIdentityWebApplicationFactory>
{
    public const string Name = "Development identity";
}

internal sealed class FixedRemoteIpStartupFilter(IPAddress remoteIp) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) =>
        app =>
        {
            app.Use(async (context, middleware) =>
            {
                context.Connection.RemoteIpAddress = remoteIp;
                await middleware();
            });
            next(app);
        };
}
