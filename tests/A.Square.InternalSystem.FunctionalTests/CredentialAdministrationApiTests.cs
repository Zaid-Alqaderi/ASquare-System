using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using A.Square.InternalSystem.Identity.Application;
using A.Square.InternalSystem.Identity.Application.Ports;
using A.Square.InternalSystem.Identity.Domain.Credentials;
using A.Square.InternalSystem.Identity.Domain.Sessions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.FunctionalTests;

/// <summary>
/// The administrator route that suspends or restores an employee's credential: who may call it, on whom, and what it
/// changes. Callers authenticate with a real <c>identity_access</c> token so the request resolves to a trusted employee
/// exactly as it does in production (D-035).
/// </summary>
[Collection(HostCollection.Name)]
public sealed class CredentialAdministrationApiTests(InternalSystemWebApplicationFactory factory)
{
    private const string CeoKind = "CEO";
    private const string AdministrationKind = "Administration";
    private const string HeadKind = "HeadOfDepartment";
    private const string EmployeeKind = "Employee";
    private const string Suspend = "suspend";
    private const string Restore = "restore";

    // Actor kind, target kind, expected status. The CEO acts on anyone but themselves. Administration acts on anyone but
    // itself, except that only the CEO may SUSPEND the CEO or another Administration holder; Administration may still
    // RESTORE them, so a locked-out CEO can always be recovered. Heads and Employees have no authority, even over their
    // own department.
    public static TheoryData<string, string, HttpStatusCode> SuspendRules => new()
    {
        { CeoKind, EmployeeKind, HttpStatusCode.NoContent },
        { CeoKind, HeadKind, HttpStatusCode.NoContent },
        { CeoKind, AdministrationKind, HttpStatusCode.NoContent },
        { AdministrationKind, EmployeeKind, HttpStatusCode.NoContent },
        { AdministrationKind, HeadKind, HttpStatusCode.NoContent },
        { AdministrationKind, CeoKind, HttpStatusCode.Forbidden },
        { AdministrationKind, AdministrationKind, HttpStatusCode.Forbidden },
        { HeadKind, EmployeeKind, HttpStatusCode.Forbidden },
        { HeadKind, CeoKind, HttpStatusCode.Forbidden },
        { EmployeeKind, EmployeeKind, HttpStatusCode.Forbidden },
        { EmployeeKind, AdministrationKind, HttpStatusCode.Forbidden },
    };

    public static TheoryData<string, string, HttpStatusCode> RestoreRules => new()
    {
        { CeoKind, EmployeeKind, HttpStatusCode.NoContent },
        { CeoKind, HeadKind, HttpStatusCode.NoContent },
        { CeoKind, AdministrationKind, HttpStatusCode.NoContent },
        { AdministrationKind, EmployeeKind, HttpStatusCode.NoContent },
        { AdministrationKind, HeadKind, HttpStatusCode.NoContent },
        { AdministrationKind, CeoKind, HttpStatusCode.NoContent },
        { AdministrationKind, AdministrationKind, HttpStatusCode.NoContent },
        { HeadKind, EmployeeKind, HttpStatusCode.Forbidden },
        { HeadKind, CeoKind, HttpStatusCode.Forbidden },
        { EmployeeKind, EmployeeKind, HttpStatusCode.Forbidden },
        { EmployeeKind, AdministrationKind, HttpStatusCode.Forbidden },
    };

