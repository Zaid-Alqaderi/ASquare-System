using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace A.Square.InternalSystem.Persistence;

/// <summary>
/// Appends FOR UPDATE to SELECTs tagged for Meeting Details parent/details locking
/// without stripping visibility predicates from the generated SQL.
/// Tagged queries require an ambient EF transaction (fail closed).
/// </summary>
public sealed class MeetingDetailsForUpdateCommandInterceptor : DbCommandInterceptor
{
    public const string ParentForUpdateTag = "MeetingDetails.ParentForUpdate";
    public const string DetailsForUpdateTag = "MeetingDetails.DetailsForUpdate";

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        AppendForUpdateIfTagged(command, eventData);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        AppendForUpdateIfTagged(command, eventData);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    private static void AppendForUpdateIfTagged(DbCommand command, CommandEventData eventData)
    {
        var sql = command.CommandText;
        if (!IsMeetingDetailsLockTag(sql))
        {
            return;
        }

        if (eventData.Context?.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Meeting Details visibility-qualified FOR UPDATE queries require an ambient database transaction.");
        }

        if (!sql.Contains("FOR UPDATE", StringComparison.OrdinalIgnoreCase))
        {
            command.CommandText = sql.TrimEnd().TrimEnd(';') + " FOR UPDATE";
        }
    }

    private static bool IsMeetingDetailsLockTag(string sql) =>
        sql.Contains(ParentForUpdateTag, StringComparison.Ordinal) ||
        sql.Contains(DetailsForUpdateTag, StringComparison.Ordinal);
}
