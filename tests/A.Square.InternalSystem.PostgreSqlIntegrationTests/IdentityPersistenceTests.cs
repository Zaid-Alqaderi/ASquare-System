using System.Security.Cryptography;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Workers.AuthenticateWorker;
using A.Square.InternalSystem.Identity.Application.Workers.RotateWorkerSecret;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Workers;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Organization.Infrastructure;
using A.Square.InternalSystem.Identity.Infrastructure.Persistence.Seeding;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class IdentityPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Verify_credentials_reads_identity_tables()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = Guid.NewGuid();
        const string email = "verify@a-square.org";
        const string password = "correct-password";

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var now = DateTimeOffset.UtcNow;
            database.Set<Employee>().Add(new Employee
            {
                Id = employeeId,
                EmployeeNumber = employeeId.ToString("N")[..16],
                Username = $"test-{employeeId:N}",
                DisplayName = "Verify User",
                WorkEmail = email,
                EmploymentStatus = EmploymentStatus.Active,
                HiredAt = now,
                ActivatedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
            });
            database.Set<EmployeeCredential>().Add(new EmployeeCredential
            {
                Id = Guid.NewGuid(),
                EmployeeId = employeeId,
                PasswordHash = hasher.Hash(password),
                AuthenticationVersion = 1,
                CreatedAt = now,
                UpdatedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var verify = scope.ServiceProvider.GetRequiredService<IVerifyCredentials>();
            var result = await verify.ExecuteAsync(
                new VerifyCredentialsCommand(email, password),
                cancellationToken);
            Assert.True(result.Succeeded);
            Assert.Equal(employeeId, result.Value!.EmployeeId);
            Assert.False(string.IsNullOrWhiteSpace(result.Value.MfaPendingProof));
            var validated = await scope.ServiceProvider.GetRequiredService<IMfaPendingProofValidator>()
                .ValidateAsync(result.Value.MfaPendingProof, DateTimeOffset.UtcNow, cancellationToken);
            Assert.True(validated.Succeeded);
            Assert.Equal(employeeId, validated.Value!.EmployeeId);
        }
    }

    [Fact]
    public async Task Identity_employee_seeder_inserts_a2mby_credentials()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var scope = provider.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IdentityEmployeeSeeder>().SeedAsync(cancellationToken);
            await scope.ServiceProvider.GetRequiredService<IdentityEmployeeSeeder>().SeedAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            Assert.Equal(
                1,
                await database.Set<Employee>().CountAsync(
                    employee => employee.NormalizedWorkEmail == IdentityEmail.Normalize(IdentityEmployeeSeeder.A2mbyEmail),
                    cancellationToken));
            Assert.Equal(1, await database.EmployeeIdentityLinks.CountAsync(
                link => link.EmployeeId == IdentityEmployeeSeeder.A2mbyEmployeeId && link.UnlinkedAt == null,
                cancellationToken));
            Assert.Equal(1, await database.EmployeeRoleAssignments.CountAsync(
                assignment => assignment.EmployeeId == IdentityEmployeeSeeder.A2mbyEmployeeId && assignment.EndedAt == null,
                cancellationToken));
            var verify = scope.ServiceProvider.GetRequiredService<IVerifyCredentials>();
            var result = await verify.ExecuteAsync(
                new VerifyCredentialsCommand(IdentityEmployeeSeeder.A2mbyEmail, IdentityEmployeeSeeder.A2mbyPassword),
                cancellationToken);
            Assert.True(result.Succeeded);
            Assert.Equal(IdentityEmployeeSeeder.A2mbyEmployeeId, result.Value!.EmployeeId);
            Assert.False(string.IsNullOrWhiteSpace(result.Value.MfaPendingProof));
        }
    }

    [Fact]
    public async Task Identity_worker_seeder_hashes_secret_and_is_idempotent_on_name()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        const string name = "identity-worker";
        const string secret = "local-dev-worker-secret";

        await using (var scope = provider.CreateAsyncScope())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<IdentityWorkerSeeder>();
            await seeder.SeedAsync(null, secret, cancellationToken);
            await seeder.SeedAsync(name, null, cancellationToken);
            await seeder.SeedAsync(name, secret, cancellationToken);
            await seeder.SeedAsync(name, secret, cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IWorkerSecretHasher>();
            var workers = await database.Set<Worker>().ToListAsync(cancellationToken);
            var worker = Assert.Single(workers);
            Assert.Equal(name, worker.Name);
            Assert.Equal(IdentityWorkerSeeder.IdentityWorkerId, worker.Id);
            Assert.Equal(hasher.Hash(secret), worker.SecretHash);
            Assert.Equal(WorkerStatus.Active, worker.Status);
            Assert.Null(worker.DisabledAt);
        }
    }

    [Fact]
    public async Task Identity_worker_seeder_seeds_all_workers_together()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        const string identitySecret = "local-dev-identity-worker-secret";
        const string mfaSecret = "local-dev-mfa-worker-secret";
        const string extraSecret = "local-dev-extra-worker-secret";

        await using (var scope = provider.CreateAsyncScope())
        {
            var seeder = scope.ServiceProvider.GetRequiredService<IdentityWorkerSeeder>();
            await seeder.SeedAsync(
                [
                    new IdentityWorkerSeed(IdentityWorkerSeeder.IdentityWorkerName, identitySecret),
                    new IdentityWorkerSeed(IdentityWorkerSeeder.MfaWorkerName, mfaSecret),
                    new IdentityWorkerSeed(" ", "ignored"),
                    new IdentityWorkerSeed("extra-worker", extraSecret),
                ],
                cancellationToken);
            await seeder.SeedAsync(
                [
                    new IdentityWorkerSeed(IdentityWorkerSeeder.IdentityWorkerName, identitySecret),
                    new IdentityWorkerSeed(IdentityWorkerSeeder.MfaWorkerName, mfaSecret),
                    new IdentityWorkerSeed("extra-worker", extraSecret),
                ],
                cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IWorkerSecretHasher>();
            var workers = await database.Set<Worker>()
                .OrderBy(worker => worker.Name)
                .ToListAsync(cancellationToken);
            Assert.Equal(3, workers.Count);
            Assert.Equal("extra-worker", workers[0].Name);
            Assert.Equal(hasher.Hash(extraSecret), workers[0].SecretHash);
            Assert.Equal(IdentityWorkerSeeder.IdentityWorkerName, workers[1].Name);
            Assert.Equal(IdentityWorkerSeeder.IdentityWorkerId, workers[1].Id);
            Assert.Equal(hasher.Hash(identitySecret), workers[1].SecretHash);
            Assert.Equal(IdentityWorkerSeeder.MfaWorkerName, workers[2].Name);
            Assert.Equal(IdentityWorkerSeeder.MfaWorkerId, workers[2].Id);
            Assert.Equal(hasher.Hash(mfaSecret), workers[2].SecretHash);
        }
    }

    [Fact]
    public async Task Authenticate_worker_accepts_active_secret_and_rejects_wrong_or_disabled_bearers()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        const string secret = "active-worker-bearer";
        const string otherSecret = "wrong-worker-bearer";

        await using (var scope = provider.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IdentityWorkerSeeder>()
                .SeedAsync("auth-worker", secret, cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateWorker>();
            var success = await authenticate.ExecuteAsync(secret, cancellationToken);
            Assert.True(success.Succeeded);
            Assert.Equal("auth-worker", success.Value!.Name);

            var wrong = await authenticate.ExecuteAsync(otherSecret, cancellationToken);
            Assert.False(wrong.Succeeded);
            Assert.Equal(IdentityErrorCodes.Unauthorized, wrong.Error!.Code);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var worker = await database.Set<Worker>().SingleAsync(
                candidate => candidate.Name == "auth-worker",
                cancellationToken);
            worker.Status = WorkerStatus.Disabled;
            worker.DisabledAt = DateTimeOffset.UtcNow;
            worker.UpdatedAt = DateTimeOffset.UtcNow;
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateWorker>();
            var disabled = await authenticate.ExecuteAsync(secret, cancellationToken);
            Assert.False(disabled.Succeeded);
            Assert.Equal(IdentityErrorCodes.Unauthorized, disabled.Error!.Code);
        }
    }

    [Fact]
    public async Task Rotate_worker_secret_uses_csprng_and_keeps_previous_secret_until_overlap_expires()
    {
        var services = CreateIdentityServices();
        await using var provider = services.BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        const string original = "rotate-worker-original-secret";

        await using (var scope = provider.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IdentityWorkerSeeder>()
                .SeedAsync("rotate-worker", original, cancellationToken);
        }

        string rotated;
        await using (var scope = provider.CreateAsyncScope())
        {
            var workers = scope.ServiceProvider.GetRequiredService<IWorkerStore>();
            var worker = await workers.GetByNameAsync("rotate-worker", cancellationToken);
            var rotate = scope.ServiceProvider.GetRequiredService<IRotateWorkerSecret>();
            var result = await rotate.ExecuteAsync(worker!.Id, cancellationToken);
            Assert.True(result.Succeeded);
            rotated = result.Value!.Secret;
            Assert.NotEqual(original, rotated);
            Assert.InRange(rotated.Length, 32, 64);
            Assert.False(long.TryParse(rotated, out _));
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            // D-028: worker-secret operations are audited, attributed to the worker (it has no employee).
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var worker = await database.Set<Worker>().SingleAsync(candidate => candidate.Name == "rotate-worker", cancellationToken);
            var audit = await database.SharedAuditEvents.SingleAsync(cancellationToken);
            Assert.Equal(IdentityAuditCodes.WorkerSecretRotated, audit.ActionCode);
            Assert.Equal(SharedAuditActorKinds.Worker, audit.ActorKind);
            Assert.Null(audit.ActorEmployeeId);
            Assert.Equal(worker.Id, audit.ActorSubjectId);
            Assert.Equal(worker.Id, audit.ResourceId);
            Assert.Equal(IdentityAuditCodes.WorkerResourceType, audit.ResourceType);
            Assert.DoesNotContain(rotated, audit.AfterSnapshot ?? string.Empty, StringComparison.Ordinal);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateWorker>();
            Assert.True((await authenticate.ExecuteAsync(original, cancellationToken)).Succeeded);
            Assert.True((await authenticate.ExecuteAsync(rotated, cancellationToken)).Succeeded);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var worker = await database.Set<Worker>().SingleAsync(
                candidate => candidate.Name == "rotate-worker",
                cancellationToken);
            worker.PreviousSecretExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var authenticate = scope.ServiceProvider.GetRequiredService<IAuthenticateWorker>();
            Assert.False((await authenticate.ExecuteAsync(original, cancellationToken)).Succeeded);
            Assert.True((await authenticate.ExecuteAsync(rotated, cancellationToken)).Succeeded);
        }
    }

    private ServiceCollection CreateIdentityServices()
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
        services.AddOrganizationInfrastructure();
        services.AddScoped<ISharedAuditEventWriter, SharedAuditEventWriter>();
        services.AddScoped<IIdentityAuditWriter, DatabaseIdentityAuditWriter>();
        services.AddIdentityInfrastructure();
        return services;
    }

    private static string CreatePrivateKeyPem()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }
}
