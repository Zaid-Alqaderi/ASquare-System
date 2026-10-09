using System.Security.Cryptography;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Activation.CompleteActivation;
using A.Square.InternalSystem.Identity.Application.Activation.CreateActivation;
using A.Square.InternalSystem.Identity.Application.Activation.ValidateActivation;
using A.Square.InternalSystem.Identity.Application.Mfa.Enrollment;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Activation;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Mfa;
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
public sealed class IdentityActivationTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string Password = "activation-pass";
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Create_activation_stores_hash_sends_email_and_uses_fifteen_minute_expiry()
    {
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "create@a-square.org", cancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
                .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken);
            Assert.True(result.Succeeded);
            Assert.NotEqual(Guid.Empty, result.Value!.ActivationId);
        }

        Assert.Equal("create@a-square.org", email.ToEmail);
        Assert.False(string.IsNullOrWhiteSpace(email.ActivationUrl));
        Assert.Equal(IdentityDurations.Activation, email.Lifetime);
        var rawToken = ReadToken(email.ActivationUrl!);
        Assert.Contains("/activate?token=", email.ActivationUrl);
        Assert.Contains(rawToken, email.ActivationUrl);

        await using (var scope = provider.CreateAsyncScope())
        {
            var tokens = scope.ServiceProvider.GetRequiredService<ISecureTokenGenerator>();
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var activation = await database.Set<EmployeeActivation>().SingleAsync(cancellationToken);
            Assert.Equal(employeeId, activation.EmployeeId);
            Assert.Equal(tokens.Hash(rawToken), activation.TokenHash);
            Assert.NotEqual(rawToken, activation.TokenHash);
            Assert.Equal(now, activation.CreatedAt);
            Assert.Equal(now.Add(IdentityDurations.Activation), activation.ExpiresAt);
            Assert.Null(activation.ConsumedAt);
        }
    }

    [Fact]
    public async Task Create_activation_invalidates_previous_outstanding_token()
    {
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "repeat@a-square.org", cancellationToken);

        string firstToken;
        await using (var scope = provider.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
                .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken)).Succeeded);
            firstToken = ReadToken(email.ActivationUrl!);
        }

        clock.UtcNow = now.Add(IdentityDurations.ActivationResend);
        await using (var scope = provider.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
                .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken)).Succeeded);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var first = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(firstToken), cancellationToken);
            Assert.False(first.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidActivation, first.Error!.Code);

            var second = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(ReadToken(email.ActivationUrl!)), cancellationToken);
            Assert.True(second.Succeeded);
        }
    }

    [Fact]
    public async Task Create_activation_rejects_resend_within_five_minutes()
    {
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "cooldown@a-square.org", cancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
                .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken)).Succeeded);
        }

        clock.UtcNow = now.Add(IdentityDurations.ActivationResend).AddSeconds(-1);
        await using (var scope = provider.CreateAsyncScope())
        {
            var cooldown = await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
                .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken);
            Assert.False(cooldown.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidRequest, cooldown.Error!.Code);
            Assert.Equal("An activation email was already sent. Try again in 5 minutes.", cooldown.Error.Message);
        }

        clock.UtcNow = now.Add(IdentityDurations.ActivationResend);
        await using (var scope = provider.CreateAsyncScope())
        {
            Assert.True((await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
                .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken)).Succeeded);
        }
    }

    [Fact]
    public async Task Create_activation_rejects_non_pending_employee()
    {
        var email = new CapturingActivationEmailSender();
        await using var provider = CreateIdentityServices(email).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "active-send@a-square.org", cancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(
                candidate => candidate.Id == employeeId,
                cancellationToken);
            employee.EmploymentStatus = EmploymentStatus.Active;
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
                .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken);
            Assert.False(result.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidRequest, result.Error!.Code);
            Assert.Equal("Activation can only be created for a pending employee.", result.Error.Message);
        }
    }

    [Fact]
    public async Task Validate_activation_issues_employee_activation_proof_and_email()
    {
        var email = new CapturingActivationEmailSender();
        await using var provider = CreateIdentityServices(email).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "valid@a-square.org", cancellationToken);
        var token = await CreateTokenAsync(provider, employeeId, email, cancellationToken);

        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
            .ExecuteAsync(new ValidateActivationCommand(token), cancellationToken);
        Assert.True(result.Succeeded);
        Assert.Equal("valid@a-square.org", result.Value!.Email);
        var proof = scope.ServiceProvider.GetRequiredService<ISignedProofValidator>()
            .ValidateEmployeeActivation(result.Value.ActivationProof, DateTimeOffset.UtcNow);
        Assert.True(proof.Succeeded);
        Assert.Equal(employeeId, proof.Value!.EmployeeId);
        Assert.Equal(IdentityProofs.EmployeeActivationPurpose, proof.Value.Purpose);
        Assert.NotNull(proof.Value.ActivationId);
    }

    [Fact]
    public async Task Validate_activation_returns_generic_invalid_for_unknown_expired_consumed_and_non_pending()
    {
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;

        await using (var scope = provider.CreateAsyncScope())
        {
            var unknown = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand("unknown-token"), cancellationToken);
            AssertInvalidActivation(unknown);
        }

        var pendingId = await SeedPendingEmployeeAsync(provider, "expired@a-square.org", cancellationToken);
        var expiredToken = await CreateTokenAsync(provider, pendingId, email, cancellationToken);
        clock.UtcNow = now.Add(IdentityDurations.Activation).AddSeconds(1);
        await using (var scope = provider.CreateAsyncScope())
        {
            var expired = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(expiredToken), cancellationToken);
            AssertInvalidActivation(expired);
        }

        clock.UtcNow = now;
        var consumedId = await SeedPendingEmployeeAsync(provider, "consumed@a-square.org", cancellationToken);
        var consumedToken = await CreateTokenAsync(provider, consumedId, email, cancellationToken);
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(consumedToken), cancellationToken);
            Assert.True(validated.Succeeded);
            var completed = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
                .ExecuteAsync(new CompleteActivationCommand(validated.Value!.ActivationProof, Password), cancellationToken);
            Assert.True(completed.Succeeded);
            var consumed = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(consumedToken), cancellationToken);
            AssertInvalidActivation(consumed);
        }

        var activeId = await SeedPendingEmployeeAsync(provider, "active@a-square.org", cancellationToken);
        var activeToken = await CreateTokenAsync(provider, activeId, email, cancellationToken);
        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == activeId, cancellationToken);
            employee.EmploymentStatus = EmploymentStatus.Active;
            await database.SaveChangesAsync(cancellationToken);
            var notPending = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(activeToken), cancellationToken);
            AssertInvalidActivation(notPending);
        }
    }

    [Fact]
    public async Task Complete_activation_stores_password_consumes_token_and_does_not_activate()
    {
        var email = new CapturingActivationEmailSender();
        await using var provider = CreateIdentityServices(email).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "complete@a-square.org", cancellationToken);
        var token = await CreateTokenAsync(provider, employeeId, email, cancellationToken);

        string enrollmentToken;
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(token), cancellationToken);
            Assert.True(validated.Succeeded);
            var completed = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
                .ExecuteAsync(new CompleteActivationCommand(validated.Value!.ActivationProof, Password), cancellationToken);
            Assert.True(completed.Succeeded);
            enrollmentToken = completed.Value!.MfaEnrollmentToken;
            Assert.False(string.IsNullOrWhiteSpace(enrollmentToken));
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var enrollmentJwt = scope.ServiceProvider.GetRequiredService<ISignedProofValidator>()
                .ValidateMfaEnrollment(enrollmentToken, DateTimeOffset.UtcNow);
            Assert.False(enrollmentJwt.Succeeded);

            var tokens = scope.ServiceProvider.GetRequiredService<ISecureTokenGenerator>();
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);
            Assert.Equal(EmploymentStatus.PendingOnboarding, employee.EmploymentStatus);
            var credential = await database.Set<EmployeeCredential>().SingleAsync(
                candidate => candidate.EmployeeId == employeeId && candidate.RevokedAt == null,
                cancellationToken);
            Assert.False(credential.MfaEnabled);
            Assert.Equal(1, credential.AuthenticationVersion);
            Assert.True(scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Verify(Password, credential.PasswordHash));
            var activation = await database.Set<EmployeeActivation>().SingleAsync(cancellationToken);
            Assert.NotNull(activation.ConsumedAt);
            var enrollment = await database.Set<MfaEnrollmentToken>().SingleAsync(cancellationToken);
            Assert.Null(enrollment.ConsumedAt);
            Assert.Equal(tokens.Hash(enrollmentToken), enrollment.TokenHash);
            Assert.Equal(employeeId, enrollment.EmployeeId);
        }
    }

    [Fact]
    public async Task Complete_activation_rejects_expired_wrong_purpose_consumed_non_pending_and_short_password()
    {
        var now = DateTimeOffset.Parse("2026-09-10T08:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "reject@a-square.org", cancellationToken);
        var token = await CreateTokenAsync(provider, employeeId, email, cancellationToken);

        string activationProof;
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(token), cancellationToken);
            activationProof = validated.Value!.ActivationProof;

            var shortPassword = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
                .ExecuteAsync(new CompleteActivationCommand(activationProof, "short"), cancellationToken);
            Assert.False(shortPassword.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidRequest, shortPassword.Error!.Code);

            var loginProof = await scope.ServiceProvider.IssueMfaPendingProofAsync(employeeId, now, cancellationToken);
            var wrongPurpose = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
                .ExecuteAsync(new CompleteActivationCommand(loginProof, Password), cancellationToken);
            AssertInvalidActivation(wrongPurpose);
        }

        clock.UtcNow = now.Add(IdentityDurations.ActivationProof).Add(MfaPendingProof.ClockSkew);
        await using (var scope = provider.CreateAsyncScope())
        {
            var expiredProof = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
                .ExecuteAsync(new CompleteActivationCommand(activationProof, Password), cancellationToken);
            AssertInvalidActivation(expiredProof);
        }

        clock.UtcNow = now;
        await using (var scope = provider.CreateAsyncScope())
        {
            var first = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
                .ExecuteAsync(new CompleteActivationCommand(activationProof, Password), cancellationToken);
            Assert.True(first.Succeeded);
            var consumed = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
                .ExecuteAsync(new CompleteActivationCommand(activationProof, Password), cancellationToken);
            AssertInvalidActivation(consumed);
        }

        var otherId = await SeedPendingEmployeeAsync(provider, "status@a-square.org", cancellationToken);
        var otherToken = await CreateTokenAsync(provider, otherId, email, cancellationToken);
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(otherToken), cancellationToken);
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == otherId, cancellationToken);
            employee.EmploymentStatus = EmploymentStatus.Active;
            await database.SaveChangesAsync(cancellationToken);
            var notPending = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
                .ExecuteAsync(new CompleteActivationCommand(validated.Value!.ActivationProof, Password), cancellationToken);
            AssertInvalidActivation(notPending);
        }
    }

    [Fact]
    public async Task Concurrent_complete_activation_succeeds_only_once()
    {
        var email = new CapturingActivationEmailSender();
        await using var provider = CreateIdentityServices(email).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "race@a-square.org", cancellationToken);
        var token = await CreateTokenAsync(provider, employeeId, email, cancellationToken);

        string activationProof;
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
                .ExecuteAsync(new ValidateActivationCommand(token), cancellationToken);
            activationProof = validated.Value!.ActivationProof;
        }

        await using var firstScope = provider.CreateAsyncScope();
        await using var secondScope = provider.CreateAsyncScope();
        var command = new CompleteActivationCommand(activationProof, Password);
        var results = await Task.WhenAll(
            firstScope.ServiceProvider.GetRequiredService<ICompleteActivation>().ExecuteAsync(command, cancellationToken),
            secondScope.ServiceProvider.GetRequiredService<ICompleteActivation>().ExecuteAsync(command, cancellationToken));

        Assert.Equal(1, results.Count(result => result.Succeeded));
        Assert.Equal(1, results.Count(result => !result.Succeeded));

        await using var verify = provider.CreateAsyncScope();
        var database = verify.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);
        Assert.Equal(EmploymentStatus.PendingOnboarding, employee.EmploymentStatus);
        Assert.Equal(1, await database.Set<EmployeeCredential>().CountAsync(
            candidate => candidate.EmployeeId == employeeId && candidate.RevokedAt == null,
            cancellationToken));
    }

    [Fact]
    public async Task Validate_enrollment_issues_mfa_enrollment_jwt_without_consuming_the_token()
    {
        var email = new CapturingActivationEmailSender();
        await using var provider = CreateIdentityServices(email).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "enroll-validate@a-square.org", cancellationToken);
        var enrollmentToken = await CompletePasswordAsync(provider, employeeId, email, cancellationToken);

        string enrollmentProof;
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateMfaEnrollmentToken>()
                .ExecuteAsync(new ValidateMfaEnrollmentTokenCommand(enrollmentToken), cancellationToken);
            Assert.True(validated.Succeeded);
            enrollmentProof = validated.Value!.EnrollmentProof;
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var proof = scope.ServiceProvider.GetRequiredService<ISignedProofValidator>()
                .ValidateMfaEnrollment(enrollmentProof, DateTimeOffset.UtcNow);
            Assert.True(proof.Succeeded);
            Assert.Equal(employeeId, proof.Value!.EmployeeId);
            Assert.Equal(IdentityProofs.MfaEnrollmentPurpose, proof.Value.Purpose);

            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var stored = await database.Set<MfaEnrollmentToken>().SingleAsync(cancellationToken);
            Assert.Null(stored.ConsumedAt);
            var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);
            Assert.Equal(EmploymentStatus.PendingOnboarding, employee.EmploymentStatus);
        }
    }

    [Fact]
    public async Task Complete_enrollment_totp_enables_mfa_and_rejects_replay_expired_and_already_enrolled()
    {
        var now = DateTimeOffset.Parse("2026-09-11T08:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "enroll-complete@a-square.org", cancellationToken);
        var enrollmentToken = await CompletePasswordAsync(provider, employeeId, email, cancellationToken);

        string enrollmentProof;
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateMfaEnrollmentToken>()
                .ExecuteAsync(new ValidateMfaEnrollmentTokenCommand(enrollmentToken), cancellationToken);
            enrollmentProof = validated.Value!.EnrollmentProof;
            var setup = await scope.ServiceProvider.GetRequiredService<ISetupMfaEnrollment>()
                .ExecuteAsync(new SetupMfaEnrollmentCommand(enrollmentProof), cancellationToken);
            Assert.True(setup.Succeeded);
            Assert.False(string.IsNullOrWhiteSpace(setup.Value!.OtpauthUrl));
            Assert.Contains(setup.Value.SharedSecret, setup.Value.OtpauthUrl);
        }

        string code;
        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var enrollment = await database.Set<MfaEnrollment>().SingleAsync(cancellationToken);
            var secret = scope.ServiceProvider.GetRequiredService<IMfaSecretProtector>()
                .Unprotect(enrollment.ProtectedSecret);
            code = ComputeTotp(secret, now);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var completed = await scope.ServiceProvider.GetRequiredService<ICompleteMfaEnrollment>()
                .ExecuteAsync(new CompleteMfaEnrollmentCommand(enrollmentProof, code), cancellationToken);
            Assert.True(completed.Succeeded);
            Assert.Equal(8, completed.Value!.RecoveryCodes.Count);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);
            // Enrolling MFA finishes the credential; employment status stays with Organization (D-028).
            Assert.Equal(EmploymentStatus.PendingOnboarding, employee.EmploymentStatus);
            var credential = await database.Set<EmployeeCredential>().SingleAsync(
                candidate => candidate.EmployeeId == employeeId && candidate.RevokedAt == null,
                cancellationToken);
            Assert.True(credential.MfaEnabled);
            Assert.Equal(2, credential.AuthenticationVersion);
            var stored = await database.Set<MfaEnrollmentToken>().SingleAsync(cancellationToken);
            Assert.NotNull(stored.ConsumedAt);

            var replay = await scope.ServiceProvider.GetRequiredService<ICompleteMfaEnrollment>()
                .ExecuteAsync(new CompleteMfaEnrollmentCommand(enrollmentProof, code), cancellationToken);
            Assert.False(replay.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidEnrollment, replay.Error!.Code);
        }

        clock.UtcNow = now.Add(IdentityDurations.MfaEnrollment).AddSeconds(1);
        var expiredId = await SeedPendingEmployeeAsync(provider, "enroll-expired@a-square.org", cancellationToken);
        clock.UtcNow = now;
        var expiredToken = await CompletePasswordAsync(provider, expiredId, email, cancellationToken);
        clock.UtcNow = now.Add(IdentityDurations.MfaEnrollment).AddSeconds(1);
        await using (var scope = provider.CreateAsyncScope())
        {
            var expired = await scope.ServiceProvider.GetRequiredService<IValidateMfaEnrollmentToken>()
                .ExecuteAsync(new ValidateMfaEnrollmentTokenCommand(expiredToken), cancellationToken);
            Assert.False(expired.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidEnrollment, expired.Error!.Code);
        }

        clock.UtcNow = now;
        var enrolledId = await SeedPendingEmployeeAsync(provider, "enroll-already@a-square.org", cancellationToken);
        var alreadyToken = await CompletePasswordAsync(provider, enrolledId, email, cancellationToken);
        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            database.Set<MfaMethod>().Add(new MfaMethod
            {
                Id = Guid.NewGuid(),
                EmployeeId = enrolledId,
                MethodType = MfaMethodType.Totp,
                ProtectedSecret = "protected",
                IsVerified = true,
                CreatedAt = now,
                VerifiedAt = now,
            });
            await database.SaveChangesAsync(cancellationToken);
            var already = await scope.ServiceProvider.GetRequiredService<IValidateMfaEnrollmentToken>()
                .ExecuteAsync(new ValidateMfaEnrollmentTokenCommand(alreadyToken), cancellationToken);
            Assert.False(already.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidEnrollment, already.Error!.Code);
        }
    }

    [Fact]
    public async Task Setup_enrollment_reuses_outstanding_secret_and_complete_enables_mfa()
    {
        var now = DateTimeOffset.Parse("2026-09-11T08:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "enroll-idempotent@a-square.org", cancellationToken);
        var enrollmentToken = await CompletePasswordAsync(provider, employeeId, email, cancellationToken);

        string enrollmentProof;
        SetupMfaEnrollmentResult first;
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateMfaEnrollmentToken>()
                .ExecuteAsync(new ValidateMfaEnrollmentTokenCommand(enrollmentToken), cancellationToken);
            Assert.True(validated.Succeeded);
            enrollmentProof = validated.Value!.EnrollmentProof;
            var setup = await scope.ServiceProvider.GetRequiredService<ISetupMfaEnrollment>()
                .ExecuteAsync(new SetupMfaEnrollmentCommand(enrollmentProof), cancellationToken);
            Assert.True(setup.Succeeded);
            first = setup.Value!;
            Assert.False(string.IsNullOrWhiteSpace(first.SharedSecret));
            Assert.Contains(first.SharedSecret, first.OtpauthUrl);
        }

        SetupMfaEnrollmentResult second;
        await using (var scope = provider.CreateAsyncScope())
        {
            var setup = await scope.ServiceProvider.GetRequiredService<ISetupMfaEnrollment>()
                .ExecuteAsync(new SetupMfaEnrollmentCommand(enrollmentProof), cancellationToken);
            Assert.True(setup.Succeeded);
            second = setup.Value!;
        }

        Assert.Equal(first.SharedSecret, second.SharedSecret);
        Assert.Equal(first.EnrollmentId, second.EnrollmentId);
        Assert.Equal(first.ChallengeId, second.ChallengeId);

        string code;
        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            Assert.Equal(1, await database.Set<MfaChallenge>().CountAsync(
                challenge =>
                    challenge.EmployeeId == employeeId
                    && challenge.Purpose == MfaChallengePurpose.Enrollment
                    && challenge.CompletedAt == null,
                cancellationToken));
            Assert.Equal(1, await database.Set<MfaEnrollment>().CountAsync(
                enrollment => enrollment.EmployeeId == employeeId && enrollment.ConfirmedAt == null,
                cancellationToken));
            var enrollment = await database.Set<MfaEnrollment>()
                .SingleAsync(candidate => candidate.Id == first.EnrollmentId, cancellationToken);
            var secret = scope.ServiceProvider.GetRequiredService<IMfaSecretProtector>()
                .Unprotect(enrollment.ProtectedSecret);
            Assert.Equal(first.SharedSecret, scope.ServiceProvider.GetRequiredService<ITotpProvider>().FormatSecret(secret));
            var challenge = await database.Set<MfaChallenge>()
                .SingleAsync(candidate => candidate.Id == first.ChallengeId, cancellationToken);
            Assert.Equal(enrollment.Id, challenge.EnrollmentId);
            Assert.Null(challenge.CompletedAt);
            code = ComputeTotp(secret, now);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var completed = await scope.ServiceProvider.GetRequiredService<ICompleteMfaEnrollment>()
                .ExecuteAsync(new CompleteMfaEnrollmentCommand(enrollmentProof, code), cancellationToken);
            Assert.True(completed.Succeeded);
            Assert.Equal(8, completed.Value!.RecoveryCodes.Count);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);
            Assert.Equal(EmploymentStatus.PendingOnboarding, employee.EmploymentStatus);
            Assert.True((await database.Set<EmployeeCredential>().SingleAsync(
                candidate => candidate.EmployeeId == employeeId && candidate.RevokedAt == null,
                cancellationToken)).MfaEnabled);
            Assert.Equal(0, await database.Set<MfaChallenge>().CountAsync(
                challenge =>
                    challenge.EmployeeId == employeeId
                    && challenge.Purpose == MfaChallengePurpose.Enrollment
                    && challenge.CompletedAt == null,
                cancellationToken));
        }
    }

    [Fact]
    public async Task Complete_enrollment_is_rejected_for_a_deactivated_employee()
    {
        var now = DateTimeOffset.Parse("2026-09-11T08:00:00Z");
        var email = new CapturingActivationEmailSender();
        var clock = new MutableTimeProvider(now);
        await using var provider = CreateIdentityServices(email, clock).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedPendingEmployeeAsync(provider, "enroll-offboard@a-square.org", cancellationToken);
        var enrollmentToken = await CompletePasswordAsync(provider, employeeId, email, cancellationToken);

        string enrollmentProof;
        string code;
        await using (var scope = provider.CreateAsyncScope())
        {
            var validated = await scope.ServiceProvider.GetRequiredService<IValidateMfaEnrollmentToken>()
                .ExecuteAsync(new ValidateMfaEnrollmentTokenCommand(enrollmentToken), cancellationToken);
            enrollmentProof = validated.Value!.EnrollmentProof;
            var setup = await scope.ServiceProvider.GetRequiredService<ISetupMfaEnrollment>()
                .ExecuteAsync(new SetupMfaEnrollmentCommand(enrollmentProof), cancellationToken);
            Assert.True(setup.Succeeded);
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var enrollment = await database.Set<MfaEnrollment>().SingleAsync(cancellationToken);
            var secret = scope.ServiceProvider.GetRequiredService<IMfaSecretProtector>()
                .Unprotect(enrollment.ProtectedSecret);
            code = ComputeTotp(secret, now);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);
            employee.EmploymentStatus = EmploymentStatus.Deactivated;
            employee.DeactivatedAt = now;
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var completed = await scope.ServiceProvider.GetRequiredService<ICompleteMfaEnrollment>()
                .ExecuteAsync(new CompleteMfaEnrollmentCommand(enrollmentProof, code), cancellationToken);
            Assert.False(completed.Succeeded);
            Assert.Equal(IdentityErrorCodes.InvalidEnrollment, completed.Error!.Code);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
            var employee = await database.Set<Employee>().SingleAsync(candidate => candidate.Id == employeeId, cancellationToken);
            Assert.Equal(EmploymentStatus.Deactivated, employee.EmploymentStatus);
            Assert.False((await database.Set<EmployeeCredential>().SingleAsync(
                candidate => candidate.EmployeeId == employeeId && candidate.RevokedAt == null,
                cancellationToken)).MfaEnabled);
        }
    }

    private static async Task<string> CompletePasswordAsync(
        ServiceProvider provider,
        Guid employeeId,
        CapturingActivationEmailSender email,
        CancellationToken cancellationToken)
    {
        var token = await CreateTokenAsync(provider, employeeId, email, cancellationToken);
        await using var scope = provider.CreateAsyncScope();
        var validated = await scope.ServiceProvider.GetRequiredService<IValidateActivation>()
            .ExecuteAsync(new ValidateActivationCommand(token), cancellationToken);
        Assert.True(validated.Succeeded);
        var completed = await scope.ServiceProvider.GetRequiredService<ICompleteActivation>()
            .ExecuteAsync(new CompleteActivationCommand(validated.Value!.ActivationProof, Password), cancellationToken);
        Assert.True(completed.Succeeded);
        return completed.Value!.MfaEnrollmentToken;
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

    private ServiceCollection CreateIdentityServices(
        CapturingActivationEmailSender email,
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
        services.AddOrganizationInfrastructure();
        services.AddScoped<ISharedAuditEventWriter, SharedAuditEventWriter>();
        services.AddScoped<IIdentityAuditWriter, DatabaseIdentityAuditWriter>();
        services.AddIdentityInfrastructure();
        services.AddSingleton<IActivationEmailSender>(email);
        if (timeProvider is not null)
        {
            services.AddSingleton(timeProvider);
        }

        return services;
    }

    private static async Task<Guid> SeedPendingEmployeeAsync(
        ServiceProvider provider,
        string email,
        CancellationToken cancellationToken)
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
            DisplayName = "Pending User",
            WorkEmail = email,
            EmploymentStatus = EmploymentStatus.PendingOnboarding,
            HiredAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
        return employeeId;
    }

    private static async Task<string> CreateTokenAsync(
        ServiceProvider provider,
        Guid employeeId,
        CapturingActivationEmailSender email,
        CancellationToken cancellationToken)
    {
        await using var scope = provider.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<ICreateActivation>()
            .ExecuteAsync(new CreateActivationCommand(employeeId), cancellationToken);
        Assert.True(result.Succeeded);
        return ReadToken(email.ActivationUrl!);
    }

    private static void AssertInvalidActivation<T>(IdentityResult<T> result)
    {
        Assert.False(result.Succeeded);
        Assert.Equal(IdentityErrorCodes.InvalidActivation, result.Error!.Code);
        Assert.Equal(ActivationErrorsPublicMessage, result.Error.Message);
    }

    private const string ActivationErrorsPublicMessage = "This activation link is invalid or has expired.";

    private static string ReadToken(string activationUrl)
    {
        var uri = new Uri(activationUrl);
        foreach (var part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0] == "token")
            {
                return Uri.UnescapeDataString(pair[1]);
            }
        }

        throw new InvalidOperationException("Activation URL did not contain a token.");
    }

    private static string CreatePrivateKeyPem()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    private sealed class CapturingActivationEmailSender : IActivationEmailSender
    {
        public string? ToEmail { get; private set; }
        public string? ActivationUrl { get; private set; }
        public TimeSpan? Lifetime { get; private set; }

        public Task SendAsync(string toEmail, string activationUrl, TimeSpan lifetime, CancellationToken cancellationToken)
        {
            ToEmail = toEmail;
            ActivationUrl = activationUrl;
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
