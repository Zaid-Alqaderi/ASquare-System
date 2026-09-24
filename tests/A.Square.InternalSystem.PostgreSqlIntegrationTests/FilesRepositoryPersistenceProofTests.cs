using System.Security.Cryptography;
using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Organization.Domain;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class FilesRepositoryPersistenceProofTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private const string FilesMigrationId = "20260920151313_AddFilesRepository";
    private const string SevenMigrationId = "20260920005925_AddTaskManagement";
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Migration_eight_creates_files_tables_constraints_indexes_and_deferred_fks()
    {
        await using var database = _testDatabase.CreateDbContext();
        var migrations = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        MigrationHistoryAssert.AppliedThrough(database, migrations);

        Assert.Equal(
            [
                "repository_file_access_audit_events",
                "repository_file_versions",
                "repository_files",
                "stored_file_objects",
            ],
            await ReadTextColumnAsync(
                database,
                """
                SELECT table_name
                FROM information_schema.tables
                WHERE table_schema = 'internal'
                  AND table_name IN (
                    'stored_file_objects',
                    'repository_files',
                    'repository_file_versions',
                    'repository_file_access_audit_events')
                ORDER BY table_name
                """));

        var constraints = await ReadTextColumnAsync(
            database,
            """
            SELECT c.conname
            FROM pg_constraint c
            JOIN pg_namespace n ON n.oid = c.connamespace
            JOIN pg_class r ON r.oid = c.conrelid
            WHERE n.nspname = 'internal'
              AND r.relname IN (
                'stored_file_objects',
                'repository_files',
                'repository_file_versions',
                'repository_file_access_audit_events')
            ORDER BY c.conname
            """);
        Assert.Contains("pk_stored_file_objects", constraints);
        Assert.Contains("pk_repository_files", constraints);
        Assert.Contains("pk_repository_file_versions", constraints);
        Assert.Contains("pk_repository_file_access_audit_events", constraints);
        Assert.Contains("fk_repository_files_current_version", constraints);
        Assert.Contains("fk_repository_file_versions_file", constraints);
        Assert.Contains("fk_repository_file_versions_stored_object", constraints);
        Assert.Contains("ck_stored_file_objects_size_bytes", constraints);
        Assert.Contains("ck_repository_files_archive_pair", constraints);
        Assert.Contains("ck_repository_file_access_audit_outcome", constraints);
        Assert.Contains("ak_repository_file_versions_file_id", constraints);

        var indexes = await ReadTextColumnAsync(
            database,
            """
            SELECT indexname
            FROM pg_indexes
            WHERE schemaname = 'internal'
              AND tablename IN (
                'stored_file_objects',
                'repository_files',
                'repository_file_versions',
                'repository_file_access_audit_events')
            ORDER BY indexname
            """);
        Assert.Contains("ux_repository_file_versions_number", indexes);
        Assert.Contains("ux_repository_file_versions_stored_object", indexes);
        Assert.Contains("ak_repository_file_versions_file_id", indexes);
        Assert.Contains("ix_stored_file_objects_sha256_hash", indexes);
        Assert.Contains("ix_repository_files_archived_at_updated_at", indexes);
        Assert.Contains("ix_repository_files_owner_archived_at", indexes);
        Assert.Contains("ix_repository_files_archived_by_employee_id", indexes);
        Assert.Contains("ix_repository_file_versions_file_uploaded_at", indexes);
        Assert.Contains("ix_repository_file_versions_uploaded_by_employee_id", indexes);
        Assert.Contains("ix_repository_file_access_audit_file_accessed_at", indexes);
        Assert.Contains("ix_repository_file_access_audit_actor_accessed_at", indexes);
        Assert.Contains("ix_repository_file_access_audit_version_id", indexes);
        Assert.DoesNotContain("ix_repository_files_id_current_version_id", indexes);
    }

    [Fact]
    public async Task Upgrade_from_seven_migrations_applies_files_repository()
    {
        await using var upgradeDatabase = await fixture.CreateTestDatabaseAsync(
            SevenMigrationId,
            TestContext.Current.CancellationToken);
        await using (var before = upgradeDatabase.CreateDbContext())
        {
            MigrationHistoryAssert.AppliedThrough(
                before,
                await before.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken),
                SevenMigrationId);
            Assert.False(await TableExistsAsync(before, "repository_files"));
            // Chat storage foundation (earlier in the chain) already created a narrower stored_file_objects;
            // AddFilesRepository rebuilds it, so before the upgrade it exists with the pre-rebuild size check.
            Assert.True(await TableExistsAsync(before, "stored_file_objects"));
            var storedFileConstraintsBefore = await ReadStoredFileObjectConstraintsAsync(before);
            Assert.Contains("ck_stored_file_objects_size", storedFileConstraintsBefore);
            Assert.DoesNotContain("ck_stored_file_objects_size_bytes", storedFileConstraintsBefore);
        }

        await upgradeDatabase.MigrateToAsync(null, TestContext.Current.CancellationToken);
        await using var after = upgradeDatabase.CreateDbContext();
        MigrationHistoryAssert.AppliedThrough(
            after,
            await after.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        Assert.True(await TableExistsAsync(after, "repository_files"));
        Assert.True(await TableExistsAsync(after, "repository_file_versions"));
        Assert.True(await TableExistsAsync(after, "repository_file_access_audit_events"));
        Assert.True(await TableExistsAsync(after, "stored_file_objects"));
        var storedFileConstraintsAfter = await ReadStoredFileObjectConstraintsAsync(after);
        Assert.Contains("ck_stored_file_objects_size_bytes", storedFileConstraintsAfter);
        Assert.DoesNotContain("ck_stored_file_objects_size", storedFileConstraintsAfter);
    }

    [Fact]
    public async Task Historical_migrations_one_through_seven_remain_byte_identical_to_head()
    {
        var root = FindRepositoryRoot();
        var migrationsDir = Path.Combine(
            root,
            "src",
            "Infrastructure",
            "A.Square.InternalSystem.Persistence",
            "Migrations");
        string[] historical =
        [
            "20260903050237_InitialInternalFoundation.cs",
            "20260903050237_InitialInternalFoundation.Designer.cs",
            "20260908212048_AddSharedAuditFoundation.cs",
            "20260908212048_AddSharedAuditFoundation.Designer.cs",
            "20260908212823_AddEmployeeProfiles.cs",
            "20260908212823_AddEmployeeProfiles.Designer.cs",
            "20260909194410_AddCalendarEntries.cs",
            "20260909194410_AddCalendarEntries.Designer.cs",
            "20260910165614_AddMeetingDetails.cs",
            "20260910165614_AddMeetingDetails.Designer.cs",
            "20260918202831_AddVendorDirectory.cs",
            "20260918202831_AddVendorDirectory.Designer.cs",
            "20260920005925_AddTaskManagement.cs",
            "20260920005925_AddTaskManagement.Designer.cs",
        ];

        foreach (var fileName in historical)
        {
            var path = Path.Combine(migrationsDir, fileName);
            var working = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
            var head = await ReadGitBlobAsync(root, $"666f0d2bcf81b41355eda25dfa4d0eca4808027c:src/Infrastructure/A.Square.InternalSystem.Persistence/Migrations/{fileName}");
            Assert.Equal(Convert.ToHexString(SHA256.HashData(head)), Convert.ToHexString(SHA256.HashData(working)));
        }
    }

    [Fact]
    public async Task Version_uniqueness_stored_object_one_to_one_archive_pair_and_hash_checks_are_enforced()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Files Constraint Owner");
        var now = DateTimeOffset.UtcNow;
        var fileId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var storedObjectId = Guid.NewGuid();
        var hash = new string('a', 64);

        database.StoredFileObjects.Add(new StoredFileObject(
            storedObjectId,
            "internal-files",
            $"repository/{fileId:D}/{versionId:D}",
            "application/pdf",
            12,
            hash,
            FileScanStatuses.Clean,
            now,
            now));
        database.RepositoryFileVersions.Add(new RepositoryFileVersion(
            versionId,
            fileId,
            1,
            storedObjectId,
            "policy.pdf",
            owner.Id,
            now));
        database.RepositoryFiles.Add(new RepositoryFile(
            fileId,
            "policy.pdf",
            null,
            owner.Id,
            versionId,
            now,
            Guid.NewGuid()));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        var secondStoredObjectId = Guid.NewGuid();
        var secondKey = $"repository/{fileId:D}/{Guid.NewGuid():D}";
        var secondHash = new string('d', 64);
