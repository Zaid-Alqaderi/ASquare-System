using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

/// <summary>
/// Canonical SQLite ledger schema manifest. Existing databases are validated against the
/// complete normalized <c>sqlite_schema</c> object set before any mutation is permitted.
/// </summary>
internal static class SqliteSpoolSchemaManifest
{
    private static readonly Regex WhitespaceCollapse = new(@"\s+", RegexOptions.Compiled);

    internal const string CanonicalDdl = """
        CREATE TABLE IF NOT EXISTS spool_meta (
          id INTEGER PRIMARY KEY CHECK (id = 1),
          schema_version INTEGER NOT NULL,
          application_id INTEGER NOT NULL,
          instance_id TEXT NOT NULL,
          config_fingerprint TEXT NOT NULL,
          max_tracked_spools INTEGER NOT NULL,
          max_tracked_files INTEGER NOT NULL,
          max_tracked_entries INTEGER NOT NULL,
          max_reserved_bytes INTEGER NOT NULL,
          tracked_spool_count INTEGER NOT NULL DEFAULT 0 CHECK (tracked_spool_count >= 0),
          tracked_file_count INTEGER NOT NULL DEFAULT 0 CHECK (tracked_file_count >= 0),
          tracked_entry_count INTEGER NOT NULL DEFAULT 0 CHECK (tracked_entry_count >= 0),
          reserved_bytes INTEGER NOT NULL DEFAULT 0 CHECK (reserved_bytes >= 0),
          created_utc TEXT NOT NULL
        );

        CREATE TABLE IF NOT EXISTS spools (
          spool_id TEXT PRIMARY KEY,
          route_kind TEXT NOT NULL CHECK (route_kind IN ('Career','Service')),
          state TEXT NOT NULL CHECK (state IN ('Reserved','Live','CleanupPending')),
          route_reserved_bytes INTEGER NOT NULL CHECK (route_reserved_bytes > 0),
          max_file_count INTEGER NOT NULL CHECK (max_file_count > 0),
          actual_bytes INTEGER NOT NULL DEFAULT 0 CHECK (actual_bytes >= 0),
          lock_slot INTEGER NOT NULL,
          writer_token TEXT NULL,
          writer_expires_utc TEXT NULL,
          claim_token TEXT NULL,
          claim_expires_utc TEXT NULL,
          row_version INTEGER NOT NULL DEFAULT 1,
          failure_count INTEGER NOT NULL DEFAULT 0 CHECK (failure_count >= 0),
          next_eligible_utc TEXT NULL,
          created_utc TEXT NOT NULL,
          updated_utc TEXT NOT NULL,
          last_activity_utc TEXT NOT NULL,
          CHECK ((writer_token IS NULL) = (writer_expires_utc IS NULL)),
          CHECK ((claim_token IS NULL) = (claim_expires_utc IS NULL)),
          UNIQUE(lock_slot),
          CHECK (lock_slot >= 0)
        );

        CREATE TABLE IF NOT EXISTS spool_files (
          file_id TEXT PRIMARY KEY,
          spool_id TEXT NOT NULL REFERENCES spools(spool_id) ON DELETE RESTRICT,
          ordinal INTEGER NOT NULL CHECK (ordinal >= 0),
          opaque_filename TEXT NOT NULL,
          state TEXT NOT NULL CHECK (state IN ('Reserved','Writing','Closed')),
          reserved_bytes INTEGER NOT NULL DEFAULT 0 CHECK (reserved_bytes >= 0),
          actual_bytes INTEGER NOT NULL DEFAULT 0 CHECK (actual_bytes >= 0),
          created_utc TEXT NOT NULL,
          updated_utc TEXT NOT NULL,
          UNIQUE(spool_id, ordinal),
          UNIQUE(spool_id, opaque_filename)
        );

        CREATE INDEX IF NOT EXISTS ix_spools_cleanup
          ON spools(state, next_eligible_utc, last_activity_utc);
        CREATE INDEX IF NOT EXISTS ix_spool_files_spool ON spool_files(spool_id);

        CREATE TRIGGER IF NOT EXISTS trg_spools_capacity BEFORE INSERT ON spools
        BEGIN
          SELECT RAISE(ABORT, 'spool-capacity')
          FROM spool_meta
          WHERE id = 1
            AND (tracked_spool_count >= max_tracked_spools
              OR tracked_entry_count >= max_tracked_entries
              OR reserved_bytes + NEW.route_reserved_bytes > max_reserved_bytes
              OR NEW.lock_slot >= max_tracked_spools);
        END;

        CREATE TRIGGER IF NOT EXISTS trg_spools_insert AFTER INSERT ON spools
        BEGIN
          SELECT RAISE(ABORT, 'capacity-overflow')
          FROM spool_meta
          WHERE id = 1
            AND (tracked_spool_count >= 2147483647
              OR tracked_entry_count >= 2147483647
              OR reserved_bytes > 9223372036854775807 - NEW.route_reserved_bytes);
          UPDATE spool_meta
          SET tracked_spool_count = tracked_spool_count + 1,
              tracked_entry_count = tracked_entry_count + 1,
              reserved_bytes = reserved_bytes + NEW.route_reserved_bytes
          WHERE id = 1;
        END;

        CREATE TRIGGER IF NOT EXISTS trg_spools_delete AFTER DELETE ON spools
        BEGIN
          SELECT RAISE(ABORT, 'capacity-underflow')
          FROM spool_meta
          WHERE id = 1
            AND (tracked_spool_count < 1
              OR tracked_entry_count < 1
              OR reserved_bytes < OLD.route_reserved_bytes);
          SELECT RAISE(ABORT, 'capacity-overflow')
          FROM spool_meta
          WHERE id = 1
            AND reserved_bytes - OLD.route_reserved_bytes < 0;
          UPDATE spool_meta
          SET tracked_spool_count = tracked_spool_count - 1,
              tracked_entry_count = tracked_entry_count - 1,
              reserved_bytes = reserved_bytes - OLD.route_reserved_bytes
          WHERE id = 1;
        END;

        CREATE TRIGGER IF NOT EXISTS trg_spool_files_capacity BEFORE INSERT ON spool_files
        BEGIN
          SELECT RAISE(ABORT, 'file-capacity')
          FROM spool_meta
          WHERE id = 1
            AND (tracked_file_count >= max_tracked_files
              OR tracked_entry_count >= max_tracked_entries);
          SELECT RAISE(ABORT, 'spool-file-limit')
          FROM spools
          WHERE spool_id = NEW.spool_id
            AND (SELECT COUNT(*) FROM spool_files WHERE spool_id = NEW.spool_id) >= max_file_count;
        END;

        CREATE TRIGGER IF NOT EXISTS trg_spool_files_insert AFTER INSERT ON spool_files
        BEGIN
          SELECT RAISE(ABORT, 'capacity-overflow')
          FROM spool_meta
          WHERE id = 1
            AND (tracked_file_count >= 2147483647 OR tracked_entry_count >= 2147483647);
          UPDATE spool_meta
          SET tracked_file_count = tracked_file_count + 1,
              tracked_entry_count = tracked_entry_count + 1
          WHERE id = 1;
        END;

        CREATE TRIGGER IF NOT EXISTS trg_spool_files_delete AFTER DELETE ON spool_files
        BEGIN
          SELECT RAISE(ABORT, 'capacity-underflow')
          FROM spool_meta
          WHERE id = 1
            AND (tracked_file_count < 1 OR tracked_entry_count < 1);
          UPDATE spool_meta
          SET tracked_file_count = tracked_file_count - 1,
              tracked_entry_count = tracked_entry_count - 1
          WHERE id = 1;
        END;
        """;

