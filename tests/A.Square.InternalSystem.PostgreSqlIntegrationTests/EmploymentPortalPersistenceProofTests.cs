using System.Collections.Immutable;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Domain;
using A.Square.InternalSystem.Organization.Application;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class EmploymentPortalPersistenceProofTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string EightMigrationId = "20260920151313_AddFilesRepository";
    private const string NineMigrationId = "20260921153136_ExpandEmploymentPortalOperations";

    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Migration_expands_employment_change_set_operation_type_to_twelve_values()
    {
        await using var database = _testDatabase.CreateDbContext();
        var migrations = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        Assert.Contains(migrations, id => id.Contains("ExpandEmploymentPortalOperations", StringComparison.Ordinal));
        MigrationHistoryAssert.AppliedThrough(database, migrations);

        await using var connection = database.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname = 'ck_employment_change_sets_operation_type'
            """;
        var definition = (string?)await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(definition);
        foreach (var operation in EmploymentPortalOperationTypes.All)
        {
            Assert.Contains($"'{operation}'", definition, StringComparison.Ordinal);
        }

        // Prove CHECK rejects an unknown operation value after MigrateAsync (fresh apply path).
        var now = DateTimeOffset.UtcNow;
        var employee = NewActiveEmployee(Guid.NewGuid(), "CHECK Proof Employee", now);
        database.Employees.Add(employee);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        const string validSnapshot = """{"schema_version":1}""";
        await AssertCheckViolationAsync(
            database,
            $"""
            INSERT INTO internal.employment_change_sets (
                id, target_employee_id, operation_type, performed_by_employee_id, reason,
                before_snapshot, after_snapshot, correlation_id, performed_at)
            VALUES (
                '{Guid.NewGuid()}',
                '{employee.Id}',
                'NotARealOperation',
                '{employee.Id}',
                'bad',
                '{validSnapshot}'::jsonb,
                '{validSnapshot}'::jsonb,
                '{Guid.NewGuid()}',
                now())
            """,
            "ck_employment_change_sets_operation_type");
    }

    [Fact]
    public async Task Upgrade_from_eight_migrations_applies_employment_portal_operations()
    {
        // Fixture supports MigrateAsync(target) then MigrateToAsync(null), matching Files/Vendor/Task proofs.
        await using var upgradeDatabase = await fixture.CreateTestDatabaseAsync(
            EightMigrationId,
            TestContext.Current.CancellationToken);
        await using (var before = upgradeDatabase.CreateDbContext())
        {
            MigrationHistoryAssert.AppliedThrough(
                before,
                await before.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken),
                EightMigrationId);
            Assert.DoesNotContain(
                await before.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken),
                id => id.Contains("ExpandEmploymentPortalOperations", StringComparison.Ordinal));
        }

        await upgradeDatabase.MigrateToAsync(null, TestContext.Current.CancellationToken);
        await using var after = upgradeDatabase.CreateDbContext();
        var applied = await after.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        MigrationHistoryAssert.AppliedThrough(after, applied);
        Assert.Contains(applied, id => id.Contains(NineMigrationId, StringComparison.Ordinal)
            || id.Contains("ExpandEmploymentPortalOperations", StringComparison.Ordinal));

        await using var connection = after.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname = 'ck_employment_change_sets_operation_type'
            """;
        var definition = (string?)await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(definition);
        Assert.Contains("'CeoHandover'", definition, StringComparison.Ordinal);
        Assert.Contains("'Reactivate'", definition, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ceo_can_create_and_activate_pending_employee()
    {
        var caller = await SeedCeoCallerAsync();
        Guid hireeId;
        Guid rowVersion;
        await using (var createDb = _testDatabase.CreateDbContext())
        {
            var commands = CreateCommands(createDb);
            var create = await commands.CreateAsync(
                caller,
                NewHireDocument(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken);
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(create);
            Assert.Equal("PendingOnboarding", created.Employee.EmploymentStatus);
            hireeId = created.Employee.Id;
            rowVersion = created.Employee.RowVersion;
        }

        await AddIdentityLinkAsync(hireeId);

        await using (var activateDb = _testDatabase.CreateDbContext())
        {
            var commands = CreateCommands(activateDb);
            var activate = await commands.ActivateAsync(
                caller,
                hireeId,
                new EmploymentPortalLifecycleDocument(rowVersion, "Activate proof"),
                Guid.NewGuid(),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken);
            var activated = Assert.IsType<EmploymentPortalMutationResult.Success>(activate);
            Assert.Equal("Active", activated.Employee.EmploymentStatus);
            Assert.True(activated.Employee.HasActiveIdentityLink);
        }
    }

    [Fact]
    public async Task Stale_row_version_returns_conflict_without_mutating()
    {
        var caller = await SeedCeoCallerAsync();
        Guid hireeId;
        Guid staleVersion;
        await using (var createDb = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
                await CreateCommands(createDb).CreateAsync(
                    caller,
                    NewHireDocument(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            hireeId = created.Employee.Id;
            staleVersion = created.Employee.RowVersion;
        }

        await AddIdentityLinkAsync(hireeId);

        Guid currentVersion;
        await using (var activateDb = _testDatabase.CreateDbContext())
        {
            var activated = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(activateDb).ActivateAsync(
                    caller,
                    hireeId,
                    new EmploymentPortalLifecycleDocument(staleVersion, "Activate"),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            currentVersion = activated.Employee.RowVersion;
        }

        await using var conflictDb = _testDatabase.CreateDbContext();
        var conflict = await CreateCommands(conflictDb).PatchAsync(
            caller,
            hireeId,
            new EmploymentPortalPatchDocument(staleVersion, "Stale Name", null, "Stale patch"),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        Assert.IsType<EmploymentPortalMutationResult.Conflict>(conflict);

        await using var verify = _testDatabase.CreateDbContext();
        var employee = await verify.Employees.SingleAsync(
            item => item.Id == hireeId,
            TestContext.Current.CancellationToken);
        Assert.Equal(currentVersion, employee.RowVersion);
        Assert.NotEqual("Stale Name", employee.DisplayName);
    }

    [Fact]
    public async Task Status_history_and_change_sets_are_append_only_on_mutation()
    {
        var caller = await SeedCeoCallerAsync();
        Guid hireeId;
        Guid rowVersion;
        await using (var createDb = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
                await CreateCommands(createDb).CreateAsync(
                    caller,
                    NewHireDocument(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            hireeId = created.Employee.Id;
            rowVersion = created.Employee.RowVersion;
        }

        await using (var verifyCreate = _testDatabase.CreateDbContext())
        {
            Assert.Equal(
                1,
                await verifyCreate.EmployeeStatusHistory.CountAsync(
                    item => item.EmployeeId == hireeId,
                    TestContext.Current.CancellationToken));
            Assert.Equal(
                1,
                await verifyCreate.EmploymentChangeSets.CountAsync(
                    item => item.TargetEmployeeId == hireeId,
                    TestContext.Current.CancellationToken));
        }

        await using (var patchDb = _testDatabase.CreateDbContext())
        {
            var patched = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(patchDb).PatchAsync(
                    caller,
                    hireeId,
                    new EmploymentPortalPatchDocument(rowVersion, "Renamed Hire", null, "Rename"),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            rowVersion = patched.Employee.RowVersion;
        }

        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            1,
            await verify.EmployeeStatusHistory.CountAsync(
                item => item.EmployeeId == hireeId,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            2,
            await verify.EmploymentChangeSets.CountAsync(
                item => item.TargetEmployeeId == hireeId,
                TestContext.Current.CancellationToken));
        Assert.Contains(
            await verify.EmploymentChangeSets
                .Where(item => item.TargetEmployeeId == hireeId)
                .Select(item => item.OperationType)
                .ToListAsync(TestContext.Current.CancellationToken),
            type => type == EmploymentPortalOperationTypes.UpdateEmployee);

        // Append-only: hard updates/deletes of history rows are rejected by application ownership;
        // prove existing rows remain and a second mutation appends rather than rewriting.
        var firstChangeSetId = await verify.EmploymentChangeSets
            .Where(item => item.TargetEmployeeId == hireeId)
            .OrderBy(item => item.PerformedAt)
            .Select(item => item.Id)
            .FirstAsync(TestContext.Current.CancellationToken);
        Assert.True(await verify.EmploymentChangeSets.AnyAsync(
            item => item.Id == firstChangeSetId,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Correlation_uniqueness_race_maps_to_conflict_or_identical_replay()
    {
        var caller = await SeedCeoCallerAsync();
        var correlationId = Guid.NewGuid();
        var document = NewHireDocument();

        await using var firstDb = _testDatabase.CreateDbContext();
        await using var secondDb = _testDatabase.CreateDbContext();
        var first = CreateCommands(firstDb);
        var second = CreateCommands(secondDb);

        var results = await Task.WhenAll(
            first.CreateAsync(caller, document, correlationId, Guid.NewGuid(), TestContext.Current.CancellationToken),
            second.CreateAsync(caller, document, correlationId, Guid.NewGuid(), TestContext.Current.CancellationToken));

        Assert.Contains(
            results,
            result => result is EmploymentPortalMutationResult.Created or EmploymentPortalMutationResult.Success);
        Assert.DoesNotContain(
            results,
            result => result is not EmploymentPortalMutationResult.Created
                and not EmploymentPortalMutationResult.Success
                and not EmploymentPortalMutationResult.Conflict);

        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            1,
            await verify.EmploymentChangeSets.CountAsync(
                item => item.CorrelationId == correlationId,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            1,
            await verify.Employees.CountAsync(
                item => item.EmployeeNumber == document.EmployeeNumber,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Profile_is_provisioned_in_same_transaction_as_hire()
    {
        var caller = await SeedCeoCallerAsync();
        await using var database = _testDatabase.CreateDbContext();
        var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
            await CreateCommands(database).CreateAsync(
                caller,
                NewHireDocument(),
                Guid.NewGuid(),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));

        Assert.True(await database.EmployeeProfiles.AnyAsync(
            profile => profile.EmployeeId == created.Employee.Id,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Committee_assign_uses_organizational_group_membership_command_service_same_tx()
    {
        var caller = await SeedCeoCallerAsync();
        Guid hireeId;
        Guid rowVersion;
        await using (var createDb = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
                await CreateCommands(createDb).CreateAsync(
                    caller,
                    NewHireDocument(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            hireeId = created.Employee.Id;
            rowVersion = created.Employee.RowVersion;
        }

        await AddIdentityLinkAsync(hireeId);
        await using (var activateDb = _testDatabase.CreateDbContext())
        {
            var activated = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(activateDb).ActivateAsync(
                    caller,
                    hireeId,
                    new EmploymentPortalLifecycleDocument(rowVersion, "Activate"),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            rowVersion = activated.Employee.RowVersion;
        }

        await using var assignDb = _testDatabase.CreateDbContext();
        var membershipCommands = new DatabaseOrganizationalGroupMembershipCommandService(assignDb);
        var assigned = Assert.IsType<EmploymentPortalMutationResult.Success>(
            await CreateCommands(assignDb, membershipCommands).AssignCommitteeMembershipAsync(
                caller,
                hireeId,
                new EmploymentPortalCommitteeAssignDocument(
                    rowVersion,
                    FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                    "Committee same-tx"),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));

        Assert.Contains(
            assigned.Employee.CommitteeHistory,
            item => item.EndedAt is null
                    && item.OrganizationalGroupId
                        == FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId);
        Assert.Equal(
            1,
            await assignDb.OrganizationalGroupMemberships.CountAsync(
                item => item.EmployeeId == hireeId && item.EndedAt == null,
                TestContext.Current.CancellationToken));
        Assert.Contains(
            assigned.Employee.ChangeSets,
            item => item.OperationType == EmploymentPortalOperationTypes.CommitteeChange);
    }

    [Fact]
    public async Task Ceo_handover_is_atomic_with_exactly_one_active_ceo()
    {
        Guid outgoingId;
        Guid incomingId;
        Guid outgoingVersion;
        Guid incomingVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var now = DateTimeOffset.UtcNow;
            outgoingId = Guid.NewGuid();
            incomingId = Guid.NewGuid();
            var activeCeoAssignments = await setup.EmployeeRoleAssignments
                .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
                .ToListAsync(TestContext.Current.CancellationToken);
            foreach (var assignment in activeCeoAssignments)
            {
                assignment.EndedAt = now;
            }

            setup.Employees.Add(NewActiveEmployee(outgoingId, "Outgoing CEO", now));
            setup.Employees.Add(NewActiveEmployee(incomingId, "Incoming CEO", now));
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = outgoingId,
                RoleId = FoundationReferenceData.Roles.CeoId,
                StartedAt = now,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = incomingId,
                RoleId = FoundationReferenceData.Roles.AdministrationId,
                StartedAt = now,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = now,
            });
            setup.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
            {
                Id = Guid.NewGuid(),
                EmployeeId = incomingId,
                IdentityProvider = "test",
                SubjectId = Guid.NewGuid().ToString("N"),
                LinkedAt = now,
            });
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            outgoingVersion = (await setup.Employees.SingleAsync(
                item => item.Id == outgoingId,
                TestContext.Current.CancellationToken)).RowVersion;
            incomingVersion = (await setup.Employees.SingleAsync(
                item => item.Id == incomingId,
                TestContext.Current.CancellationToken)).RowVersion;
        }

        var caller = CeoContext(outgoingId);
        await using var handoverDb = _testDatabase.CreateDbContext();
        var result = await CreateCommands(handoverDb).HandoverCeoAsync(
            caller,
            new EmploymentPortalCeoHandoverDocument(
                incomingId,
                outgoingVersion,
                incomingVersion,
                "Advisor",
                FoundationReferenceData.Departments.MarketingId,
                [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.Employee, null)],
                "Atomic handover"),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        Assert.IsType<EmploymentPortalMutationResult.Success>(result);

        await using var verify = _testDatabase.CreateDbContext();
        var activeCeoIds = await verify.EmployeeRoleAssignments
            .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
            .Select(item => item.EmployeeId)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal([incomingId], activeCeoIds);
    }

    [Fact]
    public async Task Future_effective_ceo_handover_succeeds_replay_conflict_and_occupied_head_rollback()
    {
        var operationNow = DateTimeOffset.Parse("2026-09-22T12:00:00Z");
        var facetStart = DateTimeOffset.Parse("2026-10-01T00:00:00Z");
        Guid outgoingId;
        Guid incomingId;
        Guid outgoingVersion;
        Guid incomingVersion;
        Guid outgoingJobId;
        Guid outgoingCeoRoleId;
        Guid incomingAdminRoleId;
        Guid incomingJobId;

        await using (var setup = _testDatabase.CreateDbContext())
        {
            outgoingId = Guid.NewGuid();
            incomingId = Guid.NewGuid();
            foreach (var assignment in await setup.EmployeeRoleAssignments
                         .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
                         .ToListAsync(TestContext.Current.CancellationToken))
            {
                assignment.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(operationNow, assignment.StartedAt);
            }

            setup.Employees.Add(NewActiveEmployee(outgoingId, "Future Outgoing CEO", operationNow));
            setup.Employees.Add(NewActiveEmployee(incomingId, "Future Incoming Admin", operationNow));
            outgoingJobId = Guid.NewGuid();
            setup.EmployeeJobAssignments.Add(new EmployeeJobAssignment
            {
                Id = outgoingJobId,
                EmployeeId = outgoingId,
                JobTitle = "Chief Executive Officer",
                StartedAt = facetStart,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = operationNow,
            });
            incomingJobId = Guid.NewGuid();
            setup.EmployeeJobAssignments.Add(new EmployeeJobAssignment
            {
                Id = incomingJobId,
                EmployeeId = incomingId,
                JobTitle = "Incoming Kept Title",
                StartedAt = facetStart,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = operationNow,
            });
            outgoingCeoRoleId = Guid.NewGuid();
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = outgoingCeoRoleId,
                EmployeeId = outgoingId,
                RoleId = FoundationReferenceData.Roles.CeoId,
                StartedAt = facetStart,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = operationNow,
            });
            incomingAdminRoleId = Guid.NewGuid();
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = incomingAdminRoleId,
                EmployeeId = incomingId,
                RoleId = FoundationReferenceData.Roles.AdministrationId,
                StartedAt = facetStart,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = operationNow,
            });
            setup.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
            {
                Id = Guid.NewGuid(),
                EmployeeId = incomingId,
                IdentityProvider = "test",
                SubjectId = Guid.NewGuid().ToString("N"),
                LinkedAt = operationNow,
            });
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            outgoingVersion = (await setup.Employees.SingleAsync(
                item => item.Id == outgoingId,
                TestContext.Current.CancellationToken)).RowVersion;
            incomingVersion = (await setup.Employees.SingleAsync(
                item => item.Id == incomingId,
                TestContext.Current.CancellationToken)).RowVersion;
        }

        var correlationId = Guid.NewGuid();
        var document = new EmploymentPortalCeoHandoverDocument(
            incomingId,
            outgoingVersion,
            incomingVersion,
            "Former CEO Advisor",
            FoundationReferenceData.Departments.ItSolutionsId,
            [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.Employee, null)],
            "Future-effective CEO handover");

        await using (var handoverDb = _testDatabase.CreateDbContext())
        {
            var success = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(handoverDb).HandoverCeoAsync(
                    CeoContext(outgoingId),
                    document,
                    correlationId,
                    TestContext.Current.CancellationToken));
            Assert.Equal(incomingId, success.Employee.Id);
            Assert.Equal("Incoming Kept Title", success.Employee.CurrentJob?.JobTitle);
            Assert.NotEqual(incomingVersion, success.Employee.RowVersion);
        }

        await using (var verify = _testDatabase.CreateDbContext())
        {
            var endedOutgoingJob = await verify.EmployeeJobAssignments.AsNoTracking()
                .SingleAsync(item => item.Id == outgoingJobId, TestContext.Current.CancellationToken);
            Assert.NotNull(endedOutgoingJob.EndedAt);
            Assert.True(endedOutgoingJob.EndedAt >= endedOutgoingJob.StartedAt);

            var endedOutgoingCeo = await verify.EmployeeRoleAssignments.AsNoTracking()
                .SingleAsync(item => item.Id == outgoingCeoRoleId, TestContext.Current.CancellationToken);
            Assert.NotNull(endedOutgoingCeo.EndedAt);
            Assert.True(endedOutgoingCeo.EndedAt >= endedOutgoingCeo.StartedAt);

            var endedIncomingAdmin = await verify.EmployeeRoleAssignments.AsNoTracking()
                .SingleAsync(item => item.Id == incomingAdminRoleId, TestContext.Current.CancellationToken);
            Assert.NotNull(endedIncomingAdmin.EndedAt);
            Assert.True(endedIncomingAdmin.EndedAt >= endedIncomingAdmin.StartedAt);

            var outgoingJob = await verify.EmployeeJobAssignments.AsNoTracking()
                .SingleAsync(
                    item => item.EmployeeId == outgoingId && item.EndedAt == null,
                    TestContext.Current.CancellationToken);
            Assert.Equal("Former CEO Advisor", outgoingJob.JobTitle);
            Assert.Equal(facetStart, outgoingJob.StartedAt);

            var outgoingDepartment = await verify.EmployeeDepartmentMemberships.AsNoTracking()
                .SingleAsync(
                    item => item.EmployeeId == outgoingId && item.EndedAt == null,
                    TestContext.Current.CancellationToken);
            Assert.Equal(FoundationReferenceData.Departments.ItSolutionsId, outgoingDepartment.DepartmentId);
            Assert.Equal(facetStart, outgoingDepartment.StartedAt);

            var outgoingEmployeeRole = await (
                from assignment in verify.EmployeeRoleAssignments.AsNoTracking()
                join role in verify.Roles.AsNoTracking() on assignment.RoleId equals role.Id
                where assignment.EmployeeId == outgoingId && assignment.EndedAt == null
                select role.Code).SingleAsync(TestContext.Current.CancellationToken);
            Assert.Equal(EmploymentPortalRoleCodes.Employee, outgoingEmployeeRole);

            var activeCeoIds = await verify.EmployeeRoleAssignments.AsNoTracking()
                .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
                .Select(item => item.EmployeeId)
                .ToListAsync(TestContext.Current.CancellationToken);
            Assert.Equal([incomingId], activeCeoIds);

            var keptIncomingJob = await verify.EmployeeJobAssignments.AsNoTracking()
                .SingleAsync(item => item.Id == incomingJobId, TestContext.Current.CancellationToken);
            Assert.Null(keptIncomingJob.EndedAt);
            Assert.Equal("Incoming Kept Title", keptIncomingJob.JobTitle);

            Assert.Equal(
                1,
                await verify.EmploymentChangeSets.CountAsync(
                    item => item.TargetEmployeeId == incomingId
                            && item.OperationType == EmploymentPortalOperationTypes.CeoHandover,
                    TestContext.Current.CancellationToken));
            Assert.Equal(
                0,
                await verify.EmployeeStatusHistory.CountAsync(
                    item => item.EmployeeId == outgoingId || item.EmployeeId == incomingId,
                    TestContext.Current.CancellationToken));

            outgoingVersion = (await verify.Employees.SingleAsync(
                item => item.Id == outgoingId,
                TestContext.Current.CancellationToken)).RowVersion;
            incomingVersion = (await verify.Employees.SingleAsync(
                item => item.Id == incomingId,
                TestContext.Current.CancellationToken)).RowVersion;
        }

        var changeSetsBeforeReplay = await CountChangeSetsAsync(incomingId);
        await using (var replayDb = _testDatabase.CreateDbContext())
        {
            var replay = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(replayDb).HandoverCeoAsync(
                    CeoContext(incomingId),
                    document with
                    {
                        OutgoingRowVersion = outgoingVersion,
                        IncomingRowVersion = incomingVersion,
                    },
                    correlationId,
                    TestContext.Current.CancellationToken));
            Assert.Equal(incomingVersion, replay.Employee.RowVersion);
        }

        Assert.Equal(changeSetsBeforeReplay, await CountChangeSetsAsync(incomingId));
        await using (var afterReplay = _testDatabase.CreateDbContext())
        {
            Assert.Equal(
                outgoingVersion,
                (await afterReplay.Employees.SingleAsync(
                    item => item.Id == outgoingId,
                    TestContext.Current.CancellationToken)).RowVersion);
            Assert.Equal(
                incomingVersion,
                (await afterReplay.Employees.SingleAsync(
                    item => item.Id == incomingId,
                    TestContext.Current.CancellationToken)).RowVersion);
        }

        await using (var conflictDb = _testDatabase.CreateDbContext())
        {
            var conflict = Assert.IsType<EmploymentPortalMutationResult.Conflict>(
                await CreateCommands(conflictDb).HandoverCeoAsync(
                    CeoContext(incomingId),
                    document with
                    {
                        OutgoingRowVersion = outgoingVersion,
                        IncomingRowVersion = incomingVersion,
                        Reason = "Different reason same correlation",
                    },
                    correlationId,
                    TestContext.Current.CancellationToken));
            Assert.Contains("Correlation", conflict.Detail, StringComparison.OrdinalIgnoreCase);
        }

        // Occupied Head destination must roll back with future-effective facets unchanged.
        Guid secondOutgoingId;
        Guid secondIncomingId;
        Guid secondOutgoingVersion;
        Guid secondIncomingVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var now = DateTimeOffset.Parse("2026-09-22T12:00:00Z");
            var future = DateTimeOffset.Parse("2026-10-15T00:00:00Z");
            secondOutgoingId = Guid.NewGuid();
            secondIncomingId = Guid.NewGuid();
            foreach (var assignment in await setup.EmployeeRoleAssignments
                         .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
                         .ToListAsync(TestContext.Current.CancellationToken))
            {
                assignment.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(now, assignment.StartedAt);
            }

            setup.Employees.Add(NewActiveEmployee(secondOutgoingId, "Occupied Outgoing", now));
            setup.Employees.Add(NewActiveEmployee(secondIncomingId, "Occupied Incoming", now));
            setup.EmployeeJobAssignments.Add(new EmployeeJobAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = secondOutgoingId,
                JobTitle = "CEO",
                StartedAt = future,
                AssignedByEmployeeId = secondOutgoingId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = secondOutgoingId,
                RoleId = FoundationReferenceData.Roles.CeoId,
                StartedAt = future,
                AssignedByEmployeeId = secondOutgoingId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = secondIncomingId,
                RoleId = FoundationReferenceData.Roles.AdministrationId,
                StartedAt = future,
                AssignedByEmployeeId = secondOutgoingId,
                CreatedAt = now,
            });
            setup.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
            {
                Id = Guid.NewGuid(),
                EmployeeId = secondIncomingId,
                IdentityProvider = "test",
                SubjectId = Guid.NewGuid().ToString("N"),
                LinkedAt = now,
            });

            var occupant = NewActiveEmployee(Guid.NewGuid(), "Marketing Occupant Future", now);
            setup.Employees.Add(occupant);
            setup.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = occupant.Id,
                DepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = now,
                AssignedByEmployeeId = secondOutgoingId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = occupant.Id,
                RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
                ScopeDepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = now,
                AssignedByEmployeeId = secondOutgoingId,
                CreatedAt = now,
            });
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            secondOutgoingVersion = (await setup.Employees.SingleAsync(
                item => item.Id == secondOutgoingId,
                TestContext.Current.CancellationToken)).RowVersion;
            secondIncomingVersion = (await setup.Employees.SingleAsync(
                item => item.Id == secondIncomingId,
                TestContext.Current.CancellationToken)).RowVersion;
        }

        await using (var occupiedDb = _testDatabase.CreateDbContext())
        {
            Assert.IsType<EmploymentPortalMutationResult.Invalid>(
                await CreateCommands(occupiedDb).HandoverCeoAsync(
                    CeoContext(secondOutgoingId),
                    new EmploymentPortalCeoHandoverDocument(
                        secondIncomingId,
                        secondOutgoingVersion,
                        secondIncomingVersion,
                        "Former CEO Head",
                        FoundationReferenceData.Departments.MarketingId,
                        [
                            new EmploymentPortalRoleAssignmentInput(
                                EmploymentPortalRoleCodes.HeadOfDepartment,
                                FoundationReferenceData.Departments.MarketingId),
                        ],
                        "Occupied head future-effective"),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
        }

        await using (var rollback = _testDatabase.CreateDbContext())
        {
            Assert.Equal(
                secondOutgoingVersion,
                (await rollback.Employees.SingleAsync(
                    item => item.Id == secondOutgoingId,
                    TestContext.Current.CancellationToken)).RowVersion);
            Assert.Equal(
                secondIncomingVersion,
                (await rollback.Employees.SingleAsync(
                    item => item.Id == secondIncomingId,
                    TestContext.Current.CancellationToken)).RowVersion);
            Assert.True(
                await rollback.EmployeeRoleAssignments.AnyAsync(
                    item => item.EmployeeId == secondOutgoingId
                            && item.RoleId == FoundationReferenceData.Roles.CeoId
                            && item.EndedAt == null,
                    TestContext.Current.CancellationToken));
            Assert.Equal(
                0,
                await rollback.EmploymentChangeSets.CountAsync(
                    item => item.TargetEmployeeId == secondIncomingId
                            && item.OperationType == EmploymentPortalOperationTypes.CeoHandover,
                    TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task Promote_against_future_effective_job_produces_valid_periods()
    {
        var caller = await SeedCeoCallerAsync();
        var operationNow = DateTimeOffset.Parse("2026-09-22T12:00:00Z");
        var facetStart = DateTimeOffset.Parse("2026-10-01T00:00:00Z");
        Guid targetId;
        Guid rowVersion;
        Guid originalJobId;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            targetId = Guid.NewGuid();
            setup.Employees.Add(NewActiveEmployee(targetId, "Future Job Promotee", operationNow));
            originalJobId = Guid.NewGuid();
            setup.EmployeeJobAssignments.Add(new EmployeeJobAssignment
            {
                Id = originalJobId,
                EmployeeId = targetId,
                JobTitle = "Analyst",
                StartedAt = facetStart,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = operationNow,
            });
            setup.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = targetId,
                DepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = facetStart,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = operationNow,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = targetId,
                RoleId = FoundationReferenceData.Roles.EmployeeId,
                StartedAt = facetStart,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = operationNow,
            });
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            rowVersion = (await setup.Employees.SingleAsync(
                item => item.Id == targetId,
                TestContext.Current.CancellationToken)).RowVersion;
        }

        await using var promoteDb = _testDatabase.CreateDbContext();
        var promoted = Assert.IsType<EmploymentPortalMutationResult.Success>(
            await CreateCommands(promoteDb).PromoteAsync(
                caller,
                targetId,
                new EmploymentPortalPromoteDocument(rowVersion, "Senior Analyst", "Promote future job"),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));
        Assert.Equal("Senior Analyst", promoted.Employee.CurrentJob?.JobTitle);

        await using var verify = _testDatabase.CreateDbContext();
        var ended = await verify.EmployeeJobAssignments.AsNoTracking()
            .SingleAsync(item => item.Id == originalJobId, TestContext.Current.CancellationToken);
        Assert.NotNull(ended.EndedAt);
        Assert.True(ended.EndedAt >= ended.StartedAt);
        var active = await verify.EmployeeJobAssignments.AsNoTracking()
            .SingleAsync(
                item => item.EmployeeId == targetId && item.EndedAt == null,
                TestContext.Current.CancellationToken);
        Assert.Equal(facetStart, active.StartedAt);
        Assert.Equal("Senior Analyst", active.JobTitle);
        Assert.Contains(
            promoted.Employee.ChangeSets,
            item => item.OperationType == EmploymentPortalOperationTypes.Promote);
    }

    [Fact]
    public async Task Committee_revoke_future_effective_membership_succeeds()
    {
        var caller = await SeedCeoCallerAsync();
        var operationNow = DateTimeOffset.Parse("2026-09-22T12:00:00Z");
        var facetStart = DateTimeOffset.Parse("2026-10-01T00:00:00Z");
        Guid targetId;
        Guid membershipId;
        Guid rowVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            targetId = Guid.NewGuid();
            setup.Employees.Add(NewActiveEmployee(targetId, "Future Committee Member", operationNow));
            membershipId = Guid.NewGuid();
            setup.OrganizationalGroupMemberships.Add(new OrganizationalGroupMembership
            {
                Id = membershipId,
                OrganizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                EmployeeId = targetId,
                StartedAt = facetStart,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = operationNow,
            });
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            rowVersion = (await setup.Employees.SingleAsync(
                item => item.Id == targetId,
                TestContext.Current.CancellationToken)).RowVersion;
        }

        await using var revokeDb = _testDatabase.CreateDbContext();
        var revoked = Assert.IsType<EmploymentPortalMutationResult.Success>(
            await CreateCommands(revokeDb).RevokeCommitteeMembershipAsync(
                caller,
                targetId,
                membershipId,
                new EmploymentPortalLifecycleDocument(rowVersion, "Revoke future committee"),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));
        Assert.DoesNotContain(revoked.Employee.CommitteeHistory, item => item.EndedAt is null);

        await using var verify = _testDatabase.CreateDbContext();
        var membership = await verify.OrganizationalGroupMemberships.AsNoTracking()
            .SingleAsync(item => item.Id == membershipId, TestContext.Current.CancellationToken);
        Assert.NotNull(membership.EndedAt);
        Assert.True(membership.EndedAt >= membership.StartedAt);
        Assert.Equal(facetStart, membership.EndedAt);
    }

    private async Task<int> CountChangeSetsAsync(Guid targetEmployeeId)
    {
        await using var database = _testDatabase.CreateDbContext();
        return await database.EmploymentChangeSets.CountAsync(
            item => item.TargetEmployeeId == targetEmployeeId,
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task One_active_head_per_department_constraint_is_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var first = NewActiveEmployee(Guid.NewGuid(), "First Head", now);
        var second = NewActiveEmployee(Guid.NewGuid(), "Second Head", now);
        database.Employees.AddRange(first, second);
        database.EmployeeDepartmentMemberships.AddRange(
            new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = first.Id,
                DepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = now,
                AssignedByEmployeeId = first.Id,
                CreatedAt = now,
            },
            new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = second.Id,
                DepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = now,
                AssignedByEmployeeId = second.Id,
                CreatedAt = now,
            });
        database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = first.Id,
            RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
            ScopeDepartmentId = FoundationReferenceData.Departments.MarketingId,
            StartedAt = now,
            AssignedByEmployeeId = first.Id,
            CreatedAt = now,
        });
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = second.Id,
            RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
            ScopeDepartmentId = FoundationReferenceData.Departments.MarketingId,
            StartedAt = now,
            AssignedByEmployeeId = second.Id,
            CreatedAt = now,
        });
        var ex = await Assert.ThrowsAsync<DbUpdateException>(
            () => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            "ux_employee_role_assignments_active_head_department",
            FindPostgresException(ex)?.ConstraintName);
    }

    [Fact]
    public async Task Head_deactivate_against_real_triggers_ends_facets()
    {
        var caller = await SeedCeoCallerAsync();
        Guid headId;
        Guid rowVersion;
        var now = DateTimeOffset.UtcNow;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            await EndActiveHeadsAsync(setup, FoundationReferenceData.Departments.EventsId);
            headId = Guid.NewGuid();
            setup.Employees.Add(NewActiveEmployee(headId, "Head Deactivate Proof", now));
            setup.EmployeeJobAssignments.Add(new EmployeeJobAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = headId,
                JobTitle = "Events Head",
                StartedAt = now,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = now,
            });
            setup.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = headId,
                DepartmentId = FoundationReferenceData.Departments.EventsId,
                StartedAt = now,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = headId,
                RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
                ScopeDepartmentId = FoundationReferenceData.Departments.EventsId,
                StartedAt = now,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = now,
            });
            setup.OrganizationalGroupMemberships.Add(new OrganizationalGroupMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = headId,
                OrganizationalGroupId = FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                StartedAt = now,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = now,
            });
            setup.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
            {
                Id = Guid.NewGuid(),
                EmployeeId = headId,
                IdentityProvider = "test",
                SubjectId = Guid.NewGuid().ToString("N"),
                LinkedAt = now,
            });
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            rowVersion = (await setup.Employees.SingleAsync(
                item => item.Id == headId,
                TestContext.Current.CancellationToken)).RowVersion;
        }

        await using var deactivateDb = _testDatabase.CreateDbContext();
        var deactivated = Assert.IsType<EmploymentPortalMutationResult.Success>(
            await CreateCommands(deactivateDb).DeactivateAsync(
                caller,
                headId,
                new EmploymentPortalLifecycleDocument(rowVersion, "Deactivate head"),
                Guid.NewGuid(),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));
        Assert.Equal("Deactivated", deactivated.Employee.EmploymentStatus);
        Assert.Null(deactivated.Employee.CurrentJob);
        Assert.Null(deactivated.Employee.CurrentDepartment);
        Assert.DoesNotContain(deactivated.Employee.RoleHistory, item => item.EndedAt is null);
        Assert.DoesNotContain(deactivated.Employee.CommitteeHistory, item => item.EndedAt is null);

        await using var verify = _testDatabase.CreateDbContext();
        var deactivateChangeSet = await verify.EmploymentChangeSets.AsNoTracking()
            .SingleAsync(
                item => item.TargetEmployeeId == headId
                        && item.OperationType == EmploymentPortalOperationTypes.Deactivate,
                TestContext.Current.CancellationToken);
        using var deactivateAfter = System.Text.Json.JsonDocument.Parse(deactivateChangeSet.AfterSnapshot);
        Assert.True(
            !deactivateAfter.RootElement.TryGetProperty("department_id", out var afterDepartment)
            || afterDepartment.ValueKind is System.Text.Json.JsonValueKind.Null);
        Assert.True(
            !deactivateAfter.RootElement.TryGetProperty("job_title", out var afterJobTitle)
            || afterJobTitle.ValueKind is System.Text.Json.JsonValueKind.Null);
        Assert.True(await verify.EmployeeJobAssignments.AnyAsync(
            item => item.EmployeeId == headId && item.EndedAt != null,
            TestContext.Current.CancellationToken));
        Assert.True(await verify.EmployeeIdentityLinks.AnyAsync(
            item => item.EmployeeId == headId,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Reactivate_as_head_requires_department_before_head_and_rejects_occupied()
    {
        var caller = await SeedCeoCallerAsync();
        Guid hireeId;
        Guid rowVersion;
        await using (var createDb = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
                await CreateCommands(createDb).CreateAsync(
                    caller,
                    NewHireDocument(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            hireeId = created.Employee.Id;
            rowVersion = created.Employee.RowVersion;
        }

        await AddIdentityLinkAsync(hireeId);
        await using (var activateDb = _testDatabase.CreateDbContext())
        {
            var activated = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(activateDb).ActivateAsync(
                    caller,
                    hireeId,
                    new EmploymentPortalLifecycleDocument(rowVersion, "Activate"),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            rowVersion = activated.Employee.RowVersion;
        }

        await using (var deactivateDb = _testDatabase.CreateDbContext())
        {
            var deactivated = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(deactivateDb).DeactivateAsync(
                    caller,
                    hireeId,
                    new EmploymentPortalLifecycleDocument(rowVersion, "Deactivate"),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            rowVersion = deactivated.Employee.RowVersion;
        }

        await using (var occupy = _testDatabase.CreateDbContext())
        {
            await EndActiveHeadsAsync(occupy, FoundationReferenceData.Departments.MarketingId);
            var occupant = NewActiveEmployee(Guid.NewGuid(), "Occupying Head", DateTimeOffset.UtcNow);
            occupy.Employees.Add(occupant);
            occupy.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = occupant.Id,
                DepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            occupy.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = occupant.Id,
                RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
                ScopeDepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await occupy.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var occupiedDb = _testDatabase.CreateDbContext())
        {
            var occupied = await CreateCommands(occupiedDb).ReactivateAsync(
                caller,
                hireeId,
                new EmploymentPortalReactivateDocument(
                    rowVersion,
                    "Reactivated Head",
                    FoundationReferenceData.Departments.MarketingId,
                    [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.HeadOfDepartment, FoundationReferenceData.Departments.MarketingId)],
                    "Occupied head"),
                Guid.NewGuid(),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken);
            Assert.IsType<EmploymentPortalMutationResult.Invalid>(occupied);
        }

        await using (var clear = _testDatabase.CreateDbContext())
        {
            await EndActiveHeadsAsync(clear, FoundationReferenceData.Departments.MarketingId);
        }

        await using var reactivateDb = _testDatabase.CreateDbContext();
        var historyJobsBefore = await reactivateDb.EmployeeJobAssignments.CountAsync(
            item => item.EmployeeId == hireeId,
            TestContext.Current.CancellationToken);
        var reactivated = Assert.IsType<EmploymentPortalMutationResult.Success>(
            await CreateCommands(reactivateDb).ReactivateAsync(
                caller,
                hireeId,
                new EmploymentPortalReactivateDocument(
                    rowVersion,
                    "Reactivated Head",
                    FoundationReferenceData.Departments.MarketingId,
                    [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.HeadOfDepartment, FoundationReferenceData.Departments.MarketingId)],
                    "Fresh head"),
                Guid.NewGuid(),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));
        Assert.Equal("Active", reactivated.Employee.EmploymentStatus);
        Assert.Equal("Reactivated Head", reactivated.Employee.CurrentJob!.JobTitle);
        Assert.Equal(
            FoundationReferenceData.Departments.MarketingId,
            reactivated.Employee.CurrentDepartment!.DepartmentId);
        Assert.Contains(
            reactivated.Employee.RoleHistory,
            item => item.RoleCode == EmploymentPortalRoleCodes.HeadOfDepartment && item.EndedAt is null);
        Assert.True(reactivated.Employee.JobHistory.Count > historyJobsBefore);
    }

    [Fact]
    public async Task Transfer_head_success_and_occupied_destination_invalid_preserves_history()
    {
        var caller = await SeedCeoCallerAsync();
        Guid headId;
        Guid rowVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            await EndActiveHeadsAsync(setup, FoundationReferenceData.Departments.MarketingId);
            await EndActiveHeadsAsync(setup, FoundationReferenceData.Departments.ItSolutionsId);
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
                await CreateCommands(setup).CreateAsync(
                    caller,
                    new EmploymentPortalCreateDocument(
                        $"EMP-{Guid.NewGuid():N}"[..16],
                        "Transfer Head",
                        $"{Guid.NewGuid():N}@example.test",
                        DateTimeOffset.UtcNow,
                        "Marketing Head",
                        FoundationReferenceData.Departments.MarketingId,
                        [
                            new EmploymentPortalRoleAssignmentInput(
                                EmploymentPortalRoleCodes.HeadOfDepartment,
                                FoundationReferenceData.Departments.MarketingId),
                        ],
                        "Hire head"),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            headId = created.Employee.Id;
            rowVersion = created.Employee.RowVersion;
        }

        await AddIdentityLinkAsync(headId);
        await using (var activateDb = _testDatabase.CreateDbContext())
        {
            var activated = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(activateDb).ActivateAsync(
                    caller,
                    headId,
                    new EmploymentPortalLifecycleDocument(rowVersion, "Activate"),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            rowVersion = activated.Employee.RowVersion;
        }

        await using (var transferDb = _testDatabase.CreateDbContext())
        {
            var transferred = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(transferDb).TransferAsync(
                    caller,
                    headId,
                    new EmploymentPortalTransferDocument(
                        rowVersion,
                        FoundationReferenceData.Departments.ItSolutionsId,
                        "Transfer head"),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            rowVersion = transferred.Employee.RowVersion;
            Assert.Equal(
                FoundationReferenceData.Departments.ItSolutionsId,
                transferred.Employee.CurrentDepartment!.DepartmentId);
            Assert.Contains(
                transferred.Employee.DepartmentHistory,
                item => item.DepartmentId == FoundationReferenceData.Departments.MarketingId
                        && item.EndedAt is not null);
        }

        await using (var occupy = _testDatabase.CreateDbContext())
        {
            var occupant = NewActiveEmployee(Guid.NewGuid(), "IT Occupant", DateTimeOffset.UtcNow);
            occupy.Employees.Add(occupant);
            occupy.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = occupant.Id,
                DepartmentId = FoundationReferenceData.Departments.EventsId,
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            occupy.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = occupant.Id,
                RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
                ScopeDepartmentId = FoundationReferenceData.Departments.EventsId,
                StartedAt = DateTimeOffset.UtcNow,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = DateTimeOffset.UtcNow,
            });
            await occupy.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var conflictDb = _testDatabase.CreateDbContext();
        var deptHistoryBefore = await conflictDb.EmployeeDepartmentMemberships.CountAsync(
            item => item.EmployeeId == headId,
            TestContext.Current.CancellationToken);
        var conflict = await CreateCommands(conflictDb).TransferAsync(
            caller,
            headId,
            new EmploymentPortalTransferDocument(
                rowVersion,
                FoundationReferenceData.Departments.EventsId,
                "Occupied transfer"),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        Assert.IsType<EmploymentPortalMutationResult.Invalid>(conflict);
        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            deptHistoryBefore,
            await verify.EmployeeDepartmentMemberships.CountAsync(
                item => item.EmployeeId == headId,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            FoundationReferenceData.Departments.ItSolutionsId,
            (await verify.EmployeeDepartmentMemberships.SingleAsync(
                item => item.EmployeeId == headId && item.EndedAt == null,
                TestContext.Current.CancellationToken)).DepartmentId);
    }

    [Fact]
    public async Task Ceo_handover_atomicity_rolls_back_when_outgoing_head_destination_occupied()
    {
        Guid outgoingId;
        Guid incomingId;
        Guid outgoingVersion;
        Guid incomingVersion;
        var now = DateTimeOffset.UtcNow;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var activeCeoAssignments = await setup.EmployeeRoleAssignments
                .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
                .ToListAsync(TestContext.Current.CancellationToken);
            foreach (var assignment in activeCeoAssignments)
            {
                assignment.EndedAt = now;
            }

            outgoingId = Guid.NewGuid();
            incomingId = Guid.NewGuid();
            setup.Employees.Add(NewActiveEmployee(outgoingId, "Outgoing CEO Atomic", now));
            setup.Employees.Add(NewActiveEmployee(incomingId, "Incoming CEO Atomic", now));
            setup.EmployeeJobAssignments.Add(new EmployeeJobAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = incomingId,
                JobTitle = "Incoming Kept",
                StartedAt = now,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = outgoingId,
                RoleId = FoundationReferenceData.Roles.CeoId,
                StartedAt = now,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = incomingId,
                RoleId = FoundationReferenceData.Roles.AdministrationId,
                StartedAt = now,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = now,
            });
            setup.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
            {
                Id = Guid.NewGuid(),
                EmployeeId = incomingId,
                IdentityProvider = "test",
                SubjectId = Guid.NewGuid().ToString("N"),
                LinkedAt = now,
            });

            var occupant = NewActiveEmployee(Guid.NewGuid(), "Marketing Occupant", now);
            setup.Employees.Add(occupant);
            setup.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = occupant.Id,
                DepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = now,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = occupant.Id,
                RoleId = FoundationReferenceData.Roles.HeadOfDepartmentId,
                ScopeDepartmentId = FoundationReferenceData.Departments.MarketingId,
                StartedAt = now,
                AssignedByEmployeeId = outgoingId,
                CreatedAt = now,
            });
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            outgoingVersion = (await setup.Employees.SingleAsync(
                item => item.Id == outgoingId,
                TestContext.Current.CancellationToken)).RowVersion;
            incomingVersion = (await setup.Employees.SingleAsync(
                item => item.Id == incomingId,
                TestContext.Current.CancellationToken)).RowVersion;
        }

        var caller = CeoContext(outgoingId);
        await using var handoverDb = _testDatabase.CreateDbContext();
        var failed = await CreateCommands(handoverDb).HandoverCeoAsync(
            caller,
            new EmploymentPortalCeoHandoverDocument(
                incomingId,
                outgoingVersion,
                incomingVersion,
                "Former CEO Head",
                FoundationReferenceData.Departments.MarketingId,
                [
                    new EmploymentPortalRoleAssignmentInput(
                        EmploymentPortalRoleCodes.HeadOfDepartment,
                        FoundationReferenceData.Departments.MarketingId),
                ],
                "Should roll back"),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        Assert.IsType<EmploymentPortalMutationResult.Invalid>(failed);

        await using var verify = _testDatabase.CreateDbContext();
        var activeCeoIds = await verify.EmployeeRoleAssignments
            .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
            .Select(item => item.EmployeeId)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal([outgoingId], activeCeoIds);
        Assert.False(await verify.EmployeeRoleAssignments.AnyAsync(
            item => item.EmployeeId == incomingId
                    && item.RoleId == FoundationReferenceData.Roles.CeoId
                    && item.EndedAt == null,
            TestContext.Current.CancellationToken));
        Assert.Equal(
            0,
            await verify.EmployeeStatusHistory.CountAsync(
                item => item.EmployeeId == outgoingId || item.EmployeeId == incomingId,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            0,
            await verify.EmploymentChangeSets.CountAsync(
                item => item.OperationType == EmploymentPortalOperationTypes.CeoHandover,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            "Incoming Kept",
            (await verify.EmployeeJobAssignments.SingleAsync(
                item => item.EmployeeId == incomingId && item.EndedAt == null,
                TestContext.Current.CancellationToken)).JobTitle);
    }

    [Fact]
    public async Task Correlation_conflict_for_promote_maps_to_conflict_when_payload_differs()
    {
        var caller = await SeedCeoCallerAsync();
        Guid hireeId;
        Guid rowVersion;
        await using (var createDb = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
                await CreateCommands(createDb).CreateAsync(
                    caller,
                    NewHireDocument(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            hireeId = created.Employee.Id;
            rowVersion = created.Employee.RowVersion;
        }

        await AddIdentityLinkAsync(hireeId);
        await using (var activateDb = _testDatabase.CreateDbContext())
        {
            var activated = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(activateDb).ActivateAsync(
                    caller,
                    hireeId,
                    new EmploymentPortalLifecycleDocument(rowVersion, "Activate"),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            rowVersion = activated.Employee.RowVersion;
        }

        var correlationId = Guid.NewGuid();
        await using (var firstDb = _testDatabase.CreateDbContext())
        {
            var promoted = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(firstDb).PromoteAsync(
                    caller,
                    hireeId,
                    new EmploymentPortalPromoteDocument(rowVersion, "Senior Analyst", "Promote once"),
                    correlationId,
                    TestContext.Current.CancellationToken));
            rowVersion = promoted.Employee.RowVersion;
        }

        await using var conflictDb = _testDatabase.CreateDbContext();
        var conflict = await CreateCommands(conflictDb).PromoteAsync(
            caller,
            hireeId,
            new EmploymentPortalPromoteDocument(rowVersion, "Different Title", "Promote once"),
            correlationId,
            TestContext.Current.CancellationToken);
        Assert.IsType<EmploymentPortalMutationResult.Conflict>(conflict);

        await using var verify = _testDatabase.CreateDbContext();
        Assert.Equal(
            1,
            await verify.EmploymentChangeSets.CountAsync(
                item => item.CorrelationId == correlationId,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            "Senior Analyst",
            (await verify.EmployeeJobAssignments.SingleAsync(
                item => item.EmployeeId == hireeId && item.EndedAt == null,
                TestContext.Current.CancellationToken)).JobTitle);
    }

    [Fact]
    public async Task Profile_provision_shares_hire_transaction_and_email_conflict_leaves_no_orphan()
    {
        var caller = await SeedCeoCallerAsync();
        var document = NewHireDocument();
        await using (var createDb = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
                await CreateCommands(createDb).CreateAsync(
                    caller,
                    document,
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            Assert.True(await createDb.EmployeeProfiles.AnyAsync(
                profile => profile.EmployeeId == created.Employee.Id,
                TestContext.Current.CancellationToken));
        }

        await using var conflictDb = _testDatabase.CreateDbContext();
        var profilesBefore = await conflictDb.EmployeeProfiles.CountAsync(TestContext.Current.CancellationToken);
        var employeesBefore = await conflictDb.Employees.CountAsync(TestContext.Current.CancellationToken);
        var conflict = await CreateCommands(conflictDb).CreateAsync(
            caller,
            new EmploymentPortalCreateDocument(
                $"EMP-{Guid.NewGuid():N}"[..16],
                "Conflict Hire",
                document.WorkEmail,
                DateTimeOffset.UtcNow,
                "Analyst",
                FoundationReferenceData.Departments.MarketingId,
                [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.Employee, null)],
                "Duplicate email"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);
        Assert.IsType<EmploymentPortalMutationResult.Conflict>(conflict);
        Assert.Equal(
            profilesBefore,
            await conflictDb.EmployeeProfiles.CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(
            employeesBefore,
            await conflictDb.Employees.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Committee_assign_and_change_set_commit_together()
    {
        var caller = await SeedCeoCallerAsync();
        Guid hireeId;
        Guid rowVersion;
        await using (var createDb = _testDatabase.CreateDbContext())
        {
            var created = Assert.IsType<EmploymentPortalMutationResult.Created>(
                await CreateCommands(createDb).CreateAsync(
                    caller,
                    NewHireDocument(),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            hireeId = created.Employee.Id;
            rowVersion = created.Employee.RowVersion;
        }

        await AddIdentityLinkAsync(hireeId);
        await using (var activateDb = _testDatabase.CreateDbContext())
        {
            var activated = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(activateDb).ActivateAsync(
                    caller,
                    hireeId,
                    new EmploymentPortalLifecycleDocument(rowVersion, "Activate"),
                    Guid.NewGuid(),
                    Guid.NewGuid(),
                    TestContext.Current.CancellationToken));
            rowVersion = activated.Employee.RowVersion;
        }

        await using var assignDb = _testDatabase.CreateDbContext();
        var membershipCommands = new DatabaseOrganizationalGroupMembershipCommandService(assignDb);
        var assigned = Assert.IsType<EmploymentPortalMutationResult.Success>(
            await CreateCommands(assignDb, membershipCommands).AssignCommitteeMembershipAsync(
                caller,
                hireeId,
                new EmploymentPortalCommitteeAssignDocument(
                    rowVersion,
                    FoundationReferenceData.OrganizationalGroups.AdministrationCommitteeId,
                    "Committee same-tx"),
                Guid.NewGuid(),
                TestContext.Current.CancellationToken));

        Assert.Equal(
            1,
            await assignDb.OrganizationalGroupMemberships.CountAsync(
                item => item.EmployeeId == hireeId && item.EndedAt == null,
                TestContext.Current.CancellationToken));
        Assert.Contains(
            assigned.Employee.ChangeSets,
            item => item.OperationType == EmploymentPortalOperationTypes.CommitteeChange);
        Assert.Equal(
            1,
            await assignDb.OrganizationalGroupMemberships.CountAsync(
                item => item.EmployeeId == hireeId,
                TestContext.Current.CancellationToken));
    }

    private async Task EndActiveHeadsAsync(InternalSystemDbContext database, Guid departmentId)
    {
        var now = DateTimeOffset.UtcNow;
        var heads = await database.EmployeeRoleAssignments
            .Where(item =>
                item.RoleId == FoundationReferenceData.Roles.HeadOfDepartmentId
                && item.ScopeDepartmentId == departmentId
                && item.EndedAt == null)
            .ToListAsync(TestContext.Current.CancellationToken);
        foreach (var head in heads)
        {
            head.EndedAt = now;
        }

        if (heads.Count > 0)
        {
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        }
    }

    private async Task<CurrentEmployeeAuthorizationContext> SeedCeoCallerAsync()
    {
        await using var setup = _testDatabase.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var ceoId = Guid.NewGuid();
        var activeCeoAssignments = await setup.EmployeeRoleAssignments
            .Where(item => item.RoleId == FoundationReferenceData.Roles.CeoId && item.EndedAt == null)
            .ToListAsync(TestContext.Current.CancellationToken);
        foreach (var assignment in activeCeoAssignments)
        {
            assignment.EndedAt = EmploymentPortalEffectiveTime.ClampEnd(now, assignment.StartedAt);
        }

        setup.Employees.Add(NewActiveEmployee(ceoId, "Portal Proof CEO", now));
        setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
        {
            Id = Guid.NewGuid(),
            EmployeeId = ceoId,
            RoleId = FoundationReferenceData.Roles.CeoId,
            StartedAt = now,
            AssignedByEmployeeId = ceoId,
            CreatedAt = now,
        });
        await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
        return CeoContext(ceoId);
    }

    private async Task AddIdentityLinkAsync(Guid employeeId)
    {
        await using var linkDb = _testDatabase.CreateDbContext();
        linkDb.EmployeeIdentityLinks.Add(new EmployeeIdentityLink
        {
            Id = Guid.NewGuid(),
            EmployeeId = employeeId,
            IdentityProvider = "test",
            SubjectId = Guid.NewGuid().ToString("N"),
            LinkedAt = DateTimeOffset.UtcNow,
        });
        await linkDb.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static EmploymentPortalCreateDocument NewHireDocument() =>
        new(
            $"EMP-{Guid.NewGuid():N}"[..16],
            "Pending Hire",
            $"{Guid.NewGuid():N}@example.test",
            DateTimeOffset.UtcNow,
            "Analyst",
            FoundationReferenceData.Departments.MarketingId,
            [new EmploymentPortalRoleAssignmentInput(EmploymentPortalRoleCodes.Employee, null)],
            "Proof hire");

    private static Employee NewActiveEmployee(Guid id, string displayName, DateTimeOffset now) =>
        new()
        {
            Id = id,
            EmployeeNumber = $"EMP-{Guid.NewGuid():N}"[..16],
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
            RowVersion = Guid.NewGuid(),
        };

    private static CurrentEmployeeAuthorizationContext CeoContext(Guid ceoId) =>
        new(
            ceoId,
            "Active",
            null,
            [new ActiveRoleGrant(EmploymentPortalRoleCodes.ChiefExecutiveOfficer, null)],
            ImmutableArray<ActiveOrganizationalGroup>.Empty);

    [Fact]
    public async Task Revoke_department_after_snapshot_has_null_department_id()
    {
        var caller = await SeedCeoCallerAsync();
        Guid targetId;
        Guid rowVersion;
        var now = DateTimeOffset.UtcNow;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            targetId = Guid.NewGuid();
            setup.Employees.Add(new Employee
            {
                Id = targetId,
                EmployeeNumber = $"ADM-{Guid.NewGuid():N}"[..16],
                DisplayName = "Admin With Department",
                WorkEmail = $"{Guid.NewGuid():N}@example.test",
                EmploymentStatus = EmploymentStatus.Active,
                HiredAt = now,
                ActivatedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
                RowVersion = Guid.NewGuid(),
            });
            setup.EmployeeJobAssignments.Add(new EmployeeJobAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = targetId,
                JobTitle = "Administrator",
                StartedAt = now,
                ChangeReason = "Seed",
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = now,
            });
            setup.EmployeeDepartmentMemberships.Add(new EmployeeDepartmentMembership
            {
                Id = Guid.NewGuid(),
                EmployeeId = targetId,
                DepartmentId = FoundationReferenceData.Departments.ItSolutionsId,
                StartedAt = now,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = now,
            });
            setup.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = targetId,
                RoleId = FoundationReferenceData.Roles.AdministrationId,
                StartedAt = now,
                AssignedByEmployeeId = caller.EmployeeId,
                CreatedAt = now,
            });
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            rowVersion = await setup.Employees.AsNoTracking()
                .Where(item => item.Id == targetId)
                .Select(item => item.RowVersion)
                .SingleAsync(TestContext.Current.CancellationToken);
        }

        var correlationId = Guid.NewGuid();
        await using (var revokeDb = _testDatabase.CreateDbContext())
        {
            var revoked = Assert.IsType<EmploymentPortalMutationResult.Success>(
                await CreateCommands(revokeDb).RevokeDepartmentAsync(
                    caller,
                    targetId,
                    new EmploymentPortalLifecycleDocument(rowVersion, "Revoke department snapshot proof"),
                    correlationId,
                    TestContext.Current.CancellationToken));

            Assert.Null(revoked.Employee.CurrentDepartment);
            Assert.False(
                await revokeDb.EmployeeDepartmentMemberships.AnyAsync(
                    item => item.EmployeeId == targetId && item.EndedAt == null,
                    TestContext.Current.CancellationToken));

            var changeSet = await revokeDb.EmploymentChangeSets.AsNoTracking()
                .SingleAsync(
                    item => item.CorrelationId == correlationId,
                    TestContext.Current.CancellationToken);
            Assert.Equal(EmploymentPortalOperationTypes.RevokeDepartment, changeSet.OperationType);

            using var before = System.Text.Json.JsonDocument.Parse(changeSet.BeforeSnapshot);
            using var after = System.Text.Json.JsonDocument.Parse(changeSet.AfterSnapshot);
            Assert.Equal(
                FoundationReferenceData.Departments.ItSolutionsId.ToString("D"),
                before.RootElement.GetProperty("department_id").GetString());
            Assert.True(
                !after.RootElement.TryGetProperty("department_id", out var afterDepartment)
                || afterDepartment.ValueKind is System.Text.Json.JsonValueKind.Null);
            rowVersion = revoked.Employee.RowVersion;
        }

        await using var replayDb = _testDatabase.CreateDbContext();
        var changeSetsBeforeReplay = await replayDb.EmploymentChangeSets.CountAsync(
            item => item.TargetEmployeeId == targetId,
            TestContext.Current.CancellationToken);
        Assert.IsType<EmploymentPortalMutationResult.Success>(
            await CreateCommands(replayDb).RevokeDepartmentAsync(
                caller,
                targetId,
                new EmploymentPortalLifecycleDocument(rowVersion, "Revoke department snapshot proof"),
                correlationId,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            changeSetsBeforeReplay,
            await replayDb.EmploymentChangeSets.CountAsync(
                item => item.TargetEmployeeId == targetId,
                TestContext.Current.CancellationToken));
    }

    private static DatabaseEmploymentPortalCommandService CreateCommands(
        InternalSystemDbContext database,
        IOrganizationalGroupMembershipCommandService? committeeMemberships = null) =>
        new(
            database,
            new SharedAuditEventWriter(database),
            new DatabaseEmployeeIdentityLinkQueryService(database),
            committeeMemberships ?? new DatabaseOrganizationalGroupMembershipCommandService(database),
            new DatabaseEmployeeProfileProvisioningService(database),
            TimeProvider.System);

    private static async Task AssertCheckViolationAsync(
        InternalSystemDbContext database,
        string sql,
        string constraintName)
    {
        await using var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var ex = await Assert.ThrowsAsync<PostgresException>(
            async () => await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        Assert.Equal(constraintName, ex.ConstraintName);
    }

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                return postgres;
            }
        }

        return null;
    }
}
