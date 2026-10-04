using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>D-033 M8: the placeholder Careers seed is a script, is idempotent, and satisfies every Careers constraint.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class CareersSeedScriptTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Placeholder_seed_script_is_idempotent_and_valid()
    {
        var script = await File.ReadAllTextAsync(
            Path.Combine(FindRepositoryRoot(), "scripts", "seed-careers-placeholder.sql"),
            TestContext.Current.CancellationToken);
        await using var databaseHandle = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);
        await using var database = databaseHandle.CreateDbContext();

        for (var run = 0; run < 2; run++)
        {
            await database.Database.ExecuteSqlRawAsync(script, TestContext.Current.CancellationToken);
        }

        var rows = await database.Database.SqlQueryRaw<int>(
                "SELECT count(*)::int AS \"Value\" FROM internal.career_opportunities WHERE slug LIKE 'placeholder-%' AND status = 'Open'")
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(3, rows);
        Assert.Equal(
            0,
            await database.Database.SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM internal.career_opportunities WHERE title NOT LIKE '[Placeholder]%'")
                .SingleAsync(TestContext.Current.CancellationToken));
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "A.Square.InternalSystem.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
