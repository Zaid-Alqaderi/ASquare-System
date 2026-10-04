namespace A.Square.InternalSystem.Website.Submissions.Domain;

public static class MeetingBookingDurations
{
    public const int ThirtyMinutes = 30;
    public const int SixtyMinutes = 60;

    public static readonly IReadOnlyList<int> All =
    [
        ThirtyMinutes,
        SixtyMinutes,
    ];
}
