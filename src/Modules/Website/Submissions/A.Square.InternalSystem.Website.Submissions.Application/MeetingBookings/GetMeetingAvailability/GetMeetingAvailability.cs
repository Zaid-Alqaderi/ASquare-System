namespace A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.GetMeetingAvailability;

/// <summary>Whether one bookable start time on the requested date is still free.</summary>
public sealed record MeetingAvailabilitySlotDto(string StartTime, bool Available);

public sealed record MeetingAvailabilityDto(
    string Date,
    int DurationMinutes,
    IReadOnlyList<MeetingAvailabilitySlotDto> Slots);

public abstract record GetMeetingAvailabilityResult;

public sealed record GetMeetingAvailabilitySuccess(MeetingAvailabilityDto Availability) : GetMeetingAvailabilityResult;

public sealed record GetMeetingAvailabilityFailure(int Status, string Title, string Detail) : GetMeetingAvailabilityResult;

public interface IGetMeetingAvailability
{
    /// <summary>
    /// The slots of one day: the global schedule's windows for that weekday, minus past times and already-booked times.
    /// When meetings are switched off no slot is available; a day outside the booking horizon or every window lists none.
    /// </summary>
    Task<GetMeetingAvailabilityResult> ExecuteAsync(
        string? date,
        string? durationMinutes,
        CancellationToken cancellationToken);
}
