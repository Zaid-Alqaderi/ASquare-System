namespace A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.GetMeetingAvailableDates;

/// <summary>The dates in <c>[From, To]</c> that still have at least one free slot of <c>DurationMinutes</c>, ascending.</summary>
public sealed record MeetingAvailableDatesDto(
    string From,
    string To,
    int DurationMinutes,
    IReadOnlyList<string> Dates);

public abstract record GetMeetingAvailableDatesResult;

public sealed record GetMeetingAvailableDatesSuccess(MeetingAvailableDatesDto AvailableDates) : GetMeetingAvailableDatesResult;

public sealed record GetMeetingAvailableDatesFailure(int Status, string Title, string Detail) : GetMeetingAvailableDatesResult;

public interface IGetMeetingAvailableDates
{
    /// <summary>Longest range one request may cover: a six-week month grid plus slack.</summary>
    public const int MaxRangeDays = 62;

    /// <summary>
    /// The days of a range that the public calendar may offer: a date is listed only when it is within the booking horizon
    /// (the coming week), the global schedule opens its weekday, and at least one slot on it is in the future and not booked. When meetings are switched off, no date is listed.
    /// </summary>
    Task<GetMeetingAvailableDatesResult> ExecuteAsync(
        string? from,
        string? to,
        string? durationMinutes,
        CancellationToken cancellationToken);
}
