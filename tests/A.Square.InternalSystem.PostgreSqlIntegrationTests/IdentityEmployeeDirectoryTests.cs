using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Activation.CreateActivation;
using A.Square.InternalSystem.Identity.Application.Employees.CreateEmployee;
using A.Square.InternalSystem.Identity.Application.Employees.ListEmployees;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Employees;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class IdentityEmployeeDirectoryTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Create_employee_rejects_non_work_email_invalid_name_and_unknown_department()
    {
        await using var provider = CreateIdentityServices().BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scope = provider.CreateAsyncScope();
        var create = scope.ServiceProvider.GetRequiredService<ICreateEmployee>();

        var domain = await create.ExecuteAsync(
            new CreateEmployeeCommand("ada@gmail.com", "Ada", "Lovelace", null),
            cancellationToken);
        Assert.False(domain.Succeeded);
        Assert.Equal(IdentityErrorCodes.InvalidRequest, domain.Error!.Code);
        Assert.Equal(IdentityEmail.InvalidWorkEmailMessage, domain.Error.Message);

        var name = await create.ExecuteAsync(
            new CreateEmployeeCommand("ada@a-square.org", "Ada2", "Lovelace", null),
            cancellationToken);
        Assert.False(name.Succeeded);
        Assert.Equal(IdentityErrorCodes.InvalidRequest, name.Error!.Code);
        Assert.Equal(IdentityPersonName.FailureMessage, name.Error.Message);

        var department = await create.ExecuteAsync(
            new CreateEmployeeCommand(
                "ada@a-square.org",
                "Ada",
                "Lovelace",
                Guid.Parse("20000000-0000-0000-0000-000000000001")),
            cancellationToken);
        Assert.False(department.Succeeded);
        Assert.Equal(IdentityErrorCodes.InvalidRequest, department.Error!.Code);
        Assert.Equal(IdentityKnownDepartments.InvalidDepartmentMessage, department.Error.Message);
    }

    [Fact]
    public async Task Create_employee_accepts_optional_department_and_rejects_duplicate_email()
    {
        await using var provider = CreateIdentityServices().BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        Guid withoutDepartment;
        Guid withDepartment;
        await using (var scope = provider.CreateAsyncScope())
        {
            var create = scope.ServiceProvider.GetRequiredService<ICreateEmployee>();
            var none = await create.ExecuteAsync(
                new CreateEmployeeCommand("none@a-square.org", "No", "Department", null),
                cancellationToken);
            Assert.True(none.Succeeded);
            Assert.Equal(EmployeeStatus.Pending, none.Value!.Status);
            withoutDepartment = none.Value.EmployeeId;

            var it = await create.ExecuteAsync(
                new CreateEmployeeCommand(
                    "it@a-square.org",
                    "In",
                    "Tech",
                    IdentityKnownDepartments.ItSolutionsId),
                cancellationToken);
            Assert.True(it.Succeeded);
            withDepartment = it.Value!.EmployeeId;

            var duplicate = await create.ExecuteAsync(
                new CreateEmployeeCommand("NONE@a-square.org", "Copy", "User", null),
                cancellationToken);
            Assert.False(duplicate.Succeeded);
            Assert.Equal(IdentityErrorCodes.Conflict, duplicate.Error!.Code);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var none = await database.Set<Employee>().SingleAsync(
                employee => employee.Id == withoutDepartment,
                cancellationToken);
            Assert.Null(none.DepartmentId);
            Assert.Equal("none@a-square.org", none.Email);

            var it = await database.Set<Employee>().SingleAsync(
                employee => employee.Id == withDepartment,
                cancellationToken);
            Assert.Equal(IdentityKnownDepartments.ItSolutionsId, it.DepartmentId);
        }
    }

    [Fact]
    public async Task List_employees_includes_pending_row_and_last_activation_sent_at()
    {
        var now = DateTimeOffset.Parse("2026-09-11T11:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        Guid employeeId;
        await using (var scope = provider.CreateAsyncScope())
        {
            var created = await scope.ServiceProvider.GetRequiredService<ICreateEmployee>()
                .ExecuteAsync(
                    new CreateEmployeeCommand(
                        "listed@a-square.org",
                        "List",
                        "User",
                        IdentityKnownDepartments.MarketingId),
                    cancellationToken);
            Assert.True(created.Succeeded);
            employeeId = created.Value!.EmployeeId;

            var beforeSend = await scope.ServiceProvider.GetRequiredService<IListEmployees>()
                .ExecuteAsync(cancellationToken);
            Assert.True(beforeSend.Succeeded);
            var pending = Assert.Single(beforeSend.Value!, item => item.EmployeeId == employeeId);
            Assert.Equal("listed@a-square.org", pending.Email);
            Assert.Equal("List", pending.FirstName);
            Assert.Equal("User", pending.LastName);
            Assert.Equal(EmployeeStatus.Pending, pending.Status);
            Assert.Equal(IdentityKnownDepartments.MarketingId, pending.DepartmentId);
            Assert.Null(pending.LastActivationSentAt);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
                .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken)).Succeeded);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var afterSend = await scope.ServiceProvider.GetRequiredService<IListEmployees>()
                .ExecuteAsync(cancellationToken);
            var pending = Assert.Single(afterSend.Value!, item => item.EmployeeId == employeeId);
            Assert.Equal(now, pending.LastActivationSentAt);
        }
    }

    private ServiceCollection CreateIdentityServices(
        CapturingActivationEmailSender? email = null,
        TimeProvider? timeProvider = null)
    {
        var services = new ServiceCollection();
        foreach (var contributor in InternalModelConfigurationCatalog.CreateApprovedContributors())
        {
            services.AddSingleton<IInternalModelConfigurationContributor>(contributor);
        }

        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [MfaPendingProof.PrivateKeyConfigurationKey] = CreatePrivateKeyPem(),
                ["Identity:HumanIdentityFrontendOrigin"] = "http://localhost:3000",
            })
            .Build());
        services.AddDbContext<InternalSystemDbContext>(options =>
            options.UseNpgsql(_testDatabase.ConnectionString, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(InternalSystemDbContext).Assembly.FullName);
                npgsql.MigrationsHistoryTable("__ef_migrations_history", "internal");
            }));
        services.AddScoped<IInternalSystemDbSession>(serviceProvider =>
            serviceProvider.GetRequiredService<InternalSystemDbContext>());
        services.AddIdentityInfrastructure();
        if (email is not null)
        {
            services.AddSingleton<IActivationEmailSender>(email);
        }

        if (timeProvider is not null)
        {
            services.AddSingleton(timeProvider);
        }

        return services;
    }

    private static string CreatePrivateKeyPem()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    private sealed class CapturingActivationEmailSender : IActivationEmailSender
    {
        public Task SendAsync(string toEmail, string activationUrl, TimeSpan lifetime, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
