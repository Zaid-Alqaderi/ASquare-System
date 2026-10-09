using System.Security.Cryptography;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Authentication.VerifyCredentials;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Sessions.CreateSession;
using A.Square.InternalSystem.Identity.Application.Sessions.RefreshSession;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Sessions;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Organization.Infrastructure;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// D-037 addendum: the 14-day refresh window rolls with every rotation, so a session family also has an absolute
/// lifetime (<see cref="IdentityDurations.AbsoluteSessionLifetime"/>) measured from the login that started it.
/// Refreshing never extends it; past it the employee signs in again.
/// </summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class IdentitySessionLifetimeTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private static readonly DateTimeOffset LoginAt = DateTimeOffset.Parse("2026-09-25T09:00:00Z");
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Login_starts_a_family_and_every_refresh_keeps_the_original_start()
    {
        var clock = new MutableTimeProvider(LoginAt);
        await using var provider = CreateServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync(provider, cancellationToken);

        var login = await CreateSessionAsync(provider, employeeId, cancellationToken);
        Assert.Equal(LoginAt, (await LoadSessionAsync(provider, login.SessionId, cancellationToken)).FamilyStartedAt);

        clock.UtcNow = LoginAt.AddDays(5);
        var first = await RefreshAsync(provider, login.RefreshToken, cancellationToken);
        Assert.True(first.Succeeded, first.Error?.Message);
        clock.UtcNow = LoginAt.AddDays(9);
        var second = await RefreshAsync(provider, first.Value!.RefreshToken, cancellationToken);
        Assert.True(second.Succeeded, second.Error?.Message);

        var replacement = await LoadSessionAsync(provider, second.Value!.SessionId, cancellationToken);
        Assert.Equal(LoginAt, replacement.FamilyStartedAt);
        Assert.Equal(LoginAt.AddDays(9), replacement.CreatedAt);
        Assert.Equal(LoginAt.AddDays(9).Add(IdentityDurations.Session), replacement.ExpiresAt);
    }

    [Fact]
    public async Task A_family_refreshed_inside_the_rolling_window_every_time_is_refused_once_it_passes_thirty_days()
    {
        var clock = new MutableTimeProvider(LoginAt);
        await using var provider = CreateServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync(provider, cancellationToken);
        var refreshToken = (await CreateSessionAsync(provider, employeeId, cancellationToken)).RefreshToken;

        // Each hop is well inside the 14-day window, so on its own every one of them would be accepted.
        foreach (var day in new[] { 10, 20, 29 })
        {
            clock.UtcNow = LoginAt.AddDays(day);
            var refreshed = await RefreshAsync(provider, refreshToken, cancellationToken);
            Assert.True(refreshed.Succeeded, $"day {day}: {refreshed.Error?.Message}");
            refreshToken = refreshed.Value!.RefreshToken;
        }

        clock.UtcNow = LoginAt.AddDays(31);
        var refused = await RefreshAsync(provider, refreshToken, cancellationToken);

        Assert.False(refused.Succeeded);
        Assert.Equal(IdentityErrorCodes.Expired, refused.Error!.Code);

        // It is the same rejection as an expired session: nothing is rotated, extended or revoked.
        await using var scope = provider.CreateAsyncScope();
        var sessions = await scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>()
            .Set<EmployeeSession>().ToListAsync(cancellationToken);
        Assert.Equal(4, sessions.Count);
        var last = Assert.Single(sessions, session => session.ReplacedBySessionId is null);
        Assert.Null(last.RevokedAt);
    }

    [Fact]
    public async Task The_cap_is_refused_at_thirty_days_and_a_family_just_under_it_still_refreshes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var lifetime = IdentityDurations.AbsoluteSessionLifetime;
        Assert.Equal(TimeSpan.FromDays(30), lifetime);

        foreach (var (elapsed, expectedSuccess) in new[]
                 {
                     (lifetime - TimeSpan.FromMinutes(1), true),
                     (lifetime, false),
                     (lifetime + TimeSpan.FromMinutes(1), false),
                 })
        {
            // A family that started at LoginAt whose latest session was created recently, so only the cap can matter.
            var clock = new MutableTimeProvider(LoginAt);
            await using var provider = CreateServices(clock).BuildServiceProvider();
            var employeeId = await SeedEmployeeAsync(provider, cancellationToken);
            var refreshToken = (await CreateSessionAsync(provider, employeeId, cancellationToken)).RefreshToken;
            await MoveLatestSessionAsync(provider, employeeId, LoginAt, LoginAt.Add(elapsed).AddDays(1), cancellationToken);

            clock.UtcNow = LoginAt.Add(elapsed);
            var result = await RefreshAsync(provider, refreshToken, cancellationToken);

            Assert.Equal(expectedSuccess, result.Succeeded);
        }
    }

    [Fact]
    public async Task Cap_refusal_has_exactly_the_shape_of_an_expired_or_unknown_refresh_token()
    {
        var clock = new MutableTimeProvider(LoginAt);
        await using var provider = CreateServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedEmployeeAsync(provider, cancellationToken);

        var expiredToken = (await CreateSessionAsync(provider, employeeId, cancellationToken)).RefreshToken;
        clock.UtcNow = LoginAt.Add(IdentityDurations.Session).AddMinutes(1);
        var expired = await RefreshAsync(provider, expiredToken, cancellationToken);

        clock.UtcNow = LoginAt.AddDays(40);
        var cappedToken = (await CreateSessionAsync(provider, employeeId, cancellationToken)).RefreshToken;
        await MoveLatestSessionAsync(provider, employeeId, LoginAt, clock.UtcNow.AddDays(1), cancellationToken);
        var capped = await RefreshAsync(provider, cappedToken, cancellationToken);

        var unknown = await RefreshAsync(provider, "not-a-real-refresh-token", cancellationToken);

        Assert.False(expired.Succeeded);
        Assert.False(capped.Succeeded);
        Assert.False(unknown.Succeeded);
        Assert.Equal(IdentityErrorCodes.Expired, expired.Error!.Code);
        Assert.Equal(expired.Error.Code, capped.Error!.Code);
        Assert.Equal(expired.Error.Message, capped.Error.Message);
        Assert.Equal(expired.Error.Code, unknown.Error!.Code);
        Assert.Equal(expired.Error.Message, unknown.Error.Message);
        Assert.Null(capped.Value);
    }

    private static Task<IdentityResult<RefreshSessionResult>> RefreshAsync(
        ServiceProvider provider,
        string refreshToken,
        CancellationToken cancellationToken)
    {
        return RunAsync(provider, scope => scope.ServiceProvider.GetRequiredService<IRefreshSession>()
            .ExecuteAsync(new RefreshSessionCommand(refreshToken), cancellationToken));
    }

    private static async Task<CreateSessionResult> CreateSessionAsync(
        ServiceProvider provider,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        var created = await RunAsync(provider, scope => scope.ServiceProvider.GetRequiredService<ICreateSession>()
            .ExecuteAsync(new CreateSessionCommand(employeeId), cancellationToken));
        Assert.True(created.Succeeded, created.Error?.Message);
        return created.Value!;
    }

    private static async Task<T> RunAsync<T>(ServiceProvider provider, Func<AsyncServiceScope, Task<T>> action)
    {
        await using var scope = provider.CreateAsyncScope();
        return await action(scope);
    }

    private static async Task<EmployeeSession> LoadSessionAsync(
        ServiceProvider provider,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>()
            .Set<EmployeeSession>().AsNoTracking().SingleAsync(session => session.Id == sessionId, cancellationToken);
    }

    /// <summary>
    /// Re-dates the employee's newest active session so a test can put the family start and the rolling expiry where it needs
    /// them without having to sit through weeks of real rotations.
    /// </summary>
    private static async Task MoveLatestSessionAsync(
        ServiceProvider provider,
        Guid employeeId,
        DateTimeOffset familyStartedAt,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken)
    {
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var session = await database.Set<EmployeeSession>()
            .OrderByDescending(candidate => candidate.CreatedAt)
            .FirstAsync(candidate => candidate.EmployeeId == employeeId && candidate.RevokedAt == null, cancellationToken);
        session.FamilyStartedAt = familyStartedAt;
        session.CreatedAt = familyStartedAt;
        session.ExpiresAt = expiresAt;
        await database.SaveChangesAsync(cancellationToken);
    }

    private static async Task<Guid> SeedEmployeeAsync(ServiceProvider provider, CancellationToken cancellationToken)
    {
        var employeeId = Guid.NewGuid();
        await using var scope = provider.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        database.Set<Employee>().Add(new Employee
        {
            Id = employeeId,
            EmployeeNumber = employeeId.ToString("N")[..16],
            Username = $"test-{employeeId:N}",
            DisplayName = "Session Lifetime User",
            WorkEmail = $"{employeeId:N}@a-square.org",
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
            PasswordHash = "seeded-password-hash",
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