    [Theory]
    [InlineData(Suspend)]
    [InlineData(Restore)]
    public async Task Anonymous_callers_are_401(string action)
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsync(
            $"/api/v1/credentials/{Guid.NewGuid()}/{action}",
            content: null,
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(SuspendRules))]
    public Task Suspend_follows_the_role_rules(string actorKind, string targetKind, HttpStatusCode expected) =>
        AssertRoleRuleAsync(Suspend, actorKind, targetKind, expected);

    [Theory]
    [MemberData(nameof(RestoreRules))]
    public Task Restore_follows_the_role_rules(string actorKind, string targetKind, HttpStatusCode expected) =>
        AssertRoleRuleAsync(Restore, actorKind, targetKind, expected);

    [Theory]
    [InlineData(CeoKind, Suspend)]
    [InlineData(CeoKind, Restore)]
    [InlineData(AdministrationKind, Suspend)]
    [InlineData(AdministrationKind, Restore)]
    public async Task Nobody_can_suspend_or_restore_their_own_credential(string kind, string action)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var actor = await SeedAsync(kind, "Acting on themselves", credentialSuspended: action == Restore);
        using var client = Client(actor);

        using var response = await client.PostAsync(
            $"/api/v1/credentials/{actor.EmployeeId}/{action}",
            content: null,
            cancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal(IdentityErrorCodes.Forbidden, problem.GetProperty("title").GetString());
        var credential = await LoadCredentialAsync(actor.EmployeeId);
        Assert.Equal(action == Restore, credential.IsSuspended);
        Assert.Equal(1, credential.AuthenticationVersion);
        AssertDenied(
            await LoadCredentialAuditsAsync(actor.EmployeeId),
            action,
            actor.EmployeeId,
            actor.EmployeeId,
            IdentityAuditCodes.DenialSelfAction);
    }

    [Fact]
    public async Task Administration_can_restore_a_permanently_locked_out_CEO()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await SeedAsync(AdministrationKind, "Recovering administrator");
        var ceo = await SeedAsync(
            CeoKind,
            "Locked-out CEO",
            configureCredential: seeded =>
            {
                seeded.LockoutLevel = EmployeeCredential.PermanentLockoutLevel;
                seeded.FailedLoginCount = 2;
            });
        using var client = Client(administrator);

        using var response = await client.PostAsync(
            $"/api/v1/credentials/{ceo.EmployeeId}/{Restore}",
            content: null,
            cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var credential = await LoadCredentialAsync(ceo.EmployeeId);
        Assert.False(credential.IsLocked);
        Assert.Equal(0, credential.LockoutLevel);
        Assert.Null(credential.LockoutUntil);
        Assert.Equal(0, credential.FailedLoginCount);
        var audit = Assert.Single(await LoadCredentialAuditsAsync(ceo.EmployeeId));
        Assert.Equal(IdentityAuditCodes.CredentialRestored, audit.ActionCode);
        Assert.Equal(SharedAuditOutcomes.Succeeded, audit.Outcome);
        Assert.Equal(administrator.EmployeeId, audit.ActorEmployeeId);
    }

    [Fact]
    public async Task A_suspend_ends_the_employees_sessions_bumps_the_version_and_audits_the_administrator()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await SeedAsync(AdministrationKind, "Suspending administrator");
        var target = await SeedAsync(EmployeeKind, "Suspended employee");
        var sessionId = await AddSessionAsync(target.EmployeeId);
        using var client = Client(administrator);

        using var response = await client.PostAsync(
            $"/api/v1/credentials/{target.EmployeeId}/{Suspend}",
            content: null,
            cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var credential = await LoadCredentialAsync(target.EmployeeId);
        Assert.NotNull(credential.SuspendedAt);
        Assert.Equal(2, credential.AuthenticationVersion);
        Assert.NotNull(await LoadSessionRevokedAtAsync(sessionId));
        Assert.Equal(EmploymentStatus.Active, await LoadEmploymentStatusAsync(target.EmployeeId));
        var audit = Assert.Single(await LoadCredentialAuditsAsync(target.EmployeeId));
        Assert.Equal(IdentityAuditCodes.CredentialSuspended, audit.ActionCode);
        Assert.Equal(administrator.EmployeeId, audit.ActorEmployeeId);
        Assert.Equal(target.EmployeeId, audit.ResourceId);
        Assert.Equal(SharedAuditOutcomes.Succeeded, audit.Outcome);

        // Suspending twice is a no-op that still succeeds and does not audit again.
        using var again = await client.PostAsync(
            $"/api/v1/credentials/{target.EmployeeId}/{Suspend}",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
        Assert.Equal(2, (await LoadCredentialAsync(target.EmployeeId)).AuthenticationVersion);
        Assert.Single(await LoadCredentialAuditsAsync(target.EmployeeId));
    }

    [Fact]
    public async Task A_restore_lifts_the_suspension_and_every_lockout_column_and_a_second_restore_is_a_400()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedAsync(CeoKind, "Restoring CEO");
        var target = await SeedAsync(
            EmployeeKind,
            "Suspended and locked out employee",
            configureCredential: seeded =>
            {
                seeded.SuspendedAt = DateTimeOffset.UtcNow;
                seeded.FailedLoginCount = 3;
                seeded.LockoutLevel = 2;
                seeded.LockoutUntil = DateTimeOffset.UtcNow.AddHours(1);
            });
        using var client = Client(ceo);

        using var first = await client.PostAsync(
            $"/api/v1/credentials/{target.EmployeeId}/{Restore}",
            content: null,
            cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        var credential = await LoadCredentialAsync(target.EmployeeId);
        Assert.Null(credential.SuspendedAt);
        Assert.Equal(0, credential.FailedLoginCount);
        Assert.Equal(0, credential.LockoutLevel);
        Assert.Null(credential.LockoutUntil);
        Assert.Equal(2, credential.AuthenticationVersion);
        var audit = Assert.Single(await LoadCredentialAuditsAsync(target.EmployeeId));
        Assert.Equal(IdentityAuditCodes.CredentialRestored, audit.ActionCode);
        Assert.Equal(ceo.EmployeeId, audit.ActorEmployeeId);
        Assert.Equal(target.EmployeeId, audit.ResourceId);

        using var second = await client.PostAsync(
            $"/api/v1/credentials/{target.EmployeeId}/{Restore}",
            content: null,
            cancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        var problem = await second.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal(IdentityErrorCodes.InvalidRequest, problem.GetProperty("title").GetString());
        Assert.Single(await LoadCredentialAuditsAsync(target.EmployeeId));
    }

    [Fact]
    public async Task Unknown_and_credentialless_targets_are_404()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceo = await SeedAsync(CeoKind, "CEO probing targets");
        var withoutCredential = await SeedAsync(EmployeeKind, "Not activated yet", withCredential: false);
        using var client = Client(ceo);

        foreach (var targetId in new[] { Guid.NewGuid(), withoutCredential.EmployeeId })
        {
            foreach (var action in new[] { Suspend, Restore })
            {
                using var response = await client.PostAsync(
                    $"/api/v1/credentials/{targetId}/{action}",
                    content: null,
                    cancellationToken);

                Assert.True(
                    response.StatusCode == HttpStatusCode.NotFound,
                    $"{action} {targetId} answered {(int)response.StatusCode}");
            }
        }
    }

    [Fact]
    public async Task A_former_administration_holder_is_not_protected()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var administrator = await SeedAsync(AdministrationKind, "Acting administrator");
        var former = await SeedAsync(AdministrationKind, "Former administrator", roleEnded: true);
        using var client = Client(administrator);

        using var response = await client.PostAsync(
            $"/api/v1/credentials/{former.EmployeeId}/{Suspend}",
            content: null,
            cancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True((await LoadCredentialAsync(former.EmployeeId)).IsSuspended);
    }

    [Fact]
    public async Task A_deactivated_employee_with_a_valid_token_is_403_even_while_the_role_assignment_remains()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var deactivated = await SeedAsync(
            AdministrationKind,
            "Deactivated administrator",
            status: EmploymentStatus.Deactivated);
        var target = await SeedAsync(EmployeeKind, "Untouched employee");
        using var client = Client(deactivated);

        using var response = await client.PostAsync(
            $"/api/v1/credentials/{target.EmployeeId}/{Suspend}",
            content: null,
            cancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False((await LoadCredentialAsync(target.EmployeeId)).IsSuspended);
        Assert.Empty(await LoadCredentialAuditsAsync(target.EmployeeId));
    }

    private async Task AssertRoleRuleAsync(string action, string actorKind, string targetKind, HttpStatusCode expected)
    {
        var restore = action == Restore;
        var actor = await SeedAsync(actorKind, $"{actorKind} actor");
        var target = await SeedAsync(targetKind, $"{targetKind} target", credentialSuspended: restore);
        using var client = Client(actor);

        using var response = await client.PostAsync(
            $"/api/v1/credentials/{target.EmployeeId}/{action}",
            content: null,
            TestContext.Current.CancellationToken);

        Assert.True(
            response.StatusCode == expected,
            $"{actorKind} {action} {targetKind} answered {(int)response.StatusCode}, expected {(int)expected}");
        var credential = await LoadCredentialAsync(target.EmployeeId);
        var audits = await LoadCredentialAuditsAsync(target.EmployeeId);
        if (expected == HttpStatusCode.NoContent)
        {
            Assert.Equal(!restore, credential.IsSuspended);
            var audit = Assert.Single(audits);
            Assert.Equal(
                restore ? IdentityAuditCodes.CredentialRestored : IdentityAuditCodes.CredentialSuspended,
                audit.ActionCode);
            Assert.Equal(actor.EmployeeId, audit.ActorEmployeeId);
            Assert.Equal(SharedAuditOutcomes.Succeeded, audit.Outcome);
        }
        else
        {
            // A refusal changes nothing: a suspend target is still active, a restore target is still suspended. It is
            // audited, though: exactly one Denied row naming the actor, the target and why.
            Assert.Equal(restore, credential.IsSuspended);
            Assert.Equal(1, credential.AuthenticationVersion);
            AssertDenied(
                audits,
                action,
                actor.EmployeeId,
                target.EmployeeId,
                actorKind is HeadKind or EmployeeKind
                    ? IdentityAuditCodes.DenialNotAuthorized
                    : IdentityAuditCodes.DenialProtectedRole);
        }
    }

    private static void AssertDenied(
        IReadOnlyList<SharedAuditEvent> audits,
        string action,
        Guid actorId,
        Guid targetId,
        string reason)
    {
        var audit = Assert.Single(audits);
        Assert.Equal(
            action == Restore ? IdentityAuditCodes.CredentialRestored : IdentityAuditCodes.CredentialSuspended,
            audit.ActionCode);
        Assert.Equal(SharedAuditOutcomes.Denied, audit.Outcome);
        Assert.Equal(actorId, audit.ActorEmployeeId);
        Assert.Equal(targetId, audit.ResourceId);
        Assert.Equal(IdentityAuditCodes.ResourceType, audit.ResourceType);
        using var snapshot = JsonDocument.Parse(audit.AfterSnapshot!);
        Assert.Equal(reason, snapshot.RootElement.GetProperty(IdentityAuditCodes.DenialReasonKey).GetString());
    }

    private HttpClient Client(SeededEmployee employee)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", employee.AccessToken);
        return client;
    }

    private async Task<SeededEmployee> SeedAsync(
        string kind,
        string displayName,
        bool withCredential = true,
        bool credentialSuspended = false,
        bool roleEnded = false,
        EmploymentStatus status = EmploymentStatus.Active,
        Action<EmployeeCredential>? configureCredential = null)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await factory.EnsureSchemaMigratedAsync(cancellationToken);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var issuer = scope.ServiceProvider.GetRequiredService<IHumanAccessTokenIssuer>();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..16],
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = status,
            HiredAt = now,
            ActivatedAt = status == EmploymentStatus.Active ? now : null,
            DeactivatedAt = status == EmploymentStatus.Deactivated ? now : null,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        database.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            IdentityProvider = HumanAccess.TemporaryProvider,
            TenantId = null,
            SubjectId = employee.Id.ToString("D"),
            LinkedAt = now,
        });

        if (withCredential)
        {
            var credential = new EmployeeCredential
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                PasswordHash = "test-password-hash",
                AuthenticationVersion = 1,
                SuspendedAt = credentialSuspended ? now : null,
                CreatedAt = now,
                UpdatedAt = now,
            };
            configureCredential?.Invoke(credential);
            database.Set<EmployeeCredential>().Add(credential);
        }

        var isHead = kind == HeadKind;
        if (isHead || kind == EmployeeKind)
        {
            database.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                DepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        var roleId = kind switch
        {
            CeoKind => FoundationReferenceData.Roles.CeoId,
            AdministrationKind => FoundationReferenceData.Roles.AdministrationId,
            HeadKind => FoundationReferenceData.Roles.HeadOfDepartmentId,
            _ => FoundationReferenceData.Roles.EmployeeId,
        };
        Guid? scopeDepartmentId = isHead ? FoundationReferenceData.Departments.ItSolutionsId : null;
        if (!roleEnded && (kind == CeoKind || isHead))
        {
            // One active CEO, and one active Head per department: hand the seat over the way the tests elsewhere do.
            var seatHolders = await database.EmployeeRoleAssignments
                .Where(item => item.RoleId == roleId && item.ScopeDepartmentId == scopeDepartmentId && item.EndedAt == null)
                .ToListAsync(cancellationToken);
            seatHolders.ForEach(item => item.EndedAt = item.StartedAt > now ? item.StartedAt : now);
        }

        database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = employee.Id,
            RoleId = roleId,
            ScopeDepartmentId = scopeDepartmentId,
            StartedAt = roleEnded ? now.AddDays(-2) : now,
            EndedAt = roleEnded ? now.AddDays(-1) : null,
            AssignedByEmployeeId = employee.Id,
            CreatedAt = now,
        });

        await database.SaveChangesAsync(cancellationToken);
        return new SeededEmployee(employee.Id, issuer.Issue(employee.Id, now));
    }

    private async Task<Guid> AddSessionAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>();
        var now = DateTimeOffset.UtcNow;
        var session = new EmployeeSession
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            BoundAuthenticationVersion = 1,
            RefreshHash = "refresh-hash-" + Guid.NewGuid().ToString("N"),
            CreatedAt = now,
            FamilyStartedAt = now,
            ExpiresAt = now.AddDays(1),
            LastActivityAt = now,
        };
        database.Set<EmployeeSession>().Add(session);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return session.Id;
    }

    private async Task<EmployeeCredential> LoadCredentialAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>()
            .Set<EmployeeCredential>()
            .AsNoTracking()
            .SingleAsync(credential => credential.EmployeeId == employeeId, TestContext.Current.CancellationToken);
    }

    private async Task<DateTimeOffset?> LoadSessionRevokedAtAsync(Guid sessionId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>()
            .Set<EmployeeSession>()
            .AsNoTracking()
            .Where(session => session.Id == sessionId)
            .Select(session => session.RevokedAt)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<EmploymentStatus> LoadEmploymentStatusAsync(Guid employeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>()
            .Employees
            .AsNoTracking()
            .Where(employee => employee.Id == employeeId)
            .Select(employee => employee.EmploymentStatus)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private async Task<IReadOnlyList<SharedAuditEvent>> LoadCredentialAuditsAsync(Guid targetEmployeeId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        string[] actions = [IdentityAuditCodes.CredentialSuspended, IdentityAuditCodes.CredentialRestored];
        return await scope.ServiceProvider.GetRequiredService<InternalSystemDbContext>()
            .SharedAuditEvents
            .AsNoTracking()
            .Where(audit => audit.ModuleCode == IdentityAuditCodes.ModuleCode
                && audit.ResourceId == targetEmployeeId
                && actions.Contains(audit.ActionCode))
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    private sealed record SeededEmployee(Guid EmployeeId, string AccessToken);
}
