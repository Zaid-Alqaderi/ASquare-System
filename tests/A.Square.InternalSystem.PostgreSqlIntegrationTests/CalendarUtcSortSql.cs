using System.Text.RegularExpressions;

namespace A.Square.InternalSystem.PostgreSqlIntegrationTests;

internal static class CalendarUtcSortSql
{
    private static readonly Regex DirectCast = new(
        @"start_date\s*::\s*timestamp(?:\s+without\s+time\s+zone)?\s+AT TIME ZONE 'UTC'",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex CastFunction = new(
        @"CAST\s*\(\s*start_date\s+AS\s+timestamp(?:\s+without\s+time\s+zone)?\s*\)\s+AT TIME ZONE 'UTC'",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex TimezoneFunction = new(
        @"timezone\s*\(\s*'UTC'\s*,\s*(?:CAST\s*\(\s*)?start_date(?:\s+AS\s+timestamp(?:\s+without\s+time\s+zone)?\s*\))?(?:\s*::\s*timestamp(?:\s+without\s+time\s+zone)?)?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Npgsql 10 translates DateOnly.ToDateTime(TimeOnly.MinValue) as start_date + @MinValue
    // (midnight timestamp) and DateTime.SpecifyKind(..., Utc) as AT TIME ZONE 'UTC'.
    private static readonly Regex NpgsqlDatePlusMidnightUtc = new(
        @"\(\s*start_date\s*\+\s*@MinValue\s*\)\s+AT TIME ZONE 'UTC'",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool ContainsExplicitUtcStartDateConversion(string sql)
    {
        var normalized = sql.Replace("\"", string.Empty, StringComparison.Ordinal)
            .Replace("c.", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("e.", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal);

        return DirectCast.IsMatch(normalized)
            || CastFunction.IsMatch(normalized)
            || TimezoneFunction.IsMatch(normalized)
            || NpgsqlDatePlusMidnightUtc.IsMatch(normalized);
    }
}
