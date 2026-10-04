namespace A.Square.InternalSystem.Calendar.Application;

/// <summary>One busy instant range, half-open <c>[StartsAt, EndsAt)</c>. Carries no id, title or type on purpose (D-043).</summary>
public sealed record CalendarBusyRange(DateTimeOffset StartsAt, DateTimeOffset EndsAt);

/// <summary>
/// The times internal meetings occupy, for public meeting availability (D-043): scheduled, timed
/// <c>DepartmentMeeting</c>, <c>ClientMeeting</c> and <c>OnSiteMeeting</c> entries only.
/// </summary>
public interface ICalendarBusyTimeReader
{
    /// <summary>Busy ranges that overlap <c>[from, to)</c>, ascending by start.</summary>
    Task<IReadOnlyList<CalendarBusyRange>> GetBusyRangesAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken = default);
}
