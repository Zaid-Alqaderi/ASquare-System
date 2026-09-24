using A.Square.InternalSystem.Website.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class WebsiteSourceOfTruthPersistenceTests(PostgreSqlFixture fixture) : IAsyncLifetime
{
    private PostgreSqlTestDatabase _testDatabase = null!;

    public async ValueTask InitializeAsync() =>
        _testDatabase = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() =>
        _testDatabase is null ? ValueTask.CompletedTask : _testDatabase.DisposeAsync();

    [Fact]
    public async Task Website_source_of_truth_tables_seed_department_pages_and_enforce_asq01()
    {
        await using var db = _testDatabase.CreateDbContext();

        var departmentPages = await db.Set<DepartmentPageContent>()
            .OrderBy(d => d.DisplayOrder)
            .ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(3, departmentPages.Count);
        Assert.Equal(
            [
                Guid.Parse("11111111-1111-1111-1111-111111111101"),
                Guid.Parse("11111111-1111-1111-1111-111111111102"),
                Guid.Parse("11111111-1111-1111-1111-111111111103"),
            ],
            departmentPages.Select(d => d.Id).ToArray());
        Assert.Equal(
            [
                Guid.Parse("10000000-0000-0000-0000-000000000001"),
                Guid.Parse("10000000-0000-0000-0000-000000000003"),
                Guid.Parse("10000000-0000-0000-0000-000000000002"),
            ],
            departmentPages.Select(d => d.OrganizationDepartmentId).ToArray());

        await using var connection = new NpgsqlConnection(_testDatabase.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT COUNT(*)::int
                FROM information_schema.tables
                WHERE table_schema = 'internal'
                  AND table_name IN (
                    'website_departments',
                    'services',
                    'company_profile',
                    'home_page_content',
                    'career_opportunities',
                    'portfolio_items',
                    'meeting_bookings',
                    'notification_outbox'
                  );
                """;
            Assert.Equal(8, await command.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }

        await using (var linksGone = connection.CreateCommand())
        {
            linksGone.CommandText =
                """
                SELECT COUNT(*)::int
                FROM information_schema.tables
                WHERE table_schema = 'internal'
                  AND table_name = 'website_department_organization_links';
                """;
            Assert.Equal(0, await linksGone.ExecuteScalarAsync(TestContext.Current.CancellationToken));
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText =
                """
                SELECT COUNT(*)::int
                FROM pg_trigger t
                JOIN pg_class c ON c.oid = t.tgrelid
                JOIN pg_namespace n ON n.oid = c.relnamespace
                WHERE n.nspname = 'internal'
                  AND NOT t.tgisinternal
                  AND t.tgname LIKE 'trg_%_immutable';
                """;
            Assert.True((int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))! >= 20);
        }

        await using (var insert = connection.CreateCommand())
        {
            insert.CommandText =
                """
                INSERT INTO internal.department_revisions (
                  id, department_id, schema_version, content_checksum, name, summary, description,
                  tagline, short_description, listing_title, listing_body, leadership_paragraph,
                  created_at, created_by_tenant_id, created_by_object_id
                ) VALUES (
                  'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa',
                  '11111111-1111-1111-1111-111111111101',
                  1,
                  'aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa',
                  'n', 's', 'd', 't', 'sd', 'lt', 'lb', 'lp',
                  TIMESTAMPTZ '2026-01-01Z', NULL, NULL
                );
                """;
            await insert.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        await using (var update = connection.CreateCommand())
        {
            update.CommandText = "UPDATE internal.department_revisions SET name = 'mutated';";
            var ex = await Assert.ThrowsAsync<PostgresException>(
                async () => await update.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
            Assert.Equal("ASQ01", ex.SqlState);
        }
    }
}
