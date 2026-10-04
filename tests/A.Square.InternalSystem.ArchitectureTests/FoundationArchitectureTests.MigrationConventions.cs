using System.Text.RegularExpressions;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace A.Square.InternalSystem.ArchitectureTests;

/// <summary>
/// D-033: every primary key and foreign key is named, and every row version is a Guid. Checked against the built
/// model and against the generated migration files (InitialInternalFoundation is main's and is never edited).
/// </summary>
public sealed partial class FoundationArchitectureTests
{
    private const string InitialMigrationFilePrefix = "20260903050237_InitialInternalFoundation";

    [Fact]
    public void Model_names_every_primary_key_and_foreign_key_and_uses_guid_row_versions()
    {
        var options = new DbContextOptionsBuilder<InternalSystemDbContext>()
            .UseNpgsql("Host=localhost;Database=architecture_tests")
            .Options;
        using var context = new InternalSystemDbContext(options, InternalModelConfigurationCatalog.CreateApprovedContributors());
        var model = ((IInfrastructure<IServiceProvider>)context).Instance
            .GetService(typeof(IDesignTimeModel)) is IDesignTimeModel designTime
            ? designTime.Model
            : throw new InvalidOperationException("Design-time model is unavailable.");

        var entities = model.GetEntityTypes().Where(entity => entity.GetTableName() is not null).ToArray();
        Assert.NotEmpty(entities);

        var unnamedKeys = entities
            .SelectMany(entity => entity.GetKeys().Select(key => (Table: entity.GetTableName(), Name: key.GetName())))
            .Where(key => key.Name is null || !key.Name.StartsWith("pk_", StringComparison.Ordinal) && !key.Name.StartsWith("ak_", StringComparison.Ordinal))
            .ToArray();
        Assert.True(unnamedKeys.Length == 0, "Unnamed keys: " + string.Join(", ", unnamedKeys.Select(key => $"{key.Table}:{key.Name}")));

        var unnamedForeignKeys = entities
            .SelectMany(entity => entity.GetForeignKeys().Select(key => (Table: entity.GetTableName(), Name: key.GetConstraintName())))
            .Where(key => key.Name is null || !key.Name.StartsWith("fk_", StringComparison.Ordinal))
            .ToArray();
        Assert.True(
            unnamedForeignKeys.Length == 0,
            "Unnamed foreign keys: " + string.Join(", ", unnamedForeignKeys.Select(key => $"{key.Table}:{key.Name}")));

        var longRowVersions = entities
            .SelectMany(entity => entity.GetProperties().Select(property => (Table: entity.GetTableName(), Property: property)))
            .Where(item => item.Property.Name == "RowVersion" && item.Property.ClrType != typeof(Guid))
            .Select(item => item.Table)
            .ToArray();
        Assert.True(longRowVersions.Length == 0, "Non-Guid row versions: " + string.Join(", ", longRowVersions));
    }

    [Fact]
    public void Generated_migrations_and_snapshot_have_no_default_named_keys_or_long_row_versions()
    {
        var migrationsDirectory = Path.Combine(
            FindRepositoryRoot(),
            "src",
            "Infrastructure",
            "A.Square.InternalSystem.Persistence",
            "Migrations");

        var files = Directory.GetFiles(migrationsDirectory, "*.cs")
            .Where(path => !Path.GetFileName(path).StartsWith(InitialMigrationFilePrefix, StringComparison.Ordinal))
            .ToArray();
        Assert.NotEmpty(files);

        var defaultConstraintName = new Regex(@"""(PK|FK|AK)_[A-Za-z0-9_]+""", RegexOptions.CultureInvariant);
        var longRowVersion = new Regex(
            @"row_version\s*=\s*table\.Column<long>|Property<long>\(""RowVersion""\)|name:\s*""row_version""[^;]*?type:\s*""bigint""",
            RegexOptions.CultureInvariant | RegexOptions.Singleline);

        var violations = new List<string>();
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            violations.AddRange(defaultConstraintName.Matches(text).Select(match => $"{Path.GetFileName(file)}: {match.Value}"));
            violations.AddRange(longRowVersion.Matches(text).Select(match => $"{Path.GetFileName(file)}: long row version"));
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations.Distinct()));
    }
}
