using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>D-033: the regenerated chain (main's Initial plus one migration per module) rolls back and reapplies.</summary>
[Collection(PostgreSqlCollection.Name)]
public sealed class MigrationChainTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Whole_chain_rolls_back_to_initial_and_reapplies_without_drift()
    {
        await using var databaseHandle = await fixture.CreateTestDatabaseAsync(TestContext.Current.CancellationToken);
        await using var database = databaseHandle.CreateDbContext();
        var migrator = database.GetService<IMigrator>();

        await migrator.MigrateAsync(PostgreSqlFixture.InitialInternalFoundationMigrationId, TestContext.Current.CancellationToken);
        var appliedAtInitial = await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);
        Assert.Equal([PostgreSqlFixture.InitialInternalFoundationMigrationId], appliedAtInitial.ToArray());
        Assert.Equal(
            0,
            await database.Database.SqlQueryRaw<int>(
                    "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'internal' AND table_name IN ('chat_conversations', 'services', 'career_opportunities', 'identity_credentials')")
                .SingleAsync(TestContext.Current.CancellationToken));

        await migrator.MigrateAsync(null, TestContext.Current.CancellationToken);

        MigrationHistoryAssert.AppliedThrough(
            database,
            await database.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken));
        Assert.Empty(await database.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
    }
}
