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
                FamilyStartedAt = now,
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

    [Fact]
    public async Task Suspension_and_automatic_lockout_are_separate_columns_and_restore_clears_both()
    {
        var now = DateTimeOffset.Parse("2026-09-25T09:00:00Z");
        await using var provider = CreateServices(new MutableTimeProvider(now)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var employeeId = await SeedAsync(provider, "separate@a-square.org", EmploymentStatus.Active, cancellationToken);

        for (var attempt = 0; attempt < IdentityLockoutPolicy.FailuresPerStage; attempt++)
        {
            await VerifyAsync(provider, "separate@a-square.org", "wrong-password", cancellationToken);
        }

        var lockedOut = await LoadCredentialAsync(provider, employeeId, cancellationToken);
        Assert.Null(lockedOut.SuspendedAt);
        Assert.Equal(1, lockedOut.LockoutLevel);
        Assert.Equal(now.AddMinutes(10), lockedOut.LockoutUntil);

        await using (var scope = provider.CreateAsyncScope())
        {
            var suspended = await scope.ServiceProvider.GetRequiredService<ISuspendCredential>()
                .ExecuteAsync(new SuspendCredentialCommand(employeeId), cancellationToken);
            Assert.True(suspended.Succeeded);
        }

        // Suspending writes suspended_at and the version bump only; the lockout columns stay as the policy left them.
        var suspendedAndLockedOut = await LoadCredentialAsync(provider, employeeId, cancellationToken);
        Assert.Equal(now, suspendedAndLockedOut.SuspendedAt);
        Assert.Equal(1, suspendedAndLockedOut.LockoutLevel);
        Assert.Equal(now.AddMinutes(10), suspendedAndLockedOut.LockoutUntil);
        Assert.Equal(0, suspendedAndLockedOut.FailedLoginCount);
        Assert.Equal(2, suspendedAndLockedOut.AuthenticationVersion);

        // Suspended is refused before the password is checked, so wrong passwords are not counted toward a lockout.
        for (var attempt = 0; attempt < IdentityLockoutPolicy.FailuresPerStage; attempt++)
        {
            var refused = await VerifyAsync(provider, "separate@a-square.org", "wrong-password", cancellationToken);
            Assert.Equal(IdentityErrorCodes.Suspended, refused.Error!.Code);
        }

        var stillSuspended = await LoadCredentialAsync(provider, employeeId, cancellationToken);
        Assert.Equal(1, stillSuspended.LockoutLevel);
        Assert.Equal(0, stillSuspended.FailedLoginCount);

        await using (var scope = provider.CreateAsyncScope())
        {
            var restored = await scope.ServiceProvider.GetRequiredService<IRestoreCredential>()
                .ExecuteAsync(new RestoreCredentialCommand(employeeId), cancellationToken);
            Assert.True(restored.Succeeded);
        }

        var restoredCredential = await LoadCredentialAsync(provider, employeeId, cancellationToken);
        Assert.Null(restoredCredential.SuspendedAt);
        Assert.Equal(0, restoredCredential.LockoutLevel);
        Assert.Null(restoredCredential.LockoutUntil);
        Assert.Equal(0, restoredCredential.FailedLoginCount);
        Assert.Equal(3, restoredCredential.AuthenticationVersion);
        Assert.True((await VerifyAsync(provider, "separate@a-square.org", Password, cancellationToken)).Succeeded);
    }

    [Fact]
    public async Task An_administrator_who_suspends_and_restores_is_the_audit_actor_and_the_employee_the_resource()
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var administratorId = await SeedAsync(provider, "administrator@a-square.org", EmploymentStatus.Active, cancellationToken);
        var employeeId = await SeedAsync(provider, "acted-on@a-square.org", EmploymentStatus.Active, cancellationToken);
        var selfServiceId = await SeedAsync(provider, "no-actor@a-square.org", EmploymentStatus.Active, cancellationToken);

        await using (var scope = provider.CreateAsyncScope())
        {
            var suspend = scope.ServiceProvider.GetRequiredService<ISuspendCredential>();
            var restore = scope.ServiceProvider.GetRequiredService<IRestoreCredential>();
            Assert.True((await suspend.ExecuteAsync(new SuspendCredentialCommand(employeeId, administratorId), cancellationToken)).Succeeded);
            Assert.True((await restore.ExecuteAsync(new RestoreCredentialCommand(employeeId, administratorId), cancellationToken)).Succeeded);
            Assert.True((await suspend.ExecuteAsync(new SuspendCredentialCommand(selfServiceId), cancellationToken)).Succeeded);
        }

        await using var verify = provider.CreateAsyncScope();
        var audits = await verify.ServiceProvider.GetRequiredService<InternalSystemDbContext>().SharedAuditEvents
            .Where(audit => audit.ModuleCode == IdentityAuditCodes.ModuleCode
                && (audit.ResourceId == employeeId || audit.ResourceId == selfServiceId))
            .ToListAsync(cancellationToken);

        foreach (var code in new[] { IdentityAuditCodes.CredentialSuspended, IdentityAuditCodes.CredentialRestored })
        {
            var audit = Assert.Single(audits, candidate => candidate.ActionCode == code && candidate.ResourceId == employeeId);
            Assert.Equal(administratorId, audit.ActorEmployeeId);
            Assert.Equal(IdentityAuditCodes.ResourceType, audit.ResourceType);
            Assert.Equal(SharedAuditOutcomes.Succeeded, audit.Outcome);
        }

        // With no acting employee the record is unchanged: the employee is both actor and subject.
        var withoutActor = Assert.Single(audits, candidate => candidate.ResourceId == selfServiceId);
        Assert.Equal(IdentityAuditCodes.CredentialSuspended, withoutActor.ActionCode);
        Assert.Equal(selfServiceId, withoutActor.ActorEmployeeId);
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
    [InlineData(IdentityAuditCodes.CredentialSuspended, true, true)]
    [InlineData(IdentityAuditCodes.CredentialRestored, true, true)]
    [InlineData(IdentityAuditCodes.CredentialSuspended, false, true)]
    [InlineData(IdentityAuditCodes.PasswordChanged, true, false)]
    [InlineData(IdentityAuditCodes.MfaDisabled, true, false)]
    [InlineData(IdentityAuditCodes.SignInFailed, true, false)]
    public async Task The_audit_resource_differs_from_the_actor_only_for_administrative_credential_actions(
        string action,
        bool resourceIsAnotherEmployee,
        bool accepted)
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var actorId = await SeedAsync(provider, $"actor-{Guid.NewGuid():N}@a-square.org", EmploymentStatus.Active, cancellationToken);
        var otherId = await SeedAsync(provider, $"other-{Guid.NewGuid():N}@a-square.org", EmploymentStatus.Active, cancellationToken);
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<ISharedAuditEventWriter>();
        Task Append() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorId,
                IdentityAuditCodes.ModuleCode,
                action,
                IdentityAuditCodes.ResourceType,
                resourceIsAnotherEmployee ? otherId : actorId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                null,
                null,
                DateTimeOffset.UtcNow),
            cancellationToken);

        if (accepted)
        {
            await Append();
            return;
        }

        var exception = await Assert.ThrowsAsync<ArgumentException>(Append);
        Assert.Contains("resource is the employee who is also its actor", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(IdentityAuditCodes.CredentialSuspended)]
    [InlineData(IdentityAuditCodes.CredentialRestored)]
    public async Task An_administrative_credential_action_must_name_the_employee_it_acted_on(string action)
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var actorId = await SeedAsync(provider, $"actor-{Guid.NewGuid():N}@a-square.org", EmploymentStatus.Active, TestContext.Current.CancellationToken);
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<ISharedAuditEventWriter>();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorId,
                IdentityAuditCodes.ModuleCode,
                action,
                IdentityAuditCodes.ResourceType,
                null,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                null,
                null,
                DateTimeOffset.UtcNow),
            TestContext.Current.CancellationToken));

        Assert.Contains("must name the employee it acted on", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(IdentityAuditCodes.CredentialSuspended, SharedAuditOutcomes.Denied, "not_authorized", null)]
    [InlineData(IdentityAuditCodes.CredentialRestored, SharedAuditOutcomes.Denied, "self_action", null)]
    [InlineData(IdentityAuditCodes.CredentialSuspended, SharedAuditOutcomes.Denied, "protected_role", null)]
    [InlineData(IdentityAuditCodes.CredentialSuspended, SharedAuditOutcomes.Denied, "some free text", "'denial_reason' is not allowed")]
    [InlineData(IdentityAuditCodes.CredentialSuspended, SharedAuditOutcomes.Succeeded, "not_authorized", "'denial_reason' is not allowed")]
    [InlineData(IdentityAuditCodes.PasswordChanged, SharedAuditOutcomes.Denied, "not_authorized", "recorded as Denied")]
    public async Task A_refusal_is_accepted_only_for_administrative_credential_actions_and_only_with_a_fixed_reason(
        string action,
        string outcome,
        string reason,
        string? expectedError)
    {
        await using var provider = CreateServices(new MutableTimeProvider(DateTimeOffset.UtcNow)).BuildServiceProvider();
        var cancellationToken = TestContext.Current.CancellationToken;
        var actorId = await SeedAsync(provider, $"refuser-{Guid.NewGuid():N}@a-square.org", EmploymentStatus.Active, cancellationToken);
        var targetId = await SeedAsync(provider, $"refused-{Guid.NewGuid():N}@a-square.org", EmploymentStatus.Active, cancellationToken);
        await using var scope = provider.CreateAsyncScope();
        var writer = scope.ServiceProvider.GetRequiredService<ISharedAuditEventWriter>();
        using var snapshot = JsonDocument.Parse($"{{\"{IdentityAuditCodes.DenialReasonKey}\": \"{reason}\"}}");
        Task Append() => writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorId,
                IdentityAuditCodes.ModuleCode,
                action,
                IdentityAuditCodes.ResourceType,
                action == IdentityAuditCodes.PasswordChanged ? actorId : targetId,
                outcome,
                BeforeSnapshot: null,
                snapshot,
                IdentityAuditCodes.SnapshotSchemaVersion,
                DateTimeOffset.UtcNow),
            cancellationToken);

        if (expectedError is null)
        {
            await Append();
            return;
        }

        var exception = await Assert.ThrowsAsync<ArgumentException>(Append);
        Assert.Contains(expectedError, exception.Message, StringComparison.Ordinal);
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

    private static async Task<EmployeeCredential> LoadCredentialAsync(
        ServiceProvider provider,
        Guid employeeId,
        CancellationToken cancellationToken)
    {
        await using var scope = provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>()
            .Set<EmployeeCredential>()
            .AsNoTracking()
            .SingleAsync(credential => credential.EmployeeId == employeeId, cancellationToken);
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
            Username = $"test-{employeeId:N}",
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
