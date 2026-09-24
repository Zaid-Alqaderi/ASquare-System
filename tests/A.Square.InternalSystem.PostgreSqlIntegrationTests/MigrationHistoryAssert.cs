using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

/// <summary>
/// Asserts the applied migration history against the migration chain compiled into the assembly,
/// so proof tests do not hard-code an ordinal that goes stale whenever another module adds a migration.
/// </summary>
internal static class MigrationHistoryAssert
{
    /// <summary>
    /// The applied history must be exactly the ordered chain up to and including
    /// <paramref name="throughMigrationId"/>, or the entire chain (head) when it is null.
    /// </summary>
    public static void AppliedThrough(
        DbContext database,
        IEnumerable<string> applied,
        string? throughMigrationId = null)
    {
        var chain = database.Database.GetMigrations().ToList();
        if (throughMigrationId is not null)
        {
            var ordinal = chain.IndexOf(throughMigrationId);
            Assert.True(ordinal >= 0, $"Migration '{throughMigrationId}' is not in the compiled migration chain.");
            chain = chain.Take(ordinal + 1).ToList();
        }

        Assert.Equal(chain, applied.ToList());
    }
}
