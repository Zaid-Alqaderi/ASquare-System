using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Modules.Portfolio.Domain;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class PortfolioPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public PortfolioPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Portfolio_items_table_has_exact_physical_columns_and_types()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();

        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT column_name, data_type, udt_name, character_maximum_length, is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'public'
              AND table_name = 'portfolio_items'
            ORDER BY ordinal_position;
            """;

        var columns = await ReadColumnsAsync(command);

        Assert.Equal(12, columns.Count);
        AssertColumn(columns[0], "id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[1], "department_id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[2], "title", "character varying", "varchar", maxLength: 160, nullable: "NO");
        AssertColumn(columns[3], "summary", "character varying", "varchar", maxLength: 500, nullable: "NO");
        AssertColumn(columns[4], "details", "text", "text", maxLength: null, nullable: "NO");
        AssertColumn(columns[5], "external_url", "character varying", "varchar", maxLength: 2048, nullable: "YES");
        AssertColumn(columns[6], "completed_on", "date", "date", maxLength: null, nullable: "YES");
        AssertColumn(columns[7], "is_featured", "boolean", "bool", maxLength: null, nullable: "NO");
        AssertColumn(columns[8], "is_published", "boolean", "bool", maxLength: null, nullable: "NO");
        AssertColumn(columns[9], "display_order", "integer", "int4", maxLength: null, nullable: "NO");
        AssertColumn(columns[10], "created_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
        AssertColumn(columns[11], "updated_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
    }

    [Fact]
    public async Task Portfolio_media_table_has_exact_physical_columns_and_types()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();

        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT column_name, data_type, udt_name, character_maximum_length, is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'public'
              AND table_name = 'portfolio_media'
            ORDER BY ordinal_position;
            """;

        var columns = await ReadColumnsAsync(command);

        Assert.Equal(7, columns.Count);
        AssertColumn(columns[0], "id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[1], "portfolio_item_id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[2], "storage_key", "character varying", "varchar", maxLength: 512, nullable: "NO");
        AssertColumn(columns[3], "media_type", "character varying", "varchar", maxLength: 50, nullable: "NO");
        AssertColumn(columns[4], "alt_text", "character varying", "varchar", maxLength: 250, nullable: "NO");
        AssertColumn(columns[5], "display_order", "integer", "int4", maxLength: null, nullable: "NO");
        AssertColumn(columns[6], "created_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
    }

    [Fact]
    public async Task Portfolio_tables_have_keys_checks_fks_and_indexes()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();
        var connection = dbContext.Database.GetDbConnection();

        await using (var itemFkCommand = connection.CreateCommand())
        {
            itemFkCommand.CommandText =
                """
                SELECT
                    tc.constraint_name,
                    kcu.column_name,
                    ccu.table_name AS foreign_table_name,
                    ccu.column_name AS foreign_column_name,
                    rc.delete_rule
                FROM information_schema.table_constraints tc
                JOIN information_schema.key_column_usage kcu
                  ON tc.constraint_name = kcu.constraint_name
                 AND tc.table_schema = kcu.table_schema
                JOIN information_schema.constraint_column_usage ccu
                  ON ccu.constraint_name = tc.constraint_name
                 AND ccu.table_schema = tc.table_schema
                JOIN information_schema.referential_constraints rc
                  ON rc.constraint_name = tc.constraint_name
                 AND rc.constraint_schema = tc.table_schema
                WHERE tc.table_schema = 'public'
                  AND tc.table_name = 'portfolio_items'
                  AND tc.constraint_type = 'FOREIGN KEY';
                """;

            await using var reader = await itemFkCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("department_id", reader.GetString(1));
            Assert.Equal("departments", reader.GetString(2));
            Assert.Equal("id", reader.GetString(3));
            Assert.Equal("RESTRICT", reader.GetString(4));
            Assert.False(await reader.ReadAsync());
        }

        await using (var mediaFkCommand = connection.CreateCommand())
        {
            mediaFkCommand.CommandText =
                """
                SELECT
                    kcu.column_name,
                    ccu.table_name AS foreign_table_name,
                    ccu.column_name AS foreign_column_name,
                    rc.delete_rule
                FROM information_schema.table_constraints tc
                JOIN information_schema.key_column_usage kcu
                  ON tc.constraint_name = kcu.constraint_name
                 AND tc.table_schema = kcu.table_schema
                JOIN information_schema.constraint_column_usage ccu
                  ON ccu.constraint_name = tc.constraint_name
                 AND ccu.table_schema = tc.table_schema
                JOIN information_schema.referential_constraints rc
                  ON rc.constraint_name = tc.constraint_name
                 AND rc.constraint_schema = tc.table_schema
                WHERE tc.table_schema = 'public'
                  AND tc.table_name = 'portfolio_media'
                  AND tc.constraint_type = 'FOREIGN KEY';
                """;

            await using var reader = await mediaFkCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("portfolio_item_id", reader.GetString(0));
            Assert.Equal("portfolio_items", reader.GetString(1));
            Assert.Equal("id", reader.GetString(2));
            Assert.Equal("CASCADE", reader.GetString(3));
            Assert.False(await reader.ReadAsync());
        }

        await using (var checksCommand = connection.CreateCommand())
        {
            checksCommand.CommandText =
                """
                SELECT tc.constraint_name, cc.check_clause
                FROM information_schema.table_constraints tc
                JOIN information_schema.check_constraints cc
                  ON tc.constraint_name = cc.constraint_name
                 AND tc.constraint_schema = cc.constraint_schema
                WHERE tc.table_schema = 'public'
                  AND tc.table_name IN ('portfolio_items', 'portfolio_media')
                  AND tc.constraint_type = 'CHECK'
                  AND tc.constraint_name LIKE 'ck_%'
                ORDER BY tc.constraint_name;
                """;

            var checks = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var reader = await checksCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                checks.Add(reader.GetString(0), reader.GetString(1));
            }

            Assert.Equal(3, checks.Count);
            Assert.Contains(
                "display_order >= 0",
                checks["ck_portfolio_items_display_order_nonnegative"],
                StringComparison.Ordinal);
            Assert.Contains(
                "https://",
                checks["ck_portfolio_items_external_url_https"],
                StringComparison.Ordinal);
            Assert.Contains(
                "display_order >= 0",
                checks["ck_portfolio_media_display_order_nonnegative"],
                StringComparison.Ordinal);
        }

        await using (var itemIndexCommand = connection.CreateCommand())
        {
            itemIndexCommand.CommandText =
                """
                SELECT string_agg(a.attname, ',' ORDER BY array_position(ix.indkey, a.attnum)) AS columns
                FROM pg_index ix
                JOIN pg_class t ON t.oid = ix.indrelid
                JOIN pg_class i ON i.oid = ix.indexrelid
                JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (ix.indkey)
                WHERE t.relname = 'portfolio_items'
                  AND i.relname = 'ix_portfolio_items_department_id_is_published_display_order'
                GROUP BY i.relname;
                """;

            await using var reader = await itemIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("department_id,is_published,display_order", reader.GetString(0));
            Assert.False(await reader.ReadAsync());
        }

        await using (var mediaIndexCommand = connection.CreateCommand())
        {
            mediaIndexCommand.CommandText =
                """
                SELECT string_agg(a.attname, ',' ORDER BY array_position(ix.indkey, a.attnum)) AS columns
                FROM pg_index ix
                JOIN pg_class t ON t.oid = ix.indrelid
                JOIN pg_class i ON i.oid = ix.indexrelid
                JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (ix.indkey)
                WHERE t.relname = 'portfolio_media'
                  AND i.relname = 'ix_portfolio_media_item_id_display_order'
                GROUP BY i.relname;
                """;

            await using var reader = await mediaIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("portfolio_item_id,display_order", reader.GetString(0));
            Assert.False(await reader.ReadAsync());
        }
    }

    [Fact]
    public async Task AddPortfolio_migration_inserts_zero_portfolio_items_and_media()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        Assert.Empty(await dbContext.Set<PortfolioItem>().AsNoTracking().ToListAsync());
        Assert.Empty(await dbContext.Set<PortfolioMedia>().AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Portfolio_item_department_fk_rejects_delete_of_referenced_department()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var temporaryItemId = Guid.Parse("77777777-7777-7777-7777-777777777722");

        dbContext.Set<PortfolioItem>().Add(
            new PortfolioItem
            {
                Id = temporaryItemId,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Restrict Delete Proof",
                Summary = "Summary",
                Details = "Details",
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync();

        Assert.Equal("r", await ReadDeleteActionAsync(dbContext, "portfolio_items", "department_id"));

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await dbContext.Set<Department>()
                .Where(department => department.Id == DepartmentSeedData.MarketingId)
                .ExecuteDeleteAsync();
        });

        Assert.Contains("RESTRICT", exception.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, await dbContext.Set<PortfolioItem>().CountAsync());
        Assert.Equal(3, await dbContext.Set<Department>().CountAsync());

        await dbContext.Set<PortfolioItem>()
            .Where(item => item.Id == temporaryItemId)
            .ExecuteDeleteAsync();
        Assert.Empty(await dbContext.Set<PortfolioItem>().AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Portfolio_media_cascades_when_owning_item_is_deleted()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var itemId = Guid.Parse("77777777-7777-7777-7777-777777777702");
        var mediaId = Guid.Parse("77777777-7777-7777-7777-777777777712");

        dbContext.Set<PortfolioItem>().Add(
            new PortfolioItem
            {
                Id = itemId,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Cascade Proof",
                Summary = "Summary",
                Details = "Details",
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        dbContext.Set<PortfolioMedia>().Add(
            new PortfolioMedia
            {
                Id = mediaId,
                PortfolioItemId = itemId,
                StorageKey = "test/cascade-proof.png",
                MediaType = "image/png",
                AltText = "Decorative proof image",
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync();

        var item = await dbContext.Set<PortfolioItem>().SingleAsync(entity => entity.Id == itemId);
        dbContext.Set<PortfolioItem>().Remove(item);
        await dbContext.SaveChangesAsync();

        Assert.Empty(await dbContext.Set<PortfolioMedia>().AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Portfolio_display_order_check_rejects_negative_values()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<PortfolioItem>().Add(
            new PortfolioItem
            {
                Id = Guid.Parse("77777777-7777-7777-7777-777777777703"),
                DepartmentId = DepartmentSeedData.ItSolutionsId,
                Title = "Negative Order",
                Summary = "Summary",
                Details = "Details",
                IsFeatured = false,
                IsPublished = true,
                DisplayOrder = -1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());
        Assert.IsType<PostgresException>(exception.InnerException);
    }

    private static async Task<List<ColumnInfo>> ReadColumnsAsync(System.Data.Common.DbCommand command)
    {
        var columns = new List<ColumnInfo>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(
                new ColumnInfo(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    reader.GetString(4)));
        }

        return columns;
    }

    private static void AssertColumn(
        ColumnInfo column,
        string name,
        string dataType,
        string udtName,
        int? maxLength,
        string nullable)
    {
        Assert.Equal(name, column.Name);
        Assert.Equal(dataType, column.DataType);
        Assert.Equal(udtName, column.UdtName);
        Assert.Equal(maxLength, column.MaxLength);
        Assert.Equal(nullable, column.Nullable);
    }

    private static async Task<string> ReadDeleteActionAsync(
        PublicWebsiteDbContext dbContext,
        string tableName,
        string columnName)
    {
        await dbContext.Database.OpenConnectionAsync();
        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT c.confdeltype::text
            FROM pg_constraint c
            JOIN pg_class t ON t.oid = c.conrelid
            JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (c.conkey)
            WHERE t.relname = @table_name
              AND a.attname = @column_name
              AND c.contype = 'f';
            """;
        var table = command.CreateParameter();
        table.ParameterName = "table_name";
        table.Value = tableName;
        command.Parameters.Add(table);
        var column = command.CreateParameter();
        column.ParameterName = "column_name";
        column.Value = columnName;
        command.Parameters.Add(column);
        return (string)(await command.ExecuteScalarAsync())!;
    }

    private sealed record ColumnInfo(
        string Name,
        string DataType,
        string UdtName,
        int? MaxLength,
        string Nullable);
}
