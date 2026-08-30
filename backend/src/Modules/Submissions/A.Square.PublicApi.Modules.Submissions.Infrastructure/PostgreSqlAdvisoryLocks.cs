using System.Data;
using System.Data.Common;
using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal static class PostgreSqlAdvisoryLocks
{
    public static async Task AcquireTransactionScopedAsync(
        DbContext dbContext,
        long lockKey,
        CancellationToken cancellationToken,
        ISubmissionAcceptanceTestCoordination? testCoordination = null)
    {
        var connection = dbContext.Database.GetDbConnection();
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using var command = connection.CreateCommand();
        command.Transaction = dbContext.Database.CurrentTransaction?.GetDbTransaction();
        var commandTimeout = dbContext.Database.GetCommandTimeout();
        if (commandTimeout is not null)
        {
            command.CommandTimeout = commandTimeout.Value;
        }

        command.CommandText = "SELECT pg_advisory_xact_lock(@key);";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@key";
        parameter.Value = lockKey;
        command.Parameters.Add(parameter);
        testCoordination?.NotifyBeforeAdvisoryLock(cancellationToken);
        await command.ExecuteScalarAsync(cancellationToken);

        testCoordination?.NotifyAdvisoryLockAcquired(cancellationToken);
    }

    public static async Task AcquireSortedAsync(
        DbContext dbContext,
        IEnumerable<long> lockKeys,
        CancellationToken cancellationToken,
        ISubmissionAcceptanceTestCoordination? testCoordination = null)
    {
        foreach (var lockKey in lockKeys.OrderBy(value => value))
        {
            await AcquireTransactionScopedAsync(dbContext, lockKey, cancellationToken, testCoordination);
        }
    }
}
