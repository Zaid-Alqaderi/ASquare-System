using System.Reflection;
using Microsoft.EntityFrameworkCore.Storage;

namespace A.Square.PublicApi.IntegrationTests;

/// <summary>
/// Pinned-version evidence for EF Core 10.0.10 external transaction enlistment. Production code
/// must not reflect on EF private fields; only integration tests may assert this metadata.
/// </summary>
internal static class EfCore10TransactionOwnershipAssertions
{
    private static readonly FieldInfo? TransactionOwnedField = typeof(RelationalTransaction)
        .GetField("_transactionOwned", BindingFlags.Instance | BindingFlags.NonPublic);

    internal static void AssertTransactionIsExternallyOwned(IDbContextTransaction transaction)
    {
        Assert.NotNull(transaction);
        Assert.True(
            TryReadTransactionOwned(transaction, out var owned),
            "Expected EF Core 10.0.10 RelationalTransaction._transactionOwned metadata.");
        Assert.False(owned);
    }

    private static bool TryReadTransactionOwned(IDbContextTransaction transaction, out bool owned)
    {
        owned = true;
        if (TransactionOwnedField is null)
        {
            return false;
        }

        var value = TransactionOwnedField.GetValue(transaction);
        if (value is not bool flag)
        {
            return false;
        }

        owned = flag;
        return true;
    }
}
