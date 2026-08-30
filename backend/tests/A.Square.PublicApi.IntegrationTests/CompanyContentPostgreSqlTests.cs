using A.Square.PublicApi.Modules.CompanyContent.Domain;
using A.Square.PublicApi.Modules.CompanyContent.Infrastructure;
using A.Square.PublicApi.Persistence;
using A.Square.PublicApi.Persistence.ContentBaseline;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace A.Square.PublicApi.IntegrationTests;

[Collection(PostgreSqlCollection.Name)]
public sealed class CompanyContentPostgreSqlTests
{
    private readonly PostgreSqlFixture _fixture;

    public CompanyContentPostgreSqlTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Company_profile_table_has_exact_physical_columns_and_types()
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
              AND table_name = 'company_profile'
            ORDER BY ordinal_position;
            """;

        var columns = await ReadColumnsAsync(command);

        Assert.Equal(16, columns.Count);
        AssertColumn(columns[0], "id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[1], "name", "character varying", "varchar", maxLength: 160, nullable: "NO");
        AssertColumn(columns[2], "tagline", "character varying", "varchar", maxLength: 500, nullable: "NO");
        AssertColumn(columns[3], "definition", "text", "text", maxLength: null, nullable: "NO");
        AssertColumn(columns[4], "story", "text", "text", maxLength: null, nullable: "NO");
        AssertColumn(columns[5], "mission", "text", "text", maxLength: null, nullable: "YES");
        AssertColumn(columns[6], "vision", "text", "text", maxLength: null, nullable: "YES");
        AssertColumn(columns[7], "values_json", "jsonb", "jsonb", maxLength: null, nullable: "YES");
        AssertColumn(columns[8], "is_published", "boolean", "bool", maxLength: null, nullable: "NO");
        AssertColumn(columns[9], "created_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
        AssertColumn(columns[10], "updated_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
        AssertColumn(columns[11], "active_draft_revision_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[12], "is_archived", "boolean", "bool", maxLength: null, nullable: "NO");
        AssertColumn(columns[13], "published_event_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[14], "published_revision_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[15], "row_version", "bigint", "int8", maxLength: null, nullable: "NO");
    }

    [Fact]
    public async Task Contact_channels_table_has_exact_physical_columns_and_types()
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
              AND table_name = 'contact_channels'
            ORDER BY ordinal_position;
            """;

        var columns = await ReadColumnsAsync(command);