    internal static void ValidateExisting(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var expected = LoadCanonicalObjects();
        var actual = LoadObjects(connection);
        if (expected.Count != actual.Count)
        {
            throw new SpoolIdentityException("The submission temp spool schema does not match this build.");
        }

        for (var index = 0; index < expected.Count; index++)
        {
            if (!SchemaObjectEquals(expected[index], actual[index]))
            {
                throw new SpoolIdentityException("The submission temp spool schema does not match this build.");
            }
        }
    }

    internal static IReadOnlyList<SchemaObject> LoadObjects(SqliteConnection connection)
    {
        var objects = new List<SchemaObject>();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT type, name, tbl_name, sql
            FROM sqlite_schema
            WHERE substr(name, 1, 7) != 'sqlite_'
            ORDER BY type, name, tbl_name;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            objects.Add(new SchemaObject(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
                NormalizeSql(reader.IsDBNull(3) ? null : reader.GetString(3))));
        }

        return objects;
    }

    private static IReadOnlyList<SchemaObject> LoadCanonicalObjects()
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = ":memory:",
            Mode = SqliteOpenMode.Memory,
            Pooling = false,
        }.ConnectionString);
        connection.Open();
        ExecuteNonQuery(connection, $"PRAGMA page_size={SqliteSpoolConstants.PageSize};");
        ExecuteNonQuery(connection, "PRAGMA auto_vacuum=INCREMENTAL;");
        ExecuteNonQuery(connection, CanonicalDdl);
        return LoadObjects(connection);
    }

    internal static string NormalizeSql(string? sql)
    {
        if (string.IsNullOrWhiteSpace(sql))
        {
            return string.Empty;
        }

        return WhitespaceCollapse.Replace(sql.Trim(), " ");
    }

    private static bool SchemaObjectEquals(SchemaObject left, SchemaObject right) =>
        string.Equals(left.Type, right.Type, StringComparison.Ordinal)
        && string.Equals(left.Name, right.Name, StringComparison.Ordinal)
        && string.Equals(left.TableName, right.TableName, StringComparison.Ordinal)
        && string.Equals(left.Sql, right.Sql, StringComparison.Ordinal);

    private static void ExecuteNonQuery(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    internal readonly record struct SchemaObject(
        string Type,
        string Name,
        string TableName,
        string Sql)
    {
        public override string ToString() =>
            string.Join(
                '|',
                Type,
                Name,
                TableName,
                Sql);
    }
}
