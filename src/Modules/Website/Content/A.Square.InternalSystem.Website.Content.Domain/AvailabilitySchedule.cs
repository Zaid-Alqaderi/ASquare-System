using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace A.Square.InternalSystem.Website.Content.Domain;

/// <summary>One recurring weekly window: a day of week (0 = Sunday) and a local start/end time.</summary>
public sealed record AvailabilityWindow(
    [property: JsonPropertyName("dayOfWeek")] int DayOfWeek,
    [property: JsonPropertyName("start")] string Start,
    [property: JsonPropertyName("end")] string End);

/// <summary>
/// The one global availability schedule shared by meetings, service requests and career applications: weekly windows in
/// a single business time zone. Pure logic, no I/O. A schedule that cannot be read (bad zone or JSON) is closed, never open.
/// </summary>
public sealed class AvailabilitySchedule
{
    public const int SlotStepMinutes = 30;
    public const int MaxWindows = 28;

    /// <summary>How many days ahead (today included) the public calendar offers when the panel has not set it.</summary>
    public const int DefaultBookingHorizonDays = 7;
    public const int MinBookingHorizonDays = 1;
    public const int MaxBookingHorizonDays = 90;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly List<(int Day, TimeOnly Start, TimeOnly End)> _windows;
    private readonly TimeZoneInfo? _zone;

    private AvailabilitySchedule(
        string timeZoneId,
        TimeZoneInfo? zone,
        List<(int Day, TimeOnly Start, TimeOnly End)> windows,
        int bookingHorizonDays)
    {
        TimeZoneId = timeZoneId.Trim();
        _zone = zone;
        _windows = windows;
        BookingHorizonDays = bookingHorizonDays;
    }

    /// <summary>How many days ahead, today included, the public calendar offers (set in the Websites panel).</summary>
    public int BookingHorizonDays { get; }

    public static bool IsValidBookingHorizon(int days) => days is >= MinBookingHorizonDays and <= MaxBookingHorizonDays;

    /// <summary>The IANA zone id the schedule was configured with (also when the zone could not be resolved).</summary>
    public string TimeZoneId { get; }

    public bool IsReadable => _zone is not null;

    public static AvailabilitySchedule From(
        string timeZoneId,
        string? windowsJson,
        int bookingHorizonDays = DefaultBookingHorizonDays)
    {
        var zone = TryFindZone(timeZoneId);
        return new AvailabilitySchedule(
            timeZoneId ?? string.Empty,
            zone,
            zone is null ? [] : ParseWindows(windowsJson),
            IsValidBookingHorizon(bookingHorizonDays) ? bookingHorizonDays : DefaultBookingHorizonDays);
    }

    /// <summary>Validates windows supplied by an admin; returns the normalized, sorted list or the first error.</summary>
    public static bool TryNormalize(
        IReadOnlyList<AvailabilityWindow>? windows,
        out IReadOnlyList<AvailabilityWindow> normalized,
        out string? error)
    {
        normalized = [];
        error = null;
        windows ??= [];
        if (windows.Count > MaxWindows)
        {
            error = $"At most {MaxWindows} availability windows are allowed.";
            return false;
        }

        var parsed = new List<(int Day, TimeOnly Start, TimeOnly End)>();
        foreach (var window in windows)
        {
            if (window.DayOfWeek is < 0 or > 6)
            {
                error = "dayOfWeek must be 0 (Sunday) to 6 (Saturday).";
                return false;
            }

            if (!TryTime(window.Start, out var start) || !TryTime(window.End, out var end))
            {
                error = "start and end must be HH:mm times.";
                return false;
            }

            if (end <= start)
            {
                error = "Each window must end after it starts.";
                return false;
            }

            parsed.Add((window.DayOfWeek, start, end));
        }

        parsed.Sort((a, b) => a.Day != b.Day ? a.Day.CompareTo(b.Day) : a.Start.CompareTo(b.Start));
        for (var i = 1; i < parsed.Count; i++)
        {
            if (parsed[i].Day == parsed[i - 1].Day && parsed[i].Start < parsed[i - 1].End)
            {
                error = "Windows on the same day must not overlap.";
                return false;
            }
        }

        normalized = parsed.Select(w => Format(w.Day, w.Start, w.End)).ToArray();
        return true;
    }