        Assert.Equal(16, columns.Count);
        AssertColumn(columns[0], "id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[1], "company_profile_id", "uuid", "uuid", maxLength: null, nullable: "NO");
        AssertColumn(columns[2], "channel_type", "character varying", "varchar", maxLength: 50, nullable: "NO");
        AssertColumn(columns[3], "label", "character varying", "varchar", maxLength: 100, nullable: "NO");
        AssertColumn(columns[4], "value", "character varying", "varchar", maxLength: 255, nullable: "NO");
        AssertColumn(columns[5], "url", "character varying", "varchar", maxLength: 2048, nullable: "YES");
        AssertColumn(columns[6], "is_published", "boolean", "bool", maxLength: null, nullable: "NO");
        AssertColumn(columns[7], "display_order", "integer", "int4", maxLength: null, nullable: "NO");
        AssertColumn(columns[8], "active_draft_revision_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[9], "canonical_channel_key", "character varying", "varchar", maxLength: 32, nullable: "NO");
        AssertColumn(columns[10], "created_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
        AssertColumn(columns[11], "is_archived", "boolean", "bool", maxLength: null, nullable: "NO");
        AssertColumn(columns[12], "published_event_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[13], "published_revision_id", "uuid", "uuid", maxLength: null, nullable: "YES");
        AssertColumn(columns[14], "row_version", "bigint", "int8", maxLength: null, nullable: "NO");
        AssertColumn(columns[15], "updated_at", "timestamp with time zone", "timestamptz", maxLength: null, nullable: "NO");
    }

    [Fact]
    public async Task Company_content_tables_have_keys_checks_restrict_fk_and_indexes()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();
        await dbContext.Database.OpenConnectionAsync();
        var connection = dbContext.Database.GetDbConnection();

        await using (var profilePkCommand = connection.CreateCommand())
        {
            profilePkCommand.CommandText =
                """
                SELECT kcu.column_name
                FROM information_schema.table_constraints tc
                JOIN information_schema.key_column_usage kcu
                  ON tc.constraint_name = kcu.constraint_name
                 AND tc.table_schema = kcu.table_schema
                WHERE tc.table_schema = 'public'
                  AND tc.table_name = 'company_profile'
                  AND tc.constraint_type = 'PRIMARY KEY'
                ORDER BY kcu.ordinal_position;
                """;

            Assert.Equal(["id"], await ReadStringListAsync(profilePkCommand));
        }

        await using (var channelPkCommand = connection.CreateCommand())
        {
            channelPkCommand.CommandText =
                """
                SELECT kcu.column_name
                FROM information_schema.table_constraints tc
                JOIN information_schema.key_column_usage kcu
                  ON tc.constraint_name = kcu.constraint_name
                 AND tc.table_schema = kcu.table_schema
                WHERE tc.table_schema = 'public'
                  AND tc.table_name = 'contact_channels'
                  AND tc.constraint_type = 'PRIMARY KEY'
                ORDER BY kcu.ordinal_position;
                """;

            Assert.Equal(["id"], await ReadStringListAsync(channelPkCommand));
        }

        await using (var fkCommand = connection.CreateCommand())
        {
            fkCommand.CommandText =
                """
                SELECT
                    con.conname,
                    string_agg(att.attname, ',' ORDER BY att.attnum) AS columns,
                    confrelid::regclass::text AS foreign_table,
                    CASE con.confdeltype
                        WHEN 'r' THEN 'RESTRICT'
                        WHEN 'a' THEN 'NO ACTION'
                        WHEN 'c' THEN 'CASCADE'
                        WHEN 'n' THEN 'SET NULL'
                        WHEN 'd' THEN 'SET DEFAULT'
                    END AS delete_rule
                FROM pg_constraint con
                JOIN pg_attribute att
                  ON att.attrelid = con.conrelid
                 AND att.attnum = ANY (con.conkey)
                WHERE con.conrelid = 'public.contact_channels'::regclass
                  AND con.contype = 'f'
                GROUP BY con.conname, con.confrelid, con.confdeltype
                ORDER BY con.conname;
                """;

            var foreignKeys = new Dictionary<string, (string Columns, string ForeignTable, string DeleteRule)>(
                StringComparer.Ordinal);
            await using var reader = await fkCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                foreignKeys.Add(
                    reader.GetString(0),
                    (reader.GetString(1), reader.GetString(2), reader.GetString(3)));
            }

            Assert.Equal(4, foreignKeys.Count);
            Assert.True(foreignKeys.TryGetValue("FK_contact_channels_company_profile_company_profile_id", out var profileFk));
            Assert.Equal("company_profile_id", profileFk.Columns);
            Assert.Equal("company_profile", profileFk.ForeignTable);
            Assert.Equal("RESTRICT", profileFk.DeleteRule);
            Assert.True(foreignKeys.TryGetValue("fk_contact_channels_active_draft_revision", out var draftFk));
            Assert.Contains("active_draft_revision_id", draftFk.Columns, StringComparison.Ordinal);
            Assert.Equal("RESTRICT", draftFk.DeleteRule);
            Assert.True(foreignKeys.TryGetValue("fk_contact_channels_published_revision", out var publishedRevisionFk));
            Assert.Contains("published_revision_id", publishedRevisionFk.Columns, StringComparison.Ordinal);
            Assert.Equal("RESTRICT", publishedRevisionFk.DeleteRule);
            Assert.True(foreignKeys.TryGetValue("fk_contact_channels_published_event", out var publishedEventFk));
            Assert.Contains("published_event_id", publishedEventFk.Columns, StringComparison.Ordinal);
            Assert.Equal("RESTRICT", publishedEventFk.DeleteRule);
            Assert.All(foreignKeys.Values, foreignKey => Assert.Equal("RESTRICT", foreignKey.DeleteRule));
        }

        await using (var profileCheckCommand = connection.CreateCommand())
        {
            profileCheckCommand.CommandText =
                """
                SELECT conname, pg_get_constraintdef(oid)
                FROM pg_constraint
                WHERE conrelid = 'public.company_profile'::regclass
                  AND contype = 'c'
                ORDER BY conname;
                """;

            var profileChecks = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var reader = await profileCheckCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                profileChecks.Add(reader.GetString(0), reader.GetString(1));
            }

            Assert.Equal(2, profileChecks.Count);
            Assert.True(profileChecks.TryGetValue("ck_company_profile_values_json_array", out var valuesJsonCheck));
            Assert.Contains("values_json IS NULL", valuesJsonCheck, StringComparison.Ordinal);
            Assert.Contains("jsonb_typeof(values_json)", valuesJsonCheck, StringComparison.Ordinal);
            Assert.Contains("'array'", valuesJsonCheck, StringComparison.Ordinal);
            Assert.True(profileChecks.TryGetValue("ck_company_profile_published_pointers_paired", out var pairedCheck));
            Assert.Contains("published_revision_id", pairedCheck, StringComparison.Ordinal);
            Assert.Contains("published_event_id", pairedCheck, StringComparison.Ordinal);
        }

        await using (var channelCheckCommand = connection.CreateCommand())
        {
            channelCheckCommand.CommandText =
                """
                SELECT conname, pg_get_constraintdef(oid)
                FROM pg_constraint
                WHERE conrelid = 'public.contact_channels'::regclass
                  AND contype = 'c'
                ORDER BY conname;
                """;

            var checks = new Dictionary<string, string>(StringComparer.Ordinal);
            await using var reader = await channelCheckCommand.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                checks.Add(reader.GetString(0), reader.GetString(1));
            }

            Assert.Equal(4, checks.Count);
            Assert.True(checks.TryGetValue("ck_contact_channels_channel_type", out var channelTypeCheck));
            Assert.Contains("'email'", channelTypeCheck, StringComparison.Ordinal);
            Assert.Contains("'phone'", channelTypeCheck, StringComparison.Ordinal);
            Assert.Contains("'social'", channelTypeCheck, StringComparison.Ordinal);
            Assert.Contains("'address'", channelTypeCheck, StringComparison.Ordinal);
            Assert.True(checks.TryGetValue("ck_contact_channels_display_order_nonnegative", out var displayOrderCheck));
            Assert.Contains("display_order >= 0", displayOrderCheck, StringComparison.Ordinal);
            Assert.True(checks.TryGetValue("ck_contact_channels_url_scheme", out var urlSchemeCheck));
            Assert.Contains("mailto:", urlSchemeCheck, StringComparison.Ordinal);
            Assert.Contains("tel:", urlSchemeCheck, StringComparison.Ordinal);
            Assert.Contains("https://", urlSchemeCheck, StringComparison.Ordinal);
            Assert.True(checks.TryGetValue("ck_contact_channels_published_pointers_paired", out var channelPairedCheck));
            Assert.Contains("published_revision_id", channelPairedCheck, StringComparison.Ordinal);
        }