#pragma warning disable EF1002
        await database.Database.ExecuteSqlRawAsync(
            $"""
             INSERT INTO internal.stored_file_objects
               (id, blob_container, blob_key, content_type, size_bytes, sha256_hash, scan_status, scanned_at, created_at)
             VALUES
               ('{secondStoredObjectId}', 'internal-files', '{secondKey}',
                'application/pdf', 12, '{secondHash}', 'Clean', now(), now())
             """,
            TestContext.Current.CancellationToken);
#pragma warning restore EF1002

        await AssertUniqueViolationAsync(
            database,
            $"""
             INSERT INTO internal.repository_file_versions
               (id, repository_file_id, version_number, stored_file_object_id, original_file_name, uploaded_by_employee_id, uploaded_at)
             VALUES
               ('{Guid.NewGuid()}', '{fileId}', 1, '{secondStoredObjectId}', 'dup.pdf', '{owner.Id}', now())
             """);

        await AssertCheckViolationAsync(
            database,
            $"UPDATE internal.repository_files SET archived_at = now(), updated_at = now() WHERE id = '{fileId}'",
            "ck_repository_files_archive_pair");

        await AssertCheckViolationAsync(
            database,
            $"UPDATE internal.stored_file_objects SET sha256_hash = 'not-a-hash' WHERE id = '{storedObjectId}'",
            "ck_stored_file_objects_sha256");

        await AssertCheckViolationAsync(
            database,
            $"UPDATE internal.stored_file_objects SET size_bytes = 0 WHERE id = '{storedObjectId}'",
            "ck_stored_file_objects_size_bytes");

        await AssertUniqueViolationAsync(
            database,
            $"""
             INSERT INTO internal.repository_file_versions
               (id, repository_file_id, version_number, stored_file_object_id, original_file_name, uploaded_by_employee_id, uploaded_at)
             VALUES
               ('{Guid.NewGuid()}', '{fileId}', 2, '{storedObjectId}', 'reuse.pdf', '{owner.Id}', now())
             """);

        await AssertCheckViolationAsync(
            database,
            $"""
             INSERT INTO internal.repository_file_access_audit_events
               (id, repository_file_id, repository_file_version_id, actor_employee_id, outcome, correlation_id, accessed_at)
             VALUES
               ('{Guid.NewGuid()}', '{fileId}', '{versionId}', '{owner.Id}', 'Nope', '{Guid.NewGuid()}', now())
             """,
            "ck_repository_file_access_audit_outcome");
    }

    [Fact]
    public async Task Versions_and_access_audit_are_append_only_and_uuid_concurrency_rotates()
    {
        await using var database = _testDatabase.CreateDbContext();
        var owner = await SeedEmployeeAsync(database, "Files Immutable Owner");
        var now = DateTimeOffset.UtcNow;
        var fileId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var storedObjectId = Guid.NewGuid();

        database.StoredFileObjects.Add(new StoredFileObject(
            storedObjectId,
            "internal-files",
            $"repository/{fileId:D}/{versionId:D}",
            "text/plain",
            5,
            new string('b', 64),
            FileScanStatuses.Clean,
            now,
            now));
        database.RepositoryFileVersions.Add(new RepositoryFileVersion(
            versionId,
            fileId,
            1,
            storedObjectId,
            "notes.txt",
            owner.Id,
            now));
        var file = new RepositoryFile(fileId, "notes.txt", null, owner.Id, versionId, now, Guid.NewGuid());
        database.RepositoryFiles.Add(file);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var originalToken = file.RowVersion;

        file.Rename("Renamed", "desc", now.AddMinutes(1));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.NotEqual(originalToken, file.RowVersion);

        var trackedVersion = await database.RepositoryFileVersions.SingleAsync(
            item => item.Id == versionId,
            TestContext.Current.CancellationToken);
        database.Entry(trackedVersion).State = EntityState.Modified;
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
        database.ChangeTracker.Clear();

        database.RepositoryFileAccessAuditEvents.Add(new RepositoryFileAccessAuditEvent(
            Guid.NewGuid(),
            fileId,
            versionId,
            owner.Id,
            FileAccessAuditOutcomes.Succeeded,
            Guid.NewGuid(),
            now));
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        var audit = await database.RepositoryFileAccessAuditEvents.SingleAsync(TestContext.Current.CancellationToken);
        database.Entry(audit).State = EntityState.Modified;
        await Assert.ThrowsAsync<InvalidOperationException>(() => database.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Shared_audit_files_repository_validator_accepts_safe_snapshots_and_rejects_sensitive_keys()
    {
        await using var database = _testDatabase.CreateDbContext();
        var writer = new SharedAuditEventWriter(database);
        var owner = await SeedEmployeeAsync(database, "Files Audit Owner");
        var now = DateTimeOffset.UtcNow;
        var fileId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var storedObjectId = Guid.NewGuid();
        var stored = new StoredFileObject(
            storedObjectId,
            "internal-files",
            $"repository/{fileId:D}/{versionId:D}",
            "application/pdf",
            20,
            new string('c', 64),
            FileScanStatuses.Clean,
            now,
            now);
        var version = new RepositoryFileVersion(versionId, fileId, 1, storedObjectId, "safe.pdf", owner.Id, now);
        var file = new RepositoryFile(fileId, "safe.pdf", null, owner.Id, versionId, now, Guid.NewGuid());
        using var after = FilesRepositoryAuditSnapshots.BuildSafeFileSnapshot(file, version, stored);

        await writer.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                owner.Id,
                FilesRepositoryAuditCodes.ModuleCode,
                FilesRepositoryAuditCodes.FileUploaded,
                FilesRepositoryAuditCodes.ResourceType,
                fileId,
                SharedAuditOutcomes.Succeeded,
                BeforeSnapshot: null,
                after,
                FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                now),
            TestContext.Current.CancellationToken);
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        using var poisoned = System.Text.Json.JsonDocument.Parse(
            """{"id":"00000000-0000-0000-0000-000000000001","display_name":"Secret"}""");
        await Assert.ThrowsAsync<ArgumentException>(() =>
            writer.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    owner.Id,
                    FilesRepositoryAuditCodes.ModuleCode,
                    FilesRepositoryAuditCodes.FileUploaded,
                    FilesRepositoryAuditCodes.ResourceType,
                    fileId,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    poisoned,
                    FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                    now),
                TestContext.Current.CancellationToken));
    }

    private static async Task<Employee> SeedEmployeeAsync(InternalSystemDbContext database, string displayName)
    {
        var now = DateTimeOffset.UtcNow;
        var employee = new Employee
        {
            Id = Guid.NewGuid(),
            EmployeeNumber = Guid.NewGuid().ToString("N")[..8],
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
        return employee;
    }

    private static Task<IReadOnlyList<string>> ReadStoredFileObjectConstraintsAsync(InternalSystemDbContext database) =>
        ReadTextColumnAsync(
            database,
            """
            SELECT c.conname
            FROM pg_constraint c
            JOIN pg_namespace n ON n.oid = c.connamespace
            JOIN pg_class r ON r.oid = c.conrelid
            WHERE n.nspname = 'internal' AND r.relname = 'stored_file_objects'
            ORDER BY c.conname
            """);

    private static async Task<bool> TableExistsAsync(InternalSystemDbContext database, string tableName)
    {
        var names = await ReadTextColumnAsync(
            database,
            $"""
             SELECT table_name
             FROM information_schema.tables
             WHERE table_schema = 'internal' AND table_name = '{tableName}'
             """);
        return names.Count == 1;
    }

    private static async Task AssertCheckViolationAsync(
        InternalSystemDbContext database,
        string sql,
        string constraintName)
    {
#pragma warning disable EF1002
        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => database.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken));
#pragma warning restore EF1002
        Assert.Equal(PostgresErrorCodes.CheckViolation, exception.SqlState);
        Assert.Equal(constraintName, exception.ConstraintName);
    }

    private static async Task AssertUniqueViolationAsync(InternalSystemDbContext database, string sql)
    {
#pragma warning disable EF1002
        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => database.Database.ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken));
#pragma warning restore EF1002
        Assert.Equal(PostgresErrorCodes.UniqueViolation, exception.SqlState);
    }

    private static async Task<IReadOnlyList<string>> ReadTextColumnAsync(InternalSystemDbContext database, string sql)
    {
        var connection = database.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        var results = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            results.Add(reader.GetString(0));
        }

        return results;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "A.Square.InternalSystem.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    private static async Task<byte[]> ReadGitBlobAsync(string root, string spec)
    {
        var start = new System.Diagnostics.ProcessStartInfo
        {
            FileName = "git",
            Arguments = $"show {spec}",
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = System.Diagnostics.Process.Start(start)
            ?? throw new InvalidOperationException("Failed to start git.");
        await using var memory = new MemoryStream();
        await process.StandardOutput.BaseStream.CopyToAsync(memory, TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, process.ExitCode);
        return memory.ToArray();
    }
}
