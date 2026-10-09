using System.Security.Cryptography;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Passwords.RequestPasswordReset;
using A.Square.InternalSystem.Identity.Application.Passwords.ResetPassword;
using A.Square.InternalSystem.Identity.Application.Passwords.ValidatePasswordReset;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.PasswordReset;
using A.Square.InternalSystem.Identity.Infrastructure;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Organization.Infrastructure;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Persistence.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class IdentityPasswordResetTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string NewPassword = "reset-password-12";
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Request_reset_emails_worker_validate_url_and_does_not_return_raw_token()
    {
        var now = DateTimeOffset.Parse("2026-09-13T08:00:00Z");
        var email = new CapturingPasswordResetEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        await SeedActiveEmployeeWithCredentialAsync(provider, "reset-request@a-square.org", "old-password-12", cancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IRequestPasswordReset>()
                .ExecuteAsync(new RequestPasswordResetCommand("reset-request@a-square.org"), cancellationToken);
            Assert.True(result.Succeeded);
        }

        Assert.Equal("reset-request@a-square.org", email.ToEmail);
        Assert.False(string.IsNullOrWhiteSpace(email.ResetUrl));
        Assert.Equal(IdentityDurations.PasswordReset, email.Lifetime);
        Assert.Contains("/api/reset-password/validate?token=", email.ResetUrl);
        Assert.StartsWith("http://localhost:8787/", email.ResetUrl);

        var rawToken = ReadToken(email.ResetUrl!);
        await using (var scope = provider.CreateAsyncScope())
        {
            var tokens = scope.ServiceProvider.GetRequiredService<ISecureTokenGenerator>();
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var reset = await database.Set<PasswordResetToken>().SingleAsync(cancellationToken);
            Assert.Equal(tokens.Hash(rawToken), reset.TokenHash);
            Assert.NotEqual(rawToken, reset.TokenHash);
            Assert.Equal(now.Add(IdentityDurations.PasswordReset), reset.ExpiresAt);
            Assert.Null(reset.ConsumedAt);
        }
    }

    [Fact]
    public async Task Request_reset_for_unknown_email_succeeds_without_email()
    {
        var email = new CapturingPasswordResetEmailSender();
        await using var provider = CreateIdentityServices(email).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IRequestPasswordReset>()
            .ExecuteAsync(new RequestPasswordResetCommand("missing@a-square.org"), cancellationToken);
        Assert.True(result.Succeeded);
        Assert.Null(email.ResetUrl);
    }

    [Fact]
    public async Task Validate_issues_proof_and_complete_updates_password()
    {
        var email = new CapturingPasswordResetEmailSender();
        await using var provider = CreateIdentityServices(email).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedActiveEmployeeWithCredentialAsync(
            provider,
            "reset-complete@a-square.org",
            "old-password-12",
            cancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<IRequestPasswordReset>()
                .ExecuteAsync(new RequestPasswordResetCommand("reset-complete@a-square.org"), cancellationToken)).Succeeded);
        }

        var rawToken = ReadToken(email.ResetUrl!);
        string proof;
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidatePasswordReset>()
                .ExecuteAsync(new ValidatePasswordResetCommand(rawToken), cancellationToken);
            Assert.True(validated.Succeeded);
            proof = validated.Value!.PasswordResetProof;
            Assert.False(string.IsNullOrWhiteSpace(proof));
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var completed = await scope.ServiceProvider.GetRequiredService<IResetPassword>()
                .ExecuteAsync(new ResetPasswordCommand(proof, NewPassword), cancellationToken);
            Assert.True(completed.Succeeded);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var resetAudit = await database.SharedAuditEvents.SingleAsync(
                audit => audit.ActionCode == IdentityAuditCodes.PasswordReset,
                cancellationToken);
            Assert.Equal(employeeId, resetAudit.ActorEmployeeId);
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var credential = await database.Set<EmployeeCredential>()
                .SingleAsync(candidate => candidate.EmployeeId == employeeId, cancellationToken);
            Assert.True(hasher.Verify(NewPassword, credential.PasswordHash));
            var reset = await database.Set<PasswordResetToken>().SingleAsync(cancellationToken);
            Assert.NotNull(reset.ConsumedAt);
        }
    }

    [Fact]
    public async Task Validate_rejects_invalid_token_and_complete_rejects_bad_proof()
    {
        var email = new CapturingPasswordResetEmailSender();
        await using var provider = CreateIdentityServices(email).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidatePasswordReset>()
                .ExecuteAsync(new ValidatePasswordResetCommand("not-real"), cancellationToken);
            Assert.False(validated.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidPasswordReset, validated.Error!.Code);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var completed = await scope.ServiceProvider.GetRequiredService<IResetPassword>()
                .ExecuteAsync(new ResetPasswordCommand("not-a-proof", NewPassword), cancellationToken);
            Assert.False(completed.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidPasswordReset, completed.Error!.Code);
        }
    }

    private ServiceCollection CreateIdentityServices(
        CapturingPasswordResetEmailSender email,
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
                ["Identity:HumanIdentityWorkerOrigin"] = "http://localhost:8787",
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
        services.AddSingleton<IPasswordResetEmailSender>(email);
        if (timeProvider is not null)
        {
            services.AddSingleton(timeProvider);
        }

        return services;
    }

    private static async Task<Guid> SeedActiveEmployeeWithCredentialAsync(
        ServiceProvider provider,
        string email,
        string password,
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
            Username = $"test-{employeeId:N}",
            DisplayName = "Active User",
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
        return employeeId;
    }

    private static string ReadToken(string resetUrl)
    {
        var uri = new Uri(resetUrl);
        foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0] == "token")
            {
                return Uri.UnescapeDataString(pair[1]);
            }
        }

        throw new InvalidOperationException("Reset URL did not contain a token.");
    }

    private static string CreatePrivateKeyPem()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    private sealed class CapturingPasswordResetEmailSender : IPasswordResetEmailSender
    {
        public string? ToEmail { get; private set; }
        public string? ResetUrl { get; private set; }
        public TimeSpan? Lifetime { get; private set; }

        public Task SendAsync(string toEmail, string resetUrl, TimeSpan lifetime, CancellationToken cancellationToken)
        {
            ToEmail = toEmail;
            ResetUrl = resetUrl;
            Lifetime = lifetime;
            return Task.CompletedTask;
        }
    }

    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
