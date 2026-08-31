using A.Square.PublicApi.Modules.Careers.Domain;
using A.Square.PublicApi.Modules.Departments.Domain;
using A.Square.PublicApi.Modules.Departments.Infrastructure;
using A.Square.PublicApi.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class CareersPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public CareersPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Career_opportunities_table_has_exact_physical_columns_and_types()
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
              AND table_name = 'career_opportunities'
            ORDER BY ordinal_position;
            """;

        var columns = await ReadColumnsAsync(command);

        Assert.Equal(13, columns.Count);
        AssertColumn(columns[0], "id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[1], "department_id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[2], "title", "character varying", "varchar", maxLength: 160, nullable: "NO");
        AssertColumn(columns[3], "slug", "character varying", "varchar", maxLength: 100, nullable: "NO");
        AssertColumn(columns[4], "summary", "character varying", "varchar", maxLength: 500, nullable: "NO");
        AssertColumn(columns[5], "description", "text", "text", maxLength: null, nullable: "NO");
        AssertColumn(columns[6], "engagement_type", "character varying", "varchar", maxLength: 50, nullable: "NO");
        AssertColumn(columns[7], "status", "character varying", "varchar", maxLength: 30, nullable: "NO");
        AssertColumn(columns[8], "published_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "YES");
        AssertColumn(columns[9], "deadline", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "YES");
        AssertColumn(columns[10], "display_order", "integer", "int4", maxLength: null, nullable: "NO");
        AssertColumn(columns[11], "created_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
        AssertColumn(columns[12], "updated_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
    }

    [Fact]
    public async Task Opportunity_skills_table_has_exact_physical_columns_and_types()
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
              AND table_name = 'opportunity_skills'
            ORDER BY ordinal_position;
            """;

        var columns = await ReadColumnsAsync(command);

        Assert.Equal(4, columns.Count);
        AssertColumn(columns[0], "id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[1], "opportunity_id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[2], "skill_name", "character varying", "varchar", maxLength: 120, nullable: "NO");
        AssertColumn(columns[3], "display_order", "integer", "int4", maxLength: null, nullable: "NO");
    }

    [Fact]
    public async Task AddCareers_migration_introduces_exactly_career_and_opportunity_tables()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();

        await using var command = dbContext.Database.GetDbConnection().CreateCommand();
        command.CommandText =
            """
            SELECT table_name
            FROM information_schema.tables
            WHERE table_schema = 'public'
              AND table_type = 'BASE TABLE'
              AND (table_name LIKE 'career_%' OR table_name LIKE 'opportunity_%')
            ORDER BY table_name;
            """;

        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        Assert.Equal(
            [
                "career_application_status_history",
                "career_applications",
                "career_opportunities",
                "career_opportunity_audit",
                "opportunity_skills",
            ],
            tables);
    }

    [Fact]
    public async Task AddCareers_migration_inserts_zero_career_opportunities_and_skills()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        Assert.Empty(await dbContext.Set<CareerOpportunity>().AsNoTracking().ToListAsync());
        Assert.Empty(await dbContext.Set<OpportunitySkill>().AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Careers_tables_have_keys_checks_fks_and_indexes()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();
        var connection = dbContext.Database.GetDbConnection();

        await using (var opportunityFkCommand = connection.CreateCommand())
        {
            opportunityFkCommand.CommandText =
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
                  AND tc.table_name = 'career_opportunities'
                  AND tc.constraint_type = 'FOREIGN KEY';
                """;

            await using var reader = await opportunityFkCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("department_id", reader.GetString(1));
            Assert.Equal("departments", reader.GetString(2));
            Assert.Equal("id", reader.GetString(3));
            Assert.Equal("RESTRICT", reader.GetString(4));
            Assert.False(await reader.ReadAsync());
        }

        await using (var skillFkCommand = connection.CreateCommand())
        {
            skillFkCommand.CommandText =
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
                  AND tc.table_name = 'opportunity_skills'
                  AND tc.constraint_type = 'FOREIGN KEY';
                """;

            await using var reader = await skillFkCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("opportunity_id", reader.GetString(0));
            Assert.Equal("career_opportunities", reader.GetString(1));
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
                  AND tc.table_name IN ('career_opportunities', 'opportunity_skills')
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

            Assert.Equal(5, checks.Count);
            Assert.Contains(
                "display_order >= 0",
                checks["ck_career_opportunities_display_order_nonnegative"],
                StringComparison.Ordinal);
            Assert.Contains(
                "display_order >= 0",
                checks["ck_opportunity_skills_display_order_nonnegative"],
                StringComparison.Ordinal);
            Assert.Contains(
                "^[a-z0-9]+(-[a-z0-9]+)*$",
                checks["ck_career_opportunities_slug_kebab"],
                StringComparison.Ordinal);
            Assert.Contains("'Draft'", checks["ck_career_opportunities_status"], StringComparison.Ordinal);
            Assert.Contains("'Open'", checks["ck_career_opportunities_status"], StringComparison.Ordinal);
            Assert.Contains("'Closed'", checks["ck_career_opportunities_status"], StringComparison.Ordinal);
            Assert.Contains("'Archived'", checks["ck_career_opportunities_status"], StringComparison.Ordinal);
            Assert.Contains(
                "'internship'",
                checks["ck_career_opportunities_engagement_type"],
                StringComparison.Ordinal);
            Assert.Contains(
                "'full-time'",
                checks["ck_career_opportunities_engagement_type"],
                StringComparison.Ordinal);
            Assert.Contains(
                "'part-time'",
                checks["ck_career_opportunities_engagement_type"],
                StringComparison.Ordinal);
            Assert.Contains(
                "'contract'",
                checks["ck_career_opportunities_engagement_type"],
                StringComparison.Ordinal);
        }

        await using (var slugIndexCommand = connection.CreateCommand())
        {
            slugIndexCommand.CommandText =
                """
                SELECT
                    i.relname AS index_name,
                    ix.indisunique,
                    string_agg(a.attname, ',' ORDER BY array_position(ix.indkey, a.attnum)) AS columns
                FROM pg_index ix
                JOIN pg_class t ON t.oid = ix.indrelid
                JOIN pg_class i ON i.oid = ix.indexrelid
                JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (ix.indkey)
                WHERE t.relname = 'career_opportunities'
                  AND i.relname = 'ix_career_opportunities_slug'
                GROUP BY i.relname, ix.indisunique;
                """;

            await using var reader = await slugIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("ix_career_opportunities_slug", reader.GetString(0));
            Assert.True(reader.GetBoolean(1));
            Assert.Equal("slug", reader.GetString(2));
            Assert.False(await reader.ReadAsync());
        }

        await using (var departmentIndexCommand = connection.CreateCommand())
        {
            departmentIndexCommand.CommandText =
                """
                SELECT string_agg(a.attname, ',' ORDER BY array_position(ix.indkey, a.attnum)) AS columns
                FROM pg_index ix
                JOIN pg_class t ON t.oid = ix.indrelid
                JOIN pg_class i ON i.oid = ix.indexrelid
                JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (ix.indkey)
                WHERE t.relname = 'career_opportunities'
                  AND i.relname = 'ix_career_opportunities_department_id'
                GROUP BY i.relname;
                """;

            await using var reader = await departmentIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("department_id", reader.GetString(0));
            Assert.False(await reader.ReadAsync());
        }

        await using (var statusIndexCommand = connection.CreateCommand())
        {
            statusIndexCommand.CommandText =
                """
                SELECT string_agg(a.attname, ',' ORDER BY array_position(ix.indkey, a.attnum)) AS columns
                FROM pg_index ix
                JOIN pg_class t ON t.oid = ix.indrelid
                JOIN pg_class i ON i.oid = ix.indexrelid
                JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (ix.indkey)
                WHERE t.relname = 'career_opportunities'
                  AND i.relname = 'ix_career_opportunities_status_published_at_deadline'
                GROUP BY i.relname;
                """;

            await using var reader = await statusIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("status,published_at,deadline", reader.GetString(0));
            Assert.False(await reader.ReadAsync());
        }

        await using (var skillsIndexCommand = connection.CreateCommand())
        {
            skillsIndexCommand.CommandText =
                """
                SELECT string_agg(a.attname, ',' ORDER BY array_position(ix.indkey, a.attnum)) AS columns
                FROM pg_index ix
                JOIN pg_class t ON t.oid = ix.indrelid
                JOIN pg_class i ON i.oid = ix.indexrelid
                JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (ix.indkey)
                WHERE t.relname = 'opportunity_skills'
                  AND i.relname = 'ix_opportunity_skills_opportunity_id_display_order'
                GROUP BY i.relname;
                """;

            await using var reader = await skillsIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("opportunity_id,display_order", reader.GetString(0));
            Assert.False(await reader.ReadAsync());
        }
    }

    [Fact]
    public async Task Career_opportunity_department_fk_rejects_delete_of_referenced_department()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var temporaryOpportunityId = Guid.Parse("77777777-7777-7777-7777-777777777732");

        dbContext.Set<CareerOpportunity>().Add(
            new CareerOpportunity
            {
                Id = temporaryOpportunityId,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Restrict Delete Proof",
                Slug = "restrict-delete-proof",
                Summary = "Summary",
                Description = "Description",
                EngagementType = EngagementTypes.Internship,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = DepartmentSeedData.SeedTimestamp,
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        await dbContext.SaveChangesAsync();

        Assert.Equal("r", await ReadDeleteActionAsync(dbContext, "career_opportunities", "department_id"));

        var exception = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await dbContext.Set<Department>()
                .Where(department => department.Id == DepartmentSeedData.MarketingId)
                .ExecuteDeleteAsync();
        });

        Assert.Contains("RESTRICT", exception.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, await dbContext.Set<CareerOpportunity>().CountAsync());
        Assert.Equal(3, await dbContext.Set<Department>().CountAsync());

        await dbContext.Set<CareerOpportunity>()
            .Where(opportunity => opportunity.Id == temporaryOpportunityId)
            .ExecuteDeleteAsync();
        Assert.Empty(await dbContext.Set<CareerOpportunity>().AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Opportunity_skills_cascade_when_owning_opportunity_is_deleted()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var opportunityId = Guid.Parse("77777777-7777-7777-7777-777777777742");
        var skillId = Guid.Parse("77777777-7777-7777-7777-777777777752");

        dbContext.Set<CareerOpportunity>().Add(
            new CareerOpportunity
            {
                Id = opportunityId,
                DepartmentId = DepartmentSeedData.MarketingId,
                Title = "Cascade Proof",
                Slug = "cascade-proof",
                Summary = "Summary",
                Description = "Description",
                EngagementType = EngagementTypes.FullTime,
                Status = CareerOpportunityStatuses.Open,
                PublishedAt = DepartmentSeedData.SeedTimestamp,
                Deadline = null,
                DisplayOrder = 1,
                CreatedAt = DepartmentSeedData.SeedTimestamp,
                UpdatedAt = DepartmentSeedData.SeedTimestamp,
            });
        dbContext.Set<OpportunitySkill>().Add(
            new OpportunitySkill
            {
                Id = skillId,
                OpportunityId = opportunityId,
                SkillName = "C#",
                DisplayOrder = 1,
            });
        await dbContext.SaveChangesAsync();

        var opportunity = await dbContext.Set<CareerOpportunity>()
            .SingleAsync(entity => entity.Id == opportunityId);
        dbContext.Set<CareerOpportunity>().Remove(opportunity);
        await dbContext.SaveChangesAsync();

        Assert.Empty(await dbContext.Set<OpportunitySkill>().AsNoTracking().ToListAsync());
    }

    [Fact]
    public async Task Career_opportunity_display_order_check_rejects_negative_values()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<CareerOpportunity>().Add(
            CreateValidOpportunity(
                Guid.Parse("77777777-7777-7777-7777-777777777761"),
                "negative-order",
                displayOrder: -1));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());
        Assert.IsType<PostgresException>(exception.InnerException);
    }

    [Fact]
    public async Task Career_opportunity_slug_check_rejects_non_kebab_values()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<CareerOpportunity>().Add(
            CreateValidOpportunity(
                Guid.Parse("77777777-7777-7777-7777-777777777762"),
                "Bad_Slug",
                displayOrder: 1));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());
        Assert.IsType<PostgresException>(exception.InnerException);
    }

    [Fact]
    public async Task Career_opportunity_status_check_rejects_unknown_values()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var opportunity = CreateValidOpportunity(
            Guid.Parse("77777777-7777-7777-7777-777777777763"),
            "bad-status",
            displayOrder: 1);
        opportunity.Status = "Published";
        dbContext.Set<CareerOpportunity>().Add(opportunity);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());
        Assert.IsType<PostgresException>(exception.InnerException);
    }

    [Fact]
    public async Task Career_opportunity_engagement_type_check_rejects_unknown_values()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var opportunity = CreateValidOpportunity(
            Guid.Parse("77777777-7777-7777-7777-777777777764"),
            "bad-engagement",
            displayOrder: 1);
        opportunity.EngagementType = "freelance";
        dbContext.Set<CareerOpportunity>().Add(opportunity);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());
        Assert.IsType<PostgresException>(exception.InnerException);
    }

    [Fact]
    public async Task Opportunity_skill_display_order_check_rejects_negative_values()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var opportunityId = Guid.Parse("77777777-7777-7777-7777-777777777765");
        dbContext.Set<CareerOpportunity>().Add(
            CreateValidOpportunity(opportunityId, "skill-negative-order", displayOrder: 1));
        dbContext.Set<OpportunitySkill>().Add(
            new OpportunitySkill
            {
                Id = Guid.Parse("77777777-7777-7777-7777-777777777766"),
                OpportunityId = opportunityId,
                SkillName = "C#",
                DisplayOrder = -1,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync());
        Assert.IsType<PostgresException>(exception.InnerException);
    }

    private static CareerOpportunity CreateValidOpportunity(
        Guid id,
        string slug,
        int displayOrder) =>
        new()
        {
            Id = id,
            DepartmentId = DepartmentSeedData.ItSolutionsId,
            Title = "Constraint Proof",
            Slug = slug,
            Summary = "Summary",
            Description = "Description",
            EngagementType = EngagementTypes.Internship,
            Status = CareerOpportunityStatuses.Open,
            PublishedAt = DepartmentSeedData.SeedTimestamp,
            Deadline = null,
            DisplayOrder = displayOrder,
            CreatedAt = DepartmentSeedData.SeedTimestamp,
            UpdatedAt = DepartmentSeedData.SeedTimestamp,
        };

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

    private sealed record ColumnInfo(
        string Name,
        string DataType,
        string UdtName,
        int? MaxLength,
        string Nullable);
}
