using System.Security.Cryptography;
using System.Text.Json;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Credentials.RestoreCredential;
using A.Square.InternalSystem.Identity.Application.Credentials.SuspendCredential;
using A.Square.InternalSystem.Identity.Application.Employees.GetCurrentEmployee;
using A.Square.InternalSystem.Identity.Application.Passwords.ChangePassword;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Sessions;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Organization.Infrastructure;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// D-028: employment status belongs to Organization; lockout, suspension, the authentication version, MFA enablement
/// and last login are credential-level state in Identity, and every Identity security event is audited through the
/// shared audit writer.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class IdentityCredentialStateTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string Password = "correct-horse-battery";
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Repeated_wrong_passwords_lock_the_credential_out_and_are_audited_without_touching_employment_status()
    {
        var now = DateTimeOffset.Parse("2026-09-25T09:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedAsync(provider, "lockout@a-square.org", EmploymentStatus.Active, cancellationToken);

        for (var attempt = 0; attempt < IdentityLockoutPolicy.FailuresPerStage; attempt++)
        {
            var failed = await VerifyAsync(provider, "lockout@a-square.org", "wrong-password", cancellationToken);
            Assert.Equal(IdentityErrorCodes.InvalidCredentials, failed.Error!.Code);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var credential = await database.Set<EmployeeCredential>().SingleAsync(cancellationToken);
            Assert.Equal(1, credential.LockoutLevel);
            Assert.Equal(0, credential.FailedLoginCount);
            Assert.Equal(now.AddMinutes(10), credential.LockoutUntil);
            Assert.False(credential.IsLocked);
            Assert.Equal(
                EmploymentStatus.Active,
                (await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken)).EmploymentStatus);

            var audits = await database.SharedAuditEvents
                .Where(audit => audit.ActorEmployeeId == employeeId && audit.ModuleCode == IdentityAuditCodes.ModuleCode)
                .ToListAsync(cancellationToken);
            Assert.Equal(IdentityLockoutPolicy.FailuresPerStage, audits.Count(audit =>
                audit.ActionCode == IdentityAuditCodes.SignInFailed && audit.Outcome == SharedAuditOutcomes.Denied));
            var lockout = Assert.Single(audits, audit => audit.ActionCode == IdentityAuditCodes.AccountLockedOut);
            Assert.Equal(SharedAuditOutcomes.Succeeded, lockout.Outcome);
            using var snapshot = JsonDocument.Parse(lockout.AfterSnapshot!);
            Assert.Equal(1, snapshot.RootElement.GetProperty("lockout_level").GetInt32());
        }

        var locked = await VerifyAsync(provider, "lockout@a-square.org", Password, cancellationToken);
        Assert.Equal(IdentityErrorCodes.Locked, locked.Error!.Code);

        clock.UtcNow = now.AddMinutes(11);
        var recovered = await VerifyAsync(provider, "lockout@a-square.org", Password, cancellationToken);
        Assert.True(recovered.Succeeded, recovered.Error?.Message);
        await using var verify = provider.CreateAsyncScope();
        var stored = await verify.ServiceProvider.GetRequiredService<InternalSystemDbContext>()
            .Set<EmployeeCredential>().SingleAsync(cancellationToken);
        Assert.Equal(0, stored.LockoutLevel);
        Assert.Null(stored.LockoutUntil);
    }

    [Fact]
    public async Task Suspension_and_permanent_lockout_are_credential_state_and_restore_clears_them()
    {
        var now = DateTimeOffset.Parse("2026-09-25T09:00:00Z");
        await using var provider = CreateServices(new MutableTimeProvider(now)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedAsync(provider, "suspend@a-square.org", EmploymentStatus.Active, cancellationToken);
        Guid sessionId;
        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            sessionId = Guid.NewGuid();
            database.Set<EmployeeSession>().Add(new EmployeeSession
            {
                Id = sessionId,
                EmployeeId = employeeId,
                BoundAuthenticationVersion = 1,
                RefreshHash = "refresh-hash-" + sessionId.ToString("N"),
                CreatedAt = now,
                ExpiresAt = now.AddDays(1),
                LastActivityAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var suspended = await scope.ServiceProvider.GetRequiredService<ISuspendCredential>()
                .ExecuteAsync(new SuspendCredentialCommand(employeeId), cancellationToken);
            Assert.True(suspended.Succeeded);
        }

        Assert.Equal(IdentityErrorCodes.Suspended, (await VerifyAsync(provider, "suspend@a-square.org", Password, cancellationToken)).Error!.Code);
        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var credential = await database.Set<EmployeeCredential>().SingleAsync(cancellationToken);
            Assert.True(credential.IsSuspended);
            Assert.Equal(2, credential.AuthenticationVersion);
            Assert.NotNull((await database.Set<EmployeeSession>().SingleAsync(session => session.Id == sessionId, cancellationToken)).RevokedAt);
            Assert.Equal(
                EmploymentStatus.Active,
                (await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken)).EmploymentStatus);
            credential.SuspendedAt = null;
            credential.LockoutLevel = EmployeeCredential.PermanentLockoutLevel;
            await database.SaveChangesAsync(cancellationToken);
        }

        Assert.Equal(IdentityErrorCodes.Locked, (await VerifyAsync(provider, "suspend@a-square.org", Password, cancellationToken)).Error!.Code);

        await using (var scope = provider.CreateAsyncScope())
        {
            var restored = await scope.ServiceProvider.GetRequiredService<IRestoreCredential>()
                .ExecuteAsync(new RestoreCredentialCommand(employeeId), cancellationToken);
            Assert.True(restored.Succeeded);
            var again = await scope.ServiceProvider.GetRequiredService<IRestoreCredential>()
                .ExecuteAsync(new RestoreCredentialCommand(employeeId), cancellationToken);
            Assert.Equal(IdentityErrorCodes.InvalidRequest, again.Error!.Code);
        }

        Assert.True((await VerifyAsync(provider, "suspend@a-square.org", Password, cancellationToken)).Succeeded);
        await using var verify = provider.CreateAsyncScope();
        var database2 = verify.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var actions = await database2.SharedAuditEvents
            .Where(audit => audit.ActorEmployeeId == employeeId)
            .Select(audit => audit.ActionCode)
            .ToListAsync(cancellationToken);
        Assert.Contains(IdentityAuditCodes.CredentialSuspended, actions);
        Assert.Contains(IdentityAuditCodes.CredentialRestored, actions);
    }

    [Theory]
    [InlineData(EmploymentStatus.PendingOnboarding, IdentityErrorCodes.Pending)]
    [InlineData(EmploymentStatus.Deactivated, IdentityErrorCodes.Disabled)]
    public async Task Sign_in_is_gated_by_organization_employment_status(EmploymentStatus status, string expectedCode)
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        await SeedAsync(provider, $"{status}@a-square.org".ToLowerInvariant(), status, cancellationToken);

        var result = await VerifyAsync(provider, $"{status}@a-square.org".ToLowerInvariant(), Password, cancellationToken);

        Assert.False(result.Succeeded);
        Assert.Equal(expectedCode, result.Error!.Code);
    }

    [Fact]
    public async Task Changing_a_password_bumps_the_authentication_version_and_is_audited_with_only_safe_state()
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedAsync(provider, "change@a-square.org", EmploymentStatus.Active, cancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            var changed = await scope.ServiceProvider.GetRequiredService<IChangePassword>()
                .ExecuteAsync(new ChangePasswordCommand(employeeId, Password, "another-long-password"), cancellationToken);
            Assert.True(changed.Succeeded, changed.Error?.Message);
        }

        await using var verify = provider.CreateAsyncScope();
        var database = verify.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        Assert.Equal(2, (await database.Set<EmployeeCredential>().SingleAsync(cancellationToken)).AuthenticationVersion);
        var audit = await database.SharedAuditEvents.SingleAsync(
            candidate => candidate.ActionCode == IdentityAuditCodes.PasswordChanged,
            cancellationToken);
        Assert.Equal(employeeId, audit.ActorEmployeeId);
        Assert.Equal(employeeId, audit.ResourceId);
        Assert.Equal(IdentityAuditCodes.ResourceType, audit.ResourceType);
        Assert.Null(audit.BeforeSnapshot);
        using var snapshot = JsonDocument.Parse(audit.AfterSnapshot!);
        Assert.Equal(["authentication_version"], snapshot.RootElement.EnumerateObject().Select(property => property.Name));
        Assert.DoesNotContain("another-long-password", audit.AfterSnapshot!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_current_employee_comes_from_organization()
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedAsync(provider, "me@a-square.org", EmploymentStatus.Active, cancellationToken);

        await using var scope = provider.CreateAsyncScope();
        var me = await scope.ServiceProvider.GetRequiredService<IGetCurrentEmployee>()
            .ExecuteAsync(employeeId, cancellationToken);

        Assert.True(me.Succeeded);
        Assert.Equal("me@a-square.org", me.Value!.Email);
        Assert.Equal("Sample", me.Value.FirstName);
        Assert.Equal("Person Name", me.Value.LastName);
        Assert.Equal("Active", me.Value.Status);
        Assert.False((await scope.ServiceProvider.GetRequiredService<IGetCurrentEmployee>()
            .ExecuteAsync(Guid.NewGuid(), cancellationToken)).Succeeded);
    }

    [Theory]
    [InlineData("password_hash")]
    [InlineData("refresh_token")]
    [InlineData("free_text")]
    public async Task The_shared_audit_writer_rejects_identity_snapshots_with_unapproved_keys(string key)
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var employeeId = await SeedAsync(provider, "audit@a-square.org", EmploymentStatus.Active, TestContext.Current.CancellationToken);
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<ISharedAuditEventWriter>();
        using var snapshot = JsonDocument.Parse($"{{\"{key}\": 1}}");

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                employeeId,
                IdentityAuditCodes.ModuleCode,
                IdentityAuditCodes.PasswordChanged,
                IdentityAuditCodes.ResourceType,
                employeeId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                snapshot,
                IdentityAuditCodes.SnapshotSchemaVersion,
                DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken));

        Assert.Contains(key, exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Worker", true, false, false)]
    [InlineData("Worker", false, false, false)]
    [InlineData("Employee", false, true, false)]
    [InlineData("Employee", true, true, false)]
    [InlineData("Robot", false, true, false)]
    [InlineData("Worker", false, true, true)]
    [InlineData("MachineClient", false, true, true)]
    [InlineData("Employee", true, false, true)]
    public async Task The_audit_actor_constraint_requires_a_consistent_actor_for_its_kind(
        string kind,
        bool withEmployee,
        bool withSubject,
        bool valid)
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedAsync(provider, $"actor-{Guid.NewGuid():N}@a-square.org", EmploymentStatus.Active, cancellationToken);
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();

        Guid? actorEmployee = withEmployee ? employeeId : null;
        Guid? actorSubject = withSubject ? Guid.NewGuid() : null;
        var eventId = Guid.NewGuid();
        var correlationId = Guid.NewGuid();
        Task Insert() => database.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO internal.shared_audit_events
                (id, occurred_at, correlation_id, actor_kind, actor_employee_id, actor_subject_id,
                 module_code, action_code, resource_type, outcome)
            VALUES ({eventId}, now(), {correlationId}, {kind}, {actorEmployee}, {actorSubject},
                    'Identity', 'WorkerSecretRotated', 'IdentityWorker', 'Succeeded')
            """,
            cancellationToken);

        if (valid)
        {
            await Insert();
            return;
        }

        var failure = await Assert.ThrowsAnyAsync<Exception>(Insert);
        Assert.Contains("ck_shared_audit_events_actor", failure.ToString(), StringComparison.Ordinal);
    }

    private static Task<IdentityResult<VerifyCredentialsResult>> VerifyAsync(
        ServiceProvider provider,
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        var scope = provider.CreateAsyncScope();
        return scope.ServiceProvider.GetRequiredService<IVerifyCredentials>()
            .ExecuteAsync(new VerifyCredentialsCommand(email, password), cancellationToken);
    }

    private static async Task<Guid> SeedAsync(
        ServiceProvider provider,
        string email,
        EmploymentStatus status,
        CancellationToken cancellationToken)
    {
        var employeeId = Guid.NewGuid();
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var now = DateTimeOffset.UtcNow;
        database.Set<Employee>().Add(new Employee
        {
            Id = employeeId,
            EmployeeNumber = employeeId.ToString("N")[..16],
            DisplayName = "Sample Person Name",
            WorkEmail = email,
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
        });
        database.Set<EmployeeCredential>().Add(new EmployeeCredential
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            PasswordHash = hasher.Hash(Password),
            AuthenticationVersion = 1,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
        return employeeId;
    }

    private ServiceCollection CreateServices(TimeProvider timeProvider)
    {
        var services = new ServiceCollection();
        foreach (var contributor in InternalModelConfigurationCatalog.CreateApprovedContributors())
        {
            services.AddSingleton<IInternalModelConfigurationContributor>(contributor);
        }

        using var rsa = RSA.Create(2048);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [MfaPendingProof.PrivateKeyConfigurationKey] = rsa.ExportPkcs8PrivateKeyPem(),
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
        services.AddSingleton(timeProvider);
        return services;
    }

    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