    public static string Serialize(IEnumerable<AvailabilityWindow> windows) =>
        JsonSerializer.Serialize(windows, Json);

    public static bool IsValidTimeZone(string? timeZoneId) => timeZoneId is not null && TryFindZone(timeZoneId) is not null;

    public IReadOnlyList<AvailabilityWindow> Windows =>
        _windows.Select(w => Format(w.Day, w.Start, w.End)).ToArray();

    /// <summary>The business-zone local date and time for an instant.</summary>
    public DateTime ToLocal(DateTimeOffset instant) =>
        _zone is null ? instant.UtcDateTime : TimeZoneInfo.ConvertTime(instant, _zone).DateTime;

    /// <summary>Whether the date is between today and today + <see cref="BookingHorizonDays"/> - 1 in the business zone.</summary>
    public bool IsWithinBookingHorizon(DateOnly date, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(ToLocal(now));
        return date >= today && date < today.AddDays(BookingHorizonDays);
    }

    /// <summary>Whether the local moment falls inside any window (start inclusive, end exclusive).</summary>
    public bool IsOpenAt(DateTime local)
    {
        if (_zone is null) return false;
        var time = TimeOnly.FromDateTime(local);
        var day = (int)local.DayOfWeek;
        return _windows.Any(w => w.Day == day && time >= w.Start && time < w.End);
    }

    /// <summary>Whether a meeting of <paramref name="durationMinutes"/> starting at that local time sits fully in one window, on the slot grid.</summary>
    public bool FitsMeeting(DateOnly date, TimeOnly start, int durationMinutes)
    {
        if (_zone is null) return false;
        var day = (int)date.DayOfWeek;
        var end = start.AddMinutes(durationMinutes);
        if (end <= start) return false; // wrapped past midnight
        return _windows.Any(w =>
            w.Day == day
            && start >= w.Start
            && end <= w.End
            && (int)(start - w.Start).TotalMinutes % SlotStepMinutes == 0);
    }

    /// <summary>Every bookable slot start on that date for that duration, ascending.</summary>
    public IReadOnlyList<TimeOnly> SlotStarts(DateOnly date, int durationMinutes)
    {
        var slots = new List<TimeOnly>();
        if (_zone is null) return slots;
        var day = (int)date.DayOfWeek;
        foreach (var window in _windows.Where(w => w.Day == day))
        {
            for (var start = window.Start; start.AddMinutes(durationMinutes) <= window.End && start.AddMinutes(durationMinutes) > start;
                 start = start.AddMinutes(SlotStepMinutes))
            {
                slots.Add(start);
            }
        }

        return slots;
    }

    private static List<(int Day, TimeOnly Start, TimeOnly End)> ParseWindows(string? json)
    {
        var result = new List<(int, TimeOnly, TimeOnly)>();
        if (string.IsNullOrWhiteSpace(json)) return result;
        try
        {
            var raw = JsonSerializer.Deserialize<List<AvailabilityWindow>>(json, Json) ?? [];
            if (!TryNormalize(raw, out var normalized, out _)) return [];
            foreach (var window in normalized)
            {
                TryTime(window.Start, out var start);
                TryTime(window.End, out var end);
                result.Add((window.DayOfWeek, start, end));
            }
        }
        catch (JsonException)
        {
            return [];
        }

        return result;
    }

    private static AvailabilityWindow Format(int day, TimeOnly start, TimeOnly end) =>
        new(day, start.ToString("HH:mm", CultureInfo.InvariantCulture), end.ToString("HH:mm", CultureInfo.InvariantCulture));

    private static bool TryTime(string? value, out TimeOnly time) =>
        TimeOnly.TryParseExact(value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    private static TimeZoneInfo? TryFindZone(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id.Trim());
        }
        catch (Exception exception) when (exception is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return null;
        }
    }
}
