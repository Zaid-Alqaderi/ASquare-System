using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Organization.Infrastructure.Committees;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>D-042: committee permission grants, effective-permission loading, history and database guards.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class CommitteePermissionPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Permission_catalog_is_seeded_from_the_code_catalog()
    {
        await using var database = _testDatabase.CreateDbContext();
        var seeded = await database.Permissions
            .Select(permission => permission.Code)
            .OrderBy(code => code)
            .ToListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(
            PermissionCodes.All.Select(definition => definition.Code).Order(StringComparer.Ordinal),
            seeded);
        Assert.True(await database.OrganizationalGroups
            .Where(group => group.Id == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId)
            .Select(group => group.IsSystem)
            .SingleAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Effective_permissions_union_committee_and_member_grants_and_changes_keep_history()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceoId = await SeedEmployeeAsync("Committee Proof CEO");
        var memberId = await SeedEmployeeAsync("Committee Proof Member");
        var ceo = CeoContext(ceoId);

        CommitteeDetailDto committee;
        await using (var database = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<CommitteeMutationResult.Created>(await Commands(database).CreateAsync(
                ceo,
                new CommitteeCreateCommand(
                    "PROOF_COMMITTEE",
                    "Proof Committee",
                    null,
                    [PermissionCodes.Cms.Edit, PermissionCodes.Vendors.View]),
                Guid.NewGuid(),
                cancellationToken));
            committee = created.Committee;
        }

        var membershipId = await SeedMembershipAsync(committee.Id, memberId, ceoId);
        await using (var database = _testDatabase.CreateDbContext())
        {
            committee = Assert.IsType<CommitteeMutationResult.Success>(await Commands(database).SetMemberPermissionsAsync(
                ceo,
                committee.Id,
                membershipId,
                new CommitteePermissionsCommand(committee.RowVersion, [PermissionCodes.Cms.Publish]),
                Guid.NewGuid(),
                cancellationToken)).Committee;
        }

        Assert.Equal(
            [PermissionCodes.Cms.Edit, PermissionCodes.Cms.Publish, PermissionCodes.Vendors.View],
            await LoadPermissionsAsync(memberId));

        await using (var database = _testDatabase.CreateDbContext())
        {
            committee = Assert.IsType<CommitteeMutationResult.Success>(await Commands(database).SetPermissionsAsync(
                ceo,
                committee.Id,
                new CommitteePermissionsCommand(committee.RowVersion, [PermissionCodes.Vendors.View]),
                Guid.NewGuid(),
                cancellationToken)).Committee;
        }

        Assert.Equal(
            [PermissionCodes.Cms.Publish, PermissionCodes.Vendors.View],
            await LoadPermissionsAsync(memberId));

        await using (var database = _testDatabase.CreateDbContext())
        {
            var grants = await database.OrganizationalGroupPermissionGrants
                .Where(grant => grant.OrganizationalGroupId == committee.Id)
                .ToListAsync(cancellationToken);
            Assert.Equal(2, grants.Count);
            var revoked = Assert.Single(grants, grant => grant.RevokedAt is not null);
            Assert.Equal(PermissionCodes.Cms.Edit, revoked.PermissionCode);
            Assert.Equal(ceoId, revoked.RevokedByEmployeeId);

            Assert.True(await database.SharedAuditEvents.AnyAsync(
                audit => audit.ModuleCode == OrganizationAuditCodes.ModuleCode
                         && audit.ActionCode == OrganizationAuditCodes.CommitteePermissionsChanged
                         && audit.ResourceId == committee.Id,
                cancellationToken));
        }

        await using (var database = _testDatabase.CreateDbContext())
        {
            Assert.IsType<CommitteeMutationResult.Success>(await Commands(database).SetActiveAsync(
                ceo,
                committee.Id,
                committee.RowVersion,
                isActive: false,
                Guid.NewGuid(),
                cancellationToken));
        }

        Assert.Empty(await LoadPermissionsAsync(memberId));
    }

    [Fact]
    public async Task Stale_row_version_conflicts_system_committee_is_guarded_and_non_ceo_is_denied()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceoId = await SeedEmployeeAsync("Committee Guard CEO");
        var ceo = CeoContext(ceoId);

        await using (var database = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<CommitteeMutationResult.Created>(await Commands(database).CreateAsync(
                ceo,
                new CommitteeCreateCommand("GUARD_COMMITTEE", "Guard", null, []),
                Guid.NewGuid(),
                cancellationToken));

            Assert.IsType<CommitteeMutationResult.Conflict>(await Commands(database).UpdateAsync(
                ceo,
                created.Committee.Id,
                new CommitteeUpdateCommand(Guid.NewGuid(), "Renamed", null),
                Guid.NewGuid(),
                cancellationToken));
        }

        await using (var database = _testDatabase.CreateDbContext())
        {
            Assert.IsType<CommitteeMutationResult.Conflict>(await Commands(database).CreateAsync(
                ceo,
                new CommitteeCreateCommand("GUARD_COMMITTEE", "Duplicate", null, []),
                Guid.NewGuid(),
                cancellationToken));
        }

        await using (var database = _testDatabase.CreateDbContext())
        {
            var systemRowVersion = await database.OrganizationalGroups
                .Where(group => group.Id == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId)
                .Select(group => group.RowVersion)
                .SingleAsync(cancellationToken);
            Assert.IsType<CommitteeMutationResult.Invalid>(await Commands(database).SetActiveAsync(
                ceo,
                FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                systemRowVersion,
                isActive: false,
                Guid.NewGuid(),
                cancellationToken));
        }

        var employee = new CurrentEmployeeAuthorizationContext(
            ceoId,
            "Active",
            null,
            [new ActiveRoleGrant(RoleCodes.Employee, null)],
            []);
        await using (var database = _testDatabase.CreateDbContext())
        {
            Assert.IsType<CommitteeMutationResult.Denied>(await Commands(database).CreateAsync(
                employee,
                new CommitteeCreateCommand("DENIED_COMMITTEE", "Denied", null, []),
                Guid.NewGuid(),
                cancellationToken));
        }
    }

    [Fact]
    public async Task Database_rejects_duplicate_active_grants_bad_revocations_unknown_codes_and_catalog_deletes()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var actorId = await SeedEmployeeAsync("Committee Constraint Actor");
        var groupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId;
        await using var database = _testDatabase.CreateDbContext();
        var connection = (NpgsqlConnection)database.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);

        string Insert(string code, string revokedAt = "NULL", string revokedBy = "NULL") =>
            $"""
            INSERT INTO internal.organizational_group_permission_grants
                (id, organizational_group_id, permission_code, granted_at, granted_by_employee_id, revoked_at, revoked_by_employee_id)
            VALUES ('{Guid.NewGuid()}', '{groupId}', '{code}', now(), '{actorId}', {revokedAt}, {revokedBy})
            """;

        await ExecuteAsync(connection, Insert(PermissionCodes.Files.ManageAll));
        await AssertViolationAsync(
            connection,
            Insert(PermissionCodes.Files.ManageAll),
            "ux_organizational_group_permission_grants_active");
        await ExecuteAsync(
            connection,
            Insert(PermissionCodes.Files.ManageAll, "now() + interval '1 second'", $"'{actorId}'"));
        await AssertViolationAsync(
            connection,
            Insert(PermissionCodes.Profiles.EditAny, "now()", "NULL"),
            "ck_organizational_group_permission_grants_revocation");
        await AssertViolationAsync(
            connection,
            Insert("Not.A.Permission"),
            "fk_organizational_group_permission_grants_permission");
        await AssertViolationAsync(
            connection,
            $"DELETE FROM internal.permissions WHERE code = '{PermissionCodes.Files.ManageAll}'",
            "fk_organizational_group_permission_grants_permission");
    }

    [Fact]
    public async Task Employee_breakdown_reports_sources_and_skips_ended_memberships()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var ceoId = await SeedEmployeeAsync("Breakdown Proof CEO");
        var memberId = await SeedEmployeeAsync("Breakdown Proof Member");
        var ceo = CeoContext(ceoId);

        CommitteeDetailDto active;
        CommitteeDetailDto former;
        await using (var database = _testDatabase.CreateDbContext())
        {
            active = Assert.IsType<CommitteeMutationResult.Created>(await Commands(database).CreateAsync(
                ceo,
                new CommitteeCreateCommand("BREAKDOWN_ACTIVE", "Breakdown Active", null, [PermissionCodes.Vendors.View]),
                Guid.NewGuid(),
                cancellationToken)).Committee;
            former = Assert.IsType<CommitteeMutationResult.Created>(await Commands(database).CreateAsync(
                ceo,
                new CommitteeCreateCommand("BREAKDOWN_FORMER", "Breakdown Former", null, [PermissionCodes.Tasks.ViewAll]),
                Guid.NewGuid(),
                cancellationToken)).Committee;
        }

        var activeMembershipId = await SeedMembershipAsync(active.Id, memberId, ceoId);
        var formerMembershipId = await SeedMembershipAsync(former.Id, memberId, ceoId);
        await using (var database = _testDatabase.CreateDbContext())
        {
            Assert.IsType<CommitteeMutationResult.Success>(await Commands(database).SetMemberPermissionsAsync(
                ceo,
                active.Id,
                activeMembershipId,
                new CommitteePermissionsCommand(active.RowVersion, [PermissionCodes.Cms.Edit]),
                Guid.NewGuid(),
                cancellationToken));
            var ended = await database.OrganizationalGroupMemberships
                .SingleAsync(membership => membership.Id == formerMembershipId, cancellationToken);
            ended.EndedAt = DateTimeOffset.UtcNow.AddSeconds(1);
            await database.SaveChangesAsync(cancellationToken);
        }

        await using (var database = _testDatabase.CreateDbContext())
        {
            var queries = new OrganizationalGroupQueryService(database);
            Assert.Null(await queries.GetEmployeePermissionsAsync(Guid.NewGuid(), cancellationToken));

            var breakdown = await queries.GetEmployeePermissionsAsync(memberId, cancellationToken);
            Assert.NotNull(breakdown);
            Assert.Equal([PermissionCodes.Cms.Edit, PermissionCodes.Vendors.View], breakdown.EffectivePermissionCodes);
            var committee = Assert.Single(breakdown.Committees);
            Assert.Equal(active.Id, committee.CommitteeId);
            Assert.Equal(activeMembershipId, committee.MembershipId);
            Assert.Equal([PermissionCodes.Vendors.View], committee.CommitteePermissionCodes);
            Assert.Equal([PermissionCodes.Cms.Edit], committee.MemberPermissionCodes);
        }

        Assert.Equal([PermissionCodes.Cms.Edit, PermissionCodes.Vendors.View], await LoadPermissionsAsync(memberId));
    }

    private static OrganizationalGroupCommandService Commands(InternalSystemDbContext database) =>
        new(database, new SharedAuditEventWriter(database), TimeProvider.System);

    private async Task<IReadOnlyList<string>> LoadPermissionsAsync(Guid employeeId)
    {
        await using var database = _testDatabase.CreateDbContext();
        var context = await EmployeeAuthorizationContextLoader.LoadActiveAsync(
            database,
            employeeId,
            TestContext.Current.CancellationToken);
        Assert.NotNull(context);
        return context.Permissions.ToArray();
    }

    private async Task<Guid> SeedEmployeeAsync(string displayName)
    {
        await using var database = _testDatabase.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee.Id;
    }

    private async Task<Guid> SeedMembershipAsync(Guid groupId, Guid employeeId, Guid assignedBy)
    {
        await using var database = _testDatabase.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var membership = new OrganizationalGroupMembership
        {
            Id = Guid.NewGuid(),
            OrganizationalGroupId = groupId,
            EmployeeId = employeeId,
            StartedAt = now,
            AssignedByEmployeeId = assignedBy,
            CreatedAt = now,
        };
        database.OrganizationalGroupMemberships.Add(membership);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return membership.Id;
    }

    private static CurrentEmployeeAuthorizationContext CeoContext(Guid employeeId) =>
        new(employeeId, "Active", null, [new ActiveRoleGrant(RoleCodes.CEO, null)], []);

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task AssertViolationAsync(NpgsqlConnection connection, string sql, string constraintName)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var exception = await Assert.ThrowsAsync<PostgresException>(
            async () => await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        Assert.Equal(constraintName, exception.ConstraintName);
    }
}