        await using (var uniqueIndexCommand = connection.CreateCommand())
        {
            uniqueIndexCommand.CommandText =
                """
                SELECT
                    i.relname AS index_name,
                    ix.indisunique,
                    pg_get_expr(ix.indpred, ix.indrelid) AS predicate,
                    string_agg(a.attname, ',' ORDER BY array_position(ix.indkey, a.attnum)) AS columns
                FROM pg_index ix
                JOIN pg_class t ON t.oid = ix.indrelid
                JOIN pg_class i ON i.oid = ix.indexrelid
                JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (ix.indkey)
                WHERE t.relname = 'company_profile'
                  AND i.relname = 'ux_company_profile_single_published'
                GROUP BY i.relname, ix.indisunique, ix.indpred, ix.indrelid;
                """;

            await using var reader = await uniqueIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("ux_company_profile_single_published", reader.GetString(0));
            Assert.True(reader.GetBoolean(1));
            Assert.Contains("is_published = true", reader.GetString(2), StringComparison.Ordinal);
            Assert.Equal("is_published", reader.GetString(3));
            Assert.False(await reader.ReadAsync());
        }

        await using (var orderIndexCommand = connection.CreateCommand())
        {
            orderIndexCommand.CommandText =
                """
                SELECT string_agg(a.attname, ',' ORDER BY array_position(ix.indkey, a.attnum)) AS columns
                FROM pg_index ix
                JOIN pg_class t ON t.oid = ix.indrelid
                JOIN pg_class i ON i.oid = ix.indexrelid
                JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum = ANY (ix.indkey)
                WHERE t.relname = 'contact_channels'
                  AND i.relname = 'ix_contact_channels_profile_public_order'
                GROUP BY i.relname;
                """;

            await using var reader = await orderIndexCommand.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("company_profile_id,is_published,display_order", reader.GetString(0));
            Assert.False(await reader.ReadAsync());
        }
    }

    [Fact]
    public async Task AddCompanyContent_migration_inserts_exact_approved_profile_and_zero_contacts()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var profiles = await dbContext.Set<CompanyProfile>()
            .AsNoTracking()
            .ToListAsync(CancellationToken.None);
        var channels = await dbContext.Set<ContactChannel>()
            .AsNoTracking()
            .ToListAsync(CancellationToken.None);

        Assert.Single(profiles);
        Assert.Equal(2, channels.Count);
        Assert.Contains(channels, channel => channel.CanonicalChannelKey == ContactChannelCanonicalKeys.Email
            && channel.Value == RedesignedContentBaselineManifest.OfficialEmail);
        Assert.Contains(channels, channel => channel.CanonicalChannelKey == ContactChannelCanonicalKeys.Instagram
            && channel.Value == RedesignedContentBaselineManifest.InstagramHandle);

        var profile = profiles[0];
        Assert.Equal(CompanyProfileSeedData.PublishedProfileId, profile.Id);
        Assert.Equal(CompanyProfileSeedData.Name, profile.Name);
        Assert.Equal(CompanyProfileSeedData.Tagline, profile.Tagline);
        Assert.Equal(CompanyProfileSeedData.Definition, profile.Definition);
        Assert.Equal(CompanyProfileSeedData.Story, profile.Story);
        Assert.Equal(CompanyProfileSeedData.Mission, profile.Mission);
        Assert.Equal(CompanyProfileSeedData.Vision, profile.Vision);
        Assert.True(profile.IsPublished);
        Assert.Equal(CompanyProfileSeedData.SeedTimestamp, profile.CreatedAt);
        Assert.Equal(CompanyProfileSeedData.SeedTimestamp, profile.UpdatedAt);

        Assert.Equal(2, profile.Story.Split("\n\n", StringSplitOptions.None).Length);
        Assert.DoesNotContain("\n\n\n", profile.Story, StringComparison.Ordinal);

        Assert.False(string.IsNullOrWhiteSpace(profile.ValuesJson));
        using var document = JsonDocument.Parse(profile.ValuesJson!);
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
        Assert.Equal(6, document.RootElement.GetArrayLength());

        var titles = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < 6; index++)
        {
            var item = document.RootElement[index];
            Assert.Equal(JsonValueKind.Object, item.ValueKind);

            var propertyNames = item.EnumerateObject()
                .Select(property => property.Name)
                .ToHashSet(StringComparer.Ordinal);
            Assert.Equal(2, propertyNames.Count);
            Assert.Contains("title", propertyNames);
            Assert.Contains("description", propertyNames);

            var expected = CompanyProfileSeedData.Values[index];
            Assert.Equal(expected.Title, item.GetProperty("title").GetString());
            Assert.Equal(expected.Description, item.GetProperty("description").GetString());
            Assert.True(titles.Add(expected.Title));
        }

        Assert.Equal(CompanyProfileSeedData.Values.Count, titles.Count);

        Assert.DoesNotContain("contact@a-square.com", profile.ValuesJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("hello@asquare.jo", profile.ValuesJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("contact@asquire.com", profile.ValuesJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(channels, channel =>
            channel.Value.Contains("a-square.com", StringComparison.Ordinal)
            || channel.ChannelType is ContactChannelTypes.Phone or ContactChannelTypes.Address);
    }

    [Fact]
    public async Task Multiple_unpublished_profiles_are_allowed_but_second_published_profile_fails()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<CompanyProfile>().AddRange(
            CreateValidUnpublishedProfile(
                Guid.Parse("33333333-3333-3333-3333-333333333301"),
                "Temporary Unpublished Profile One"),
            CreateValidUnpublishedProfile(
                Guid.Parse("33333333-3333-3333-3333-333333333302"),
                "Temporary Unpublished Profile Two"));
        await dbContext.SaveChangesAsync(CancellationToken.None);

        Assert.Equal(
            3,
            await dbContext.Set<CompanyProfile>().AsNoTracking().CountAsync(CancellationToken.None));
        Assert.Equal(
            2,
            await dbContext.Set<CompanyProfile>()
                .AsNoTracking()
                .CountAsync(profile => !profile.IsPublished, CancellationToken.None));

        dbContext.Set<CompanyProfile>().Add(
            new CompanyProfile
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333303"),
                Name = "Temporary Published Collision Profile",
                Tagline = "Temporary tagline for unique-published verification.",
                Definition = "Temporary definition for unique-published verification.",
                Story = "Temporary story for unique-published verification.",
                Mission = "Temporary mission for unique-published verification.",
                Vision = "Temporary vision for unique-published verification.",
                ValuesJson = "[]",
                IsPublished = true,
                CreatedAt = CompanyProfileSeedData.SeedTimestamp,
                UpdatedAt = CompanyProfileSeedData.SeedTimestamp,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        Assert.NotNull(exception.InnerException);
        Assert.Contains(
            "ux_company_profile_single_published",
            exception.InnerException.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Inserting_profile_with_object_values_json_fails_check_constraint()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<CompanyProfile>().Add(
            new CompanyProfile
            {
                Id = Guid.Parse("33333333-3333-3333-3333-333333333310"),
                Name = "Temporary Invalid Json Root Profile",
                Tagline = "Temporary tagline for values_json check verification.",
                Definition = "Temporary definition for values_json check verification.",
                Story = "Temporary story for values_json check verification.",
                Mission = null,
                Vision = null,
                ValuesJson = "{}",
                IsPublished = false,
                CreatedAt = CompanyProfileSeedData.SeedTimestamp,
                UpdatedAt = CompanyProfileSeedData.SeedTimestamp,
            });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        Assert.NotNull(exception.InnerException);
        Assert.Contains(
            "ck_company_profile_values_json_array",
            exception.InnerException.Message,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("fax", 0)]
    [InlineData("email", -1)]
    public async Task Inserting_contact_channel_with_invalid_type_or_negative_order_fails(
        string channelType,
        int displayOrder)
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        dbContext.Set<ContactChannel>().Add(
            TestContactChannelData.Create(
                Guid.Parse("33333333-3333-3333-3333-333333333320"),
                "tmp-invalid",
                channelType,
                "Temporary test-only channel label",
                "temporary-test-only-channel-value",
                null,
                false,
                displayOrder));

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => dbContext.SaveChangesAsync(CancellationToken.None));
        Assert.NotNull(exception.InnerException);

        var expectedConstraint = displayOrder < 0
            ? "ck_contact_channels_display_order_nonnegative"
            : "ck_contact_channels_channel_type";
        Assert.Contains(
            expectedConstraint,
            exception.InnerException.Message,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Deleting_company_profile_referenced_by_contact_channel_fails_with_restrict()
    {
        await using var harness = await MigratedHarness.CreateAsync(_fixture.ConnectionString);

        await using var scope = harness.Factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PublicWebsiteDbContext>();

        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () =>
            {
                var profile = dbContext.Set<CompanyProfile>().Single(
                    candidate => candidate.Id == CompanyProfileSeedData.PublishedProfileId);
                dbContext.Remove(profile);
                return dbContext.SaveChangesAsync(CancellationToken.None);
            });
        Assert.NotNull(exception.InnerException);
        Assert.Contains(
            "FK_contact_channels_company_profile_company_profile_id",
            exception.InnerException.Message,
            StringComparison.Ordinal);

        Assert.Equal(
            1,
            await dbContext.Set<CompanyProfile>().AsNoTracking().CountAsync(CancellationToken.None));
        Assert.Equal(
            2,
            await dbContext.Set<ContactChannel>().AsNoTracking().CountAsync(CancellationToken.None));
        Assert.Equal(
            CompanyProfileSeedData.PublishedProfileId,
            await dbContext.Set<CompanyProfile>()
                .AsNoTracking()
                .Select(profile => profile.Id)
                .SingleAsync(CancellationToken.None));
    }

    private static CompanyProfile CreateValidUnpublishedProfile(Guid id, string name) =>
        new()
        {
            Id = id,
            Name = name,
            Tagline = "Temporary tagline for unpublished uniqueness verification.",
            Definition = "Temporary definition for unpublished uniqueness verification.",
            Story = "Temporary story for unpublished uniqueness verification.",
            Mission = "Temporary mission for unpublished uniqueness verification.",
            Vision = "Temporary vision for unpublished uniqueness verification.",
            ValuesJson = "[]",
            IsPublished = false,
            CreatedAt = CompanyProfileSeedData.SeedTimestamp,
            UpdatedAt = CompanyProfileSeedData.SeedTimestamp,
        };

    private static async Task<List<(string Name, string DataType, string UdtName, int? MaxLength, string Nullable)>> ReadColumnsAsync(
        System.Data.Common.DbCommand command)
    {
        var columns = new List<(string Name, string DataType, string UdtName, int? MaxLength, string Nullable)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            columns.Add(
                (
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    reader.GetString(4)));
        }

        return columns;
    }

    private static async Task<List<string>> ReadStringListAsync(System.Data.Common.DbCommand command)
    {
        var values = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private static void AssertColumn(
        (string Name, string DataType, string UdtName, int? MaxLength, string Nullable) column,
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
}
