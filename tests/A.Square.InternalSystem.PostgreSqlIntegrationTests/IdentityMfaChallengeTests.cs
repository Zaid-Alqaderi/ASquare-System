using System.Security.Cryptography;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Mfa.BeginEnrollment;
using A.Square.InternalSystem.Identity.Application.Mfa.Challenge;
using A.Square.InternalSystem.Identity.Application.Mfa.ConfirmEnrollment;
using A.Square.InternalSystem.Identity.Application.Mfa.DisableMfa;
using A.Square.InternalSystem.Identity.Application.Mfa.RegenerateRecoveryCodes;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Application.Sessions.EndBrowserSession;
using A.Square.InternalSystem.Identity.Application.Sessions.EstablishBrowserSession;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Mfa;
using A.Square.InternalSystem.Identity.Domain.Sessions;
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
public sealed class IdentityMfaChallengeTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Complete_challenge_issues_session_and_access_token_without_changing_status()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(provider, "challenge-ok@a-square.org", now, cancellationToken);

        string proof;
        await using (var scope = provider.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
        }

        CompleteMfaChallengeResult completed;
        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, ComputeTotp(seeded.Secret, now)), cancellationToken);
            Assert.True(result.Succeeded, result.Error?.Message);
            completed = result.Value!;
            Assert.Equal(seeded.EmployeeId, completed.EmployeeId);
            Assert.False(string.IsNullOrWhiteSpace(completed.RefreshToken));
            Assert.False(string.IsNullOrWhiteSpace(completed.AccessToken));
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(
                candidate => candidate.Id == seeded.EmployeeId,
                cancellationToken);
            Assert.Equal(EmploymentStatus.Active, employee.EmploymentStatus);
            var credential = await database.Set<EmployeeCredential>().SingleAsync(
                candidate => candidate.EmployeeId == seeded.EmployeeId,
                cancellationToken);
            Assert.True(credential.MfaEnabled);
            Assert.Equal(1, credential.AuthenticationVersion);
            Assert.Equal(now, credential.LastLoginAt);
            Assert.Equal(
                1,
                await database.SharedAuditEvents.CountAsync(
                    audit => audit.ActorEmployeeId == seeded.EmployeeId
                        && audit.ModuleCode == IdentityAuditCodes.ModuleCode
                        && audit.ActionCode == IdentityAuditCodes.SignInSucceeded,
                    cancellationToken));
            var session = await database.Set<EmployeeSession>().SingleAsync(cancellationToken);
            Assert.Equal(completed.SessionId, session.Id);
            Assert.Equal(seeded.EmployeeId, session.EmployeeId);
            Assert.NotEqual(completed.RefreshToken, session.RefreshHash);
            Assert.Equal(
                scope.ServiceProvider.GetRequiredService<ISessionTokenProvider>().Hash(completed.RefreshToken),
                session.RefreshHash);
            var access = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenValidator>()
                .Validate(completed.AccessToken, now);
            Assert.True(access.Succeeded);
            Assert.Equal(seeded.EmployeeId, access.Value!.EmployeeId);
            Assert.Equal(now.Add(IdentityDurations.HumanAccess), access.Value.ExpiresAt);
        }
    }

    [Fact]
    public async Task Complete_challenge_accepts_a_recovery_code()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(
            provider,
            "challenge-recovery@a-square.org",
            now,
            cancellationToken,
            recoveryCode: "A1B2C3D4E5");

        string proof;
        await using (var scope = provider.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, "A1B2C3D4E5"), cancellationToken);
            Assert.True(result.Succeeded, result.Error?.Message);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var recovery = await database.Set<RecoveryCode>().SingleAsync(cancellationToken);
            Assert.Equal(now, recovery.UsedAt);
        }
    }

    [Fact]
    public async Task Complete_challenge_rejects_wrong_code_expired_proof_and_wrong_purpose()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(provider, "challenge-fail@a-square.org", now, cancellationToken);

        string proof;
        string enrollmentProof;
        await using (var scope = provider.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
            enrollmentProof = scope.ServiceProvider.GetRequiredService<ISignedProofIssuer>()
                .IssueMfaEnrollment(seeded.EmployeeId, now);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var wrong = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, "000000"), cancellationToken);
            Assert.False(wrong.Succeeded);
            Assert.Equal(IdentityErrorCodes.MfaFailed, wrong.Error!.Code);
        }

        clock.UtcNow = now.Add(IdentityDurations.MfaChallenge).Add(MfaPendingProof.ClockSkew);
        await using (var scope = provider.CreateAsyncScope())
        {
            var expired = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(
                    new CompleteMfaChallengeCommand(proof, ComputeTotp(seeded.Secret, clock.UtcNow)),
                    cancellationToken);
            Assert.False(expired.Succeeded);
            Assert.Equal(IdentityErrorCodes.Expired, expired.Error!.Code);
        }

        clock.UtcNow = now;
        await using (var scope = provider.CreateAsyncScope())
        {
            var wrongPurpose = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(
                    new CompleteMfaChallengeCommand(enrollmentProof, ComputeTotp(seeded.Secret, now)),
                    cancellationToken);
            Assert.False(wrongPurpose.Succeeded);
            Assert.Equal(IdentityErrorCodes.Unauthorized, wrongPurpose.Error!.Code);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(
                candidate => candidate.Id == seeded.EmployeeId,
                cancellationToken);
            Assert.Equal(EmploymentStatus.Active, employee.EmploymentStatus);
            Assert.Null((await database.Set<EmployeeCredential>().SingleAsync(
                candidate => candidate.EmployeeId == seeded.EmployeeId,
                cancellationToken)).LastLoginAt);
            Assert.Equal(0, await database.Set<EmployeeSession>().CountAsync(cancellationToken));
        }
    }

    [Fact]
    public async Task Pending_proof_is_single_use_and_replay_after_success_is_rejected()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(provider, "challenge-replay@a-square.org", now, cancellationToken);

        string proof;
        await using (var scope = provider.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var wrong = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, "000000"), cancellationToken);
            Assert.Equal(IdentityErrorCodes.MfaFailed, wrong.Error!.Code);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            // A wrong code does not burn the proof; the correct code still completes the challenge.
            var ok = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, ComputeTotp(seeded.Secret, now)), cancellationToken);
            Assert.True(ok.Succeeded, ok.Error?.Message);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var validate = await scope.ServiceProvider.GetRequiredService<IValidateMfaPendingProof>()
                .ExecuteAsync(new ValidateMfaPendingProofCommand(proof), cancellationToken);
            Assert.Equal(IdentityErrorCodes.Unauthorized, validate.Error!.Code);

            var replay = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, ComputeTotp(seeded.Secret, now)), cancellationToken);
            Assert.Equal(IdentityErrorCodes.Unauthorized, replay.Error!.Code);

            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            Assert.Equal(
                1,
                await database.Set<EmployeeSession>().CountAsync(
                    session => session.EmployeeId == seeded.EmployeeId,
                    cancellationToken));
        }
    }

    [Fact]
    public async Task Concurrent_completions_with_one_proof_create_exactly_one_session()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(provider, "challenge-race@a-square.org", now, cancellationToken);

        string proof;
        await using (var scope = provider.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
        }

        var code = ComputeTotp(seeded.Secret, now);
        var attempts = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var scope = provider.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, code), cancellationToken);
        }));

        Assert.Single(attempts, attempt => attempt.Succeeded);
        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            Assert.Equal(
                1,
                await database.Set<EmployeeSession>().CountAsync(
                    session => session.EmployeeId == seeded.EmployeeId,
                    cancellationToken));
        }
    }

    [Fact]
    public async Task Expired_pending_proof_is_rejected_as_expired()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(provider, "challenge-expired@a-square.org", now, cancellationToken);

        string proof;
        await using (var scope = provider.CreateAsyncScope())
        {
            proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
        }

        clock.UtcNow = now.Add(IdentityDurations.MfaChallenge);
        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(
                    new CompleteMfaChallengeCommand(proof, ComputeTotp(seeded.Secret, clock.UtcNow)),
                    cancellationToken);
            Assert.Equal(IdentityErrorCodes.Expired, result.Error!.Code);
        }
    }

    [Fact]
    public async Task Establish_browser_session_accepts_issued_tokens()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(provider, "challenge-establish@a-square.org", now, cancellationToken);

        CompleteMfaChallengeResult completed;
        await using (var scope = provider.CreateAsyncScope())
        {
            var proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
            var result = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, ComputeTotp(seeded.Secret, now)), cancellationToken);
            Assert.True(result.Succeeded, result.Error?.Message);
            completed = result.Value!;
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var established = await scope.ServiceProvider.GetRequiredService<IEstablishBrowserSession>()
                .ExecuteAsync(
                    new EstablishBrowserSessionCommand(completed.AccessToken, completed.RefreshToken),
                    cancellationToken);
            Assert.True(established.Succeeded, established.Error?.Message);
            Assert.Equal(seeded.EmployeeId, established.Value!.EmployeeId);
            Assert.Equal(completed.SessionId, established.Value.SessionId);
        }
    }

    [Fact]
    public async Task End_browser_session_revokes_the_issued_refresh_session()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(provider, "challenge-logout@a-square.org", now, cancellationToken);

        CompleteMfaChallengeResult completed;
        await using (var scope = provider.CreateAsyncScope())
        {
            var proof = await scope.ServiceProvider.IssueMfaPendingProofAsync(seeded.EmployeeId, now, cancellationToken);
            var result = await scope.ServiceProvider.GetRequiredService<ICompleteMfaChallenge>()
                .ExecuteAsync(new CompleteMfaChallengeCommand(proof, ComputeTotp(seeded.Secret, now)), cancellationToken);
            Assert.True(result.Succeeded, result.Error?.Message);
            completed = result.Value!;
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var ended = await scope.ServiceProvider.GetRequiredService<IEndBrowserSession>()
                .ExecuteAsync(new EndBrowserSessionCommand(completed.RefreshToken), cancellationToken);
            Assert.True(ended.Succeeded, ended.Error?.Message);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var session = await database.Set<EmployeeSession>().SingleAsync(
                candidate => candidate.Id == completed.SessionId,
                cancellationToken);
            Assert.Equal(now, session.RevokedAt);
        }
    }

    [Fact]
    public async Task End_browser_session_without_refresh_token_is_idempotent()
    {
        var now = DateTimeOffset.Parse("2026-09-12T16:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using var scope = provider.CreateAsyncScope();
        var ended = await scope.ServiceProvider.GetRequiredService<IEndBrowserSession>()
            .ExecuteAsync(new EndBrowserSessionCommand(null), cancellationToken);
        Assert.True(ended.Succeeded, ended.Error?.Message);
    }

    [Fact]
    public async Task Recovery_code_regeneration_enrollment_and_disable_each_write_a_shared_audit_row()
    {
        var now = DateTimeOffset.Parse("2026-09-25T10:00:00Z");
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var seeded = await SeedEnrolledEmployeeAsync(provider, "mfa-audit@a-square.org", now, cancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var credential = await database.Set<EmployeeCredential>().SingleAsync(cancellationToken);
            credential.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Hash("correct-horse-battery");
            await database.SaveChangesAsync(cancellationToken);

            var regenerated = await scope.ServiceProvider.GetRequiredService<IRegenerateRecoveryCodes>()
                .ExecuteAsync(new RegenerateRecoveryCodesCommand(seeded.EmployeeId), cancellationToken);
            Assert.True(regenerated.Succeeded, regenerated.Error?.Message);
        }

        // Re-enrol: begin, then confirm with a TOTP code computed from the stored (protected) enrollment secret.
        Guid challengeId;
        byte[] enrollmentSecret;
        await using (var scope = provider.CreateAsyncScope())
        {
            var begun = await scope.ServiceProvider.GetRequiredService<IBeginMfaEnrollment>()
                .ExecuteAsync(new BeginMfaEnrollmentCommand(seeded.EmployeeId), cancellationToken);
            Assert.True(begun.Succeeded, begun.Error?.Message);
            challengeId = begun.Value!.ChallengeId;
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var enrollment = await database.Set<MfaEnrollment>().SingleAsync(item => item.Id == begun.Value.EnrollmentId, cancellationToken);
            enrollmentSecret = scope.ServiceProvider.GetRequiredService<IMfaSecretProtector>().Unprotect(enrollment.ProtectedSecret);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var confirmed = await scope.ServiceProvider.GetRequiredService<IConfirmMfaEnrollment>()
                .ExecuteAsync(new ConfirmMfaEnrollmentCommand(challengeId, ComputeTotp(enrollmentSecret, now)), cancellationToken);
            Assert.True(confirmed.Succeeded, confirmed.Error?.Message);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var disabled = await scope.ServiceProvider.GetRequiredService<IDisableMfa>()
                .ExecuteAsync(new DisableMfaCommand(seeded.EmployeeId, "correct-horse-battery"), cancellationToken);
            Assert.True(disabled.Succeeded, disabled.Error?.Message);
        }

        await using var verify = provider.CreateAsyncScope();
        var audits = await verify.ServiceProvider.GetRequiredService<InternalSystemDbContext>().SharedAuditEvents
            .Where(audit => audit.ModuleCode == IdentityAuditCodes.ModuleCode && audit.ActorEmployeeId == seeded.EmployeeId)
            .Select(audit => audit.ActionCode)
            .ToListAsync(cancellationToken);
        Assert.Equal(
            new[]
            {
                IdentityAuditCodes.MfaDisabled,
                IdentityAuditCodes.MfaEnrolled,
                IdentityAuditCodes.RecoveryCodesRegenerated,
            },
            audits.Order(StringComparer.Ordinal).ToArray());
    }

    private async Task<SeededChallengeEmployee> SeedEnrolledEmployeeAsync(
        ServiceProvider provider,
        string email,
        DateTimeOffset now,
        CancellationToken cancellationToken,
        string? recoveryCode = null)
    {
        var employeeId = Guid.NewGuid();
        await using var scope = provider.CreateAsyncScope();
        var totp = scope.ServiceProvider.GetRequiredService<ITotpProvider>();
        var protector = scope.ServiceProvider.GetRequiredService<IMfaSecretProtector>();
        var tokens = scope.ServiceProvider.GetRequiredService<ISecureTokenGenerator>();
        var secret = totp.CreateSecret();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        database.Set<Employee>().Add(new Employee
        {
            Id = employeeId,
            EmployeeNumber = employeeId.ToString("N")[..16],
            Username = $"test-{employeeId:N}",
            DisplayName = "Challenge User",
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
            PasswordHash = "seeded-password-hash",
            AuthenticationVersion = 1,
            MfaEnabled = true,
            CreatedAt = now,
            UpdatedAt = now,
        });
        database.Set<MfaMethod>().Add(new MfaMethod
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            MethodType = MfaMethodType.Totp,
            ProtectedSecret = protector.Protect(secret),
            IsVerified = true,
            CreatedAt = now,
            VerifiedAt = now,
        });
        if (recoveryCode is not null)
        {
            database.Set<RecoveryCode>().Add(new RecoveryCode
            {
                Id = Guid.NewGuid(),
                EmployeeId = employeeId,
                CodeHash = tokens.Hash(recoveryCode),
                CreatedAt = now,
            });
        }

        await database.SaveChangesAsync(cancellationToken);
        return new SeededChallengeEmployee(employeeId, secret);
    }

    private ServiceCollection CreateIdentityServices(TimeProvider timeProvider)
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
        services.AddSingleton(timeProvider);
        return services;
    }

    private static string ComputeTotp(byte[] secret, DateTimeOffset now)
    {
        var timestep = now.ToUnixTimeSeconds() / 30;
        Span<byte> counter = stackalloc byte[8];
        BitConverter.TryWriteBytes(counter, timestep);
        if (BitConverter.IsLittleEndian)
        {
            counter.Reverse();
        }

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(secret, counter, hash);
        var offset = hash[19] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private static string CreatePrivateKeyPem()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    private sealed record SeededChallengeEmployee(Guid EmployeeId, byte[] Secret);

    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
    }
}
