using System.Collections.Immutable;
using System.Data.Common;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.VendorDirectory.Application;
using A.Square.InternalSystem.VendorDirectory.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class VendorDirectoryPersistenceProofTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string VendorMigrationId = "20260924232829_AddVendorDirectory";
    private const string TaskMigrationId = "20260924232823_AddTaskManagement";
    private const string FilesMigrationId = "20260924232840_AddFilesRepository";
    private const string FiveMigrationId = "20260924232818_AddMeetingDetails";
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Migration_creates_four_tables_and_only_ratified_indexes_and_constraints()
    {
        await using var database = _testDatabase.CreateDbContext();
        var migrations = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        MigrationHistoryAssert.AppliedThrough(database, migrations);

        Assert.Equal(
            ["vendor_contacts", "vendor_links", "vendor_service_offerings", "vendors"],
            await ReadTextColumnAsync(
                database,
                """
                SELECT table_name
                FROM information_schema.tables
                WHERE table_schema = 'internal' AND table_name LIKE 'vendor%'
                ORDER BY table_name
                """));

        Assert.Equal(
            [
                "ix_vendor_contacts_active_vendor_id",
                "ix_vendor_links_active_vendor_id",
                "ix_vendor_service_offerings_active_vendor_id",
                "ix_vendors_archived_at",
                "ix_vendors_status_category_display_name",
                "pk_vendor_contacts",
                "pk_vendor_links",
                "pk_vendor_service_offerings",
                "pk_vendors",
                "ux_vendor_contacts_primary_per_vendor",
            ],
            await ReadTextColumnAsync(
                database,
                """
                SELECT indexname
                FROM pg_indexes
                WHERE schemaname = 'internal' AND tablename LIKE 'vendor%'
                ORDER BY indexname
                """));

        Assert.Equal(
            [
                "ck_vendor_contacts_full_name_nonempty",
                "ck_vendor_contacts_timestamp_chronology",
                "ck_vendor_links_https_url",
                "ck_vendor_links_link_type_nonempty",
                "ck_vendor_service_offerings_service_name_nonempty",
                "ck_vendors_archive_pair",
                "ck_vendors_category_nonempty",
                "ck_vendors_display_name_nonempty",
                "ck_vendors_status",
                "ck_vendors_timestamp_chronology",
                "fk_vendor_contacts_vendor",
                "fk_vendor_links_vendor",
                "fk_vendor_service_offerings_vendor",
                "fk_vendors_archived_by",
                "fk_vendors_created_by",
                "pk_vendor_contacts",
                "pk_vendor_links",
                "pk_vendor_service_offerings",
                "pk_vendors",
            ],
            await ReadTextColumnAsync(
                database,
                """
                SELECT c.conname
                FROM pg_constraint c
                JOIN pg_namespace n ON n.oid = c.connamespace
                JOIN pg_class r ON r.oid = c.conrelid
                WHERE n.nspname = 'internal' AND r.relname LIKE 'vendor%'
                ORDER BY c.conname
                """));
    }

    [Fact]
    public async Task Primary_contact_uniqueness_is_filtered_to_active_primary_rows()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = await SeedEmployeeAsync(database, "Vendor Primary Employee");
        var vendor = NewVendor(employee.Id, "Primary Vendor");
        var firstPrimary = NewContact(vendor.Id, "First Primary", isPrimary: true);
        database.AddRange(vendor, firstPrimary);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.VendorContacts.Add(NewContact(vendor.Id, "Non Primary", isPrimary: false));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        database.VendorContacts.Add(NewContact(vendor.Id, "Second Primary", isPrimary: true));
        var duplicate = await Assert.ThrowsAsync<DbUpdateException>(
            () => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        Assert.Equal("ux_vendor_contacts_primary_per_vendor", FindPostgresException(duplicate)?.ConstraintName);
        database.ChangeTracker.Clear();

        firstPrimary = await database.VendorContacts.SingleAsync(
            item => item.Id == firstPrimary.Id,
            TestContext.Current.CancellationToken);
        firstPrimary.SoftRemove(DateTimeOffset.UtcNow);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        database.VendorContacts.Add(NewContact(vendor.Id, "Replacement Primary", isPrimary: true));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(
            3,
            await database.VendorContacts.CountAsync(
                item => item.VendorId == vendor.Id,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Full_reconciliation_soft_removes_children_and_hard_delete_is_prohibited()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = await SeedEmployeeAsync(database, "Vendor History CEO", FoundationReferenceData.Roles.CeoId);
        var vendor = NewVendor(employee.Id, "History Vendor");
        var contact = NewContact(vendor.Id, "Historical Contact", isPrimary: true);
        var offering = new VendorServiceOffering(Guid.NewGuid(), vendor.Id, "Historical Offering", null, DateTimeOffset.UtcNow);
        var link = new VendorLink(Guid.NewGuid(), vendor.Id, "Website", "https://example.test/", DateTimeOffset.UtcNow);
        database.AddRange(vendor, contact, offering, link);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var commands = new DatabaseVendorDirectoryCommandService(
            database,
            new SharedAuditEventWriter(database),
            TimeProvider.System);
        var result = await commands.UpdateAsync(
            CeoContext(employee.Id),
            vendor.Id,
            new VendorUpdateDocument(
                vendor.RowVersion,
                vendor.DisplayName,
                vendor.Category,
                vendor.Description,
                vendor.Address,
                vendor.InternalNotes,
                vendor.Status,
                [],
                [],
                []),
            TestContext.Current.CancellationToken);
        Assert.IsType<VendorUpdateResult.Success>(result);
        database.ChangeTracker.Clear();

        Assert.NotNull((await database.VendorContacts.SingleAsync(
            item => item.Id == contact.Id,
            TestContext.Current.CancellationToken)).RemovedAt);
        Assert.NotNull((await database.VendorServiceOfferings.SingleAsync(
            item => item.Id == offering.Id,
            TestContext.Current.CancellationToken)).RemovedAt);
        Assert.NotNull((await database.VendorLinks.SingleAsync(
            item => item.Id == link.Id,
            TestContext.Current.CancellationToken)).RemovedAt);

        var hardDelete = await Assert.ThrowsAsync<PostgresException>(
            () => database.Database.ExecuteSqlInterpolatedAsync(
                $"DELETE FROM internal.vendors WHERE id = {vendor.Id}",
                TestContext.Current.CancellationToken));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, hardDelete.SqlState);
        Assert.True(await database.Vendors.AnyAsync(
            item => item.Id == vendor.Id,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Status_and_archive_pair_checks_are_database_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var employee = await SeedEmployeeAsync(database, "Vendor Constraint Employee");
        var vendor = NewVendor(employee.Id, "Constraint Vendor");
        database.Vendors.Add(vendor);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        await AssertCheckViolationAsync(
            database,
            $"UPDATE internal.vendors SET status = 'Archived' WHERE id = '{vendor.Id}'",
            "ck_vendors_status");
        await AssertCheckViolationAsync(
            database,
            $"UPDATE internal.vendors SET archived_at = now(), updated_at = now() WHERE id = '{vendor.Id}'",
            "ck_vendors_archive_pair");
        await AssertCheckViolationAsync(
            database,
            $"UPDATE internal.vendors SET archived_by_employee_id = '{employee.Id}' WHERE id = '{vendor.Id}'",
            "ck_vendors_archive_pair");
    }

    [Fact]
    public async Task Upgrade_from_five_migrations_preserves_existing_data()
    {
        await using var upgradeDatabase = await fixture.CreateTestDatabaseAsync(
            FiveMigrationId,
            TestContext.Current.CancellationToken);
        Guid employeeId;
        await using (var before = upgradeDatabase.CreateDbContext())
        {
            var employee = NewEmployee("Pre Vendor Employee");
            await PostgreSqlUpgradePathTestHelpers.InsertEmployeeForOldSchemaAsync(
                before,
                employee,
                TestContext.Current.CancellationToken);
            employeeId = employee.Id;
            MigrationHistoryAssert.AppliedThrough(
                before,
                await before.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken),
                FiveMigrationId);
            Assert.False(await TableExistsAsync(before, "vendors"));
        }

        await upgradeDatabase.MigrateToAsync(null, TestContext.Current.CancellationToken);
        await using var after = upgradeDatabase.CreateDbContext();
        MigrationHistoryAssert.AppliedThrough(
            after,
            await after.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        Assert.True(await after.Employees.AnyAsync(
            item => item.Id == employeeId,
            TestContext.Current.CancellationToken));
        Assert.True(await TableExistsAsync(after, "vendors"));
        Assert.True(await TableExistsAsync(after, "vendor_contacts"));
        Assert.True(await TableExistsAsync(after, "vendor_service_offerings"));
        Assert.True(await TableExistsAsync(after, "vendor_links"));
    }

    [Fact]
    public async Task Current_row_version_after_reload_succeeds_and_rotates_once()
    {
        Guid employeeId;
        Guid vendorId;
        Guid currentVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var employee = await SeedEmployeeAsync(setup, "Vendor Current Token CEO", FoundationReferenceData.Roles.CeoId);
            employeeId = employee.Id;
            var created = await new DatabaseVendorDirectoryCommandService(
                    setup,
                    new SharedAuditEventWriter(setup),
                    TimeProvider.System)
                .CreateAsync(
                    CeoContext(employee.Id),
                    new VendorCreateDocument(
                        "Current Token Vendor",
                        "Category",
                        "Description",
                        "Address",
                        "Notes",
                        VendorStatuses.Active,
                        [
                            new VendorContactInput(
                                null,
                                "Primary Contact",
                                "Manager",
                                "contact@example.test",
                                "+966500000000",
                                true),
                        ],
                        [new VendorServiceOfferingInput(null, "Catering", "Private")],
                        [new VendorLinkInput(null, "Website", "https://example.test/vendor")]),
                    TestContext.Current.CancellationToken);
            var createdSuccess = Assert.IsType<VendorCreateResult.Success>(created);
            vendorId = createdSuccess.Vendor.Id;
            currentVersion = createdSuccess.Vendor.RowVersion;
        }

        Guid dbVersion;
        Guid contactId;
        await using (var read = _testDatabase.CreateDbContext())
        {
            dbVersion = await read.Vendors
                .AsNoTracking()
                .Where(item => item.Id == vendorId)
                .Select(item => item.RowVersion)
                .SingleAsync(TestContext.Current.CancellationToken);
            contactId = await read.VendorContacts
                .AsNoTracking()
                .Where(item => item.VendorId == vendorId && item.RemovedAt == null)
                .Select(item => item.Id)
                .SingleAsync(TestContext.Current.CancellationToken);
        }

        Assert.Equal(currentVersion, dbVersion);

        await using var updateDatabase = _testDatabase.CreateDbContext();
        var commands = new DatabaseVendorDirectoryCommandService(
            updateDatabase,
            new SharedAuditEventWriter(updateDatabase),
            TimeProvider.System);
        var result = await commands.UpdateAsync(
            CeoContext(employeeId),
            vendorId,
            new VendorUpdateDocument(
                dbVersion,
                "Updated Current Token Vendor",
                "Category",
                "Description",
                "Address",
                "Notes",
                VendorStatuses.Active,
                [
                    new VendorContactInput(
                        contactId,
                        "Updated Contact",
                        "Director",
                        "updated@example.test",
                        "+966500000001",
                        true),
                ],
                [],
                []),
            TestContext.Current.CancellationToken);

        var success = Assert.IsType<VendorUpdateResult.Success>(result);
        Assert.NotEqual(dbVersion, success.Vendor.RowVersion);
        Assert.Equal("Updated Current Token Vendor", success.Vendor.DisplayName);

        await using var verify = _testDatabase.CreateDbContext();
        var stored = await verify.Vendors.AsNoTracking()
            .SingleAsync(item => item.Id == vendorId, TestContext.Current.CancellationToken);
        Assert.Equal(success.Vendor.RowVersion, stored.RowVersion);
        Assert.Equal(
            1,
            await verify.SharedAuditEvents.CountAsync(
                item => item.ResourceId == vendorId && item.ActionCode == VendorDirectoryAuditCodes.VendorUpdated,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            0,
            await verify.VendorServiceOfferings.CountAsync(
                item => item.VendorId == vendorId && item.RemovedAt == null,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Denied_update_does_not_rotate_row_version_or_append_success_audit()
    {
        Guid employeeId;
        Guid vendorId;
        Guid originalVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var employee = await SeedEmployeeAsync(setup, "Vendor Deny Token Employee");
            employeeId = employee.Id;
            var vendor = NewVendor(employee.Id, "Deny Token Vendor");
            setup.Vendors.Add(vendor);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            vendorId = vendor.Id;
            originalVersion = vendor.RowVersion;
        }

        await using var denyDatabase = _testDatabase.CreateDbContext();
        var denied = await new DatabaseVendorDirectoryCommandService(
                denyDatabase,
                new SharedAuditEventWriter(denyDatabase),
                TimeProvider.System)
            .UpdateAsync(
                new CurrentEmployeeAuthorizationContext(
                    employeeId,
                    "Active",
                    VendorDirectoryKnownIds.EventsDepartmentId,
                    ImmutableArray<ActiveRoleGrant>.Empty,
                    ImmutableArray<ActiveOrganizationalGroup>.Empty),
                vendorId,
                new VendorUpdateDocument(
                    originalVersion,
                    "Denied Update",
                    "Category",
                    null,
                    null,
                    null,
                    VendorStatuses.Active,
                    [],
                    [],
                    []),
                TestContext.Current.CancellationToken);
        Assert.IsType<VendorUpdateResult.Denied>(denied);

        await using var verify = _testDatabase.CreateDbContext();
        var stored = await verify.Vendors.AsNoTracking()
            .SingleAsync(item => item.Id == vendorId, TestContext.Current.CancellationToken);
        Assert.Equal(originalVersion, stored.RowVersion);
        Assert.Equal("Deny Token Vendor", stored.DisplayName);
        Assert.Equal(
            0,
            await verify.SharedAuditEvents.CountAsync(
                item => item.ResourceId == vendorId && item.ActionCode == VendorDirectoryAuditCodes.VendorUpdated,
                TestContext.Current.CancellationToken));
        Assert.Equal(
            1,
            await verify.SharedAuditEvents.CountAsync(
                item => item.ResourceId == vendorId && item.ActionCode == VendorDirectoryAuditCodes.VendorManageDenied,
                TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Stale_concurrency_rolls_back_vendor_children_and_success_audit_atomically()
    {
        Guid employeeId;
        Guid vendorId;
        Guid contactId;
        Guid originalVersion;
        await using (var setup = _testDatabase.CreateDbContext())
        {
            var employee = await SeedEmployeeAsync(setup, "Vendor Concurrency CEO", FoundationReferenceData.Roles.CeoId);
            employeeId = employee.Id;
            var vendor = NewVendor(employee.Id, "Original Vendor");
            var contact = NewContact(vendor.Id, "Original Contact", isPrimary: true);
            vendorId = vendor.Id;
            contactId = contact.Id;
            setup.AddRange(vendor, contact);
            await setup.SaveChangesAsync(TestContext.Current.CancellationToken);
            originalVersion = vendor.RowVersion;
        }

        await using var staleDatabase = _testDatabase.CreateDbContext();
        _ = await staleDatabase.Vendors
            .Include(item => item.Contacts)
            .Include(item => item.ServiceOfferings)
            .Include(item => item.Links)
            .SingleAsync(item => item.Id == vendorId, TestContext.Current.CancellationToken);

        await using (var winnerDatabase = _testDatabase.CreateDbContext())
        {
            var winner = new DatabaseVendorDirectoryCommandService(
                winnerDatabase,
                new SharedAuditEventWriter(winnerDatabase),
                TimeProvider.System);
            var result = await winner.UpdateAsync(
                CeoContext(employeeId),
                vendorId,
                UpdateDocument(originalVersion, contactId, "Winner Vendor", "Winner Contact"),
                TestContext.Current.CancellationToken);
            Assert.IsType<VendorUpdateResult.Success>(result);
        }

        var stale = new DatabaseVendorDirectoryCommandService(
            staleDatabase,
            new SharedAuditEventWriter(staleDatabase),
            TimeProvider.System);
        var staleResult = await stale.UpdateAsync(
            CeoContext(employeeId),
            vendorId,
            UpdateDocument(originalVersion, contactId, "Stale Vendor", "Stale Contact"),
            TestContext.Current.CancellationToken);
        Assert.IsType<VendorUpdateResult.ConcurrencyConflict>(staleResult);

        await using var verify = _testDatabase.CreateDbContext();
        var stored = await verify.Vendors.Include(item => item.Contacts)
            .SingleAsync(item => item.Id == vendorId, TestContext.Current.CancellationToken);
        Assert.Equal("Winner Vendor", stored.DisplayName);
        Assert.Equal("Winner Contact", Assert.Single(stored.Contacts, item => item.RemovedAt == null).FullName);
        Assert.Equal(
            1,
            await verify.SharedAuditEvents.CountAsync(
                item => item.ResourceId == vendorId && item.ActionCode == VendorDirectoryAuditCodes.VendorUpdated,
                TestContext.Current.CancellationToken));
    }

    private static VendorUpdateDocument UpdateDocument(
        Guid version,
        Guid contactId,
        string displayName,
        string contactName) =>
        new(
            version,
            displayName,
            "Category",
            null,
            null,
            null,
            VendorStatuses.Active,
            [new VendorContactInput(contactId, contactName, null, null, null, true)],
            [],
            []);

    private static Vendor NewVendor(Guid employeeId, string name) =>
        new(
            Guid.NewGuid(),
            name,
            "Category",
            null,
            null,
            null,
            VendorStatuses.Active,
            employeeId,
            DateTimeOffset.UtcNow,
            Guid.NewGuid());

    private static VendorContact NewContact(Guid vendorId, string name, bool isPrimary) =>
        new(Guid.NewGuid(), vendorId, name, null, null, null, isPrimary, DateTimeOffset.UtcNow);

    private static CurrentEmployeeAuthorizationContext CeoContext(Guid employeeId) =>
        new(
            employeeId,
            "Active",
            null,
            [new ActiveRoleGrant(RoleCodes.CEO, null)],
            ImmutableArray<ActiveOrganizationalGroup>.Empty);

    private static Employee NewEmployee(string displayName)
    {
        var now = DateTimeOffset.UtcNow;
        return new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N"),
            Username = $"test-{Guid.NewGuid():N}",
            DisplayName = displayName,
            WorkEmail = $"{Guid.NewGuid():N}@example.test",
            EmploymentStatus = EmploymentStatus.Active,
            HiredAt = now,
            ActivatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    private static async Task<Employee> SeedEmployeeAsync(
        InternalSystemDbContext database,
        string displayName,
        Guid? roleId = null)
    {
        var now = DateTimeOffset.UtcNow;
        var employee = NewEmployee(displayName);
        database.Employees.Add(employee);
        if (roleId is Guid role)
        {
            database.EmployeeRoleAssignments.Add(new EmployeeRoleAssignment
            {
                Id = Guid.NewGuid(),
                EmployeeId = employee.Id,
                RoleId = role,
                StartedAt = now,
                AssignedByEmployeeId = employee.Id,
                CreatedAt = now,
            });
        }

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        return employee;
    }

    private static async Task AssertCheckViolationAsync(
        InternalSystemDbContext database,
        string sql,
        string constraintName)
    {
        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => database.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken));
        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal(constraintName, exception.ConstraintName);
    }

    private static PostgresException? FindPostgresException(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            if (current is PostgresException postgres)
            {
                return postgres;
            }
        }

        return null;
    }

    private static async Task<IReadOnlyList<string>> ReadTextColumnAsync(
        InternalSystemDbContext database,
        string sql)
    {
        var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private static async Task<bool> TableExistsAsync(
        InternalSystemDbContext database,
        string tableName)
    {
        var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT EXISTS (SELECT 1 FROM information_schema.tables WHERE table_schema = 'internal' AND table_name = @name)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "name";
        parameter.Value = tableName;
        command.Parameters.Add(parameter);
        return (bool)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
