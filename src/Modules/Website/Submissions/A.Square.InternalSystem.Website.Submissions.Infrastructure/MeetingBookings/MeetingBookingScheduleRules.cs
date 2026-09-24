using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;

internal static class MeetingBookingScheduleRules
{
    public static string? ValidateScheduleFields(
        string? scheduledDate,
        string? startTime,
        int durationMinutes)
    {
        if (scheduledDate is null
            || !DateOnly.TryParseExact(
                scheduledDate,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _))
        {
            return "scheduledDate must be a valid YYYY-MM-dd date.";
        }

        if (startTime is null
            || !TimeOnly.TryParseExact(
                startTime,
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _))
        {
            return "startTime must be a valid HH:mm time.";
        }

        if (!Domain.MeetingBookingDurations.All.Contains(durationMinutes))
        {
            return "durationMinutes must be one of: 30, 60.";
        }

        return null;
    }

    public static string? ValidateScheduleFields(
        string? scheduledDate,
        string? startTime,
        string? durationMinutesRaw)
    {
        if (durationMinutesRaw is null
            || !int.TryParse(
                durationMinutesRaw,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var durationMinutes))
        {
            return "durationMinutes must be one of: 30, 60.";
        }

        return ValidateScheduleFields(scheduledDate, startTime, durationMinutes);
    }

    public static (DateOnly ScheduledDate, TimeOnly StartTime, int DurationMinutes) ParseSchedule(
        string scheduledDate,
        string startTime,
        int durationMinutes) =>
        (
            DateOnly.ParseExact(scheduledDate, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly.ParseExact(startTime, "HH:mm", CultureInfo.InvariantCulture),
            durationMinutes);

    public static Guid DeriveEmbeddedMeetingIdempotencyKey(Guid serviceRequestIdempotencyKey)
    {
        var hash = SHA256.HashData(
            Encoding.UTF8.GetBytes($"asq:service-request-meeting:{serviceRequestIdempotencyKey:D}"));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x40);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        return new Guid(guidBytes);
    }

    public static string ComputeStandaloneFingerprint(
        Guid idempotencyKey,
        string requesterName,
        string email,
        string topic,
        string? notes,
        string meetingTypeCode,
        int durationMinutes,
        string scheduledDate,
        string startTime,
        bool privacyConsent)
    {
        var material = string.Join(
            '|',
            idempotencyKey.ToString("D"),
            requesterName.Trim(),
            email.Trim().ToLowerInvariant(),
            topic.Trim(),
            (notes ?? string.Empty).Trim(),
            meetingTypeCode,
            durationMinutes.ToString(CultureInfo.InvariantCulture),
            scheduledDate,
            startTime,
            privacyConsent ? "1" : "0");

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material))).ToLowerInvariant();
    }

    public static string ComputeEmbeddedFingerprint(
        Guid idempotencyKey,
        string requesterName,
        string email,
        string topic,
        string? notes,
        int durationMinutes,
        string scheduledDate,
        string startTime)
    {
        var material = string.Join(
            '|',
            "service-meeting-v1",
            idempotencyKey.ToString("D"),
            requesterName.Trim(),
            email.Trim().ToLowerInvariant(),
            topic.Trim(),
            (notes ?? string.Empty).Trim(),
            Domain.MeetingBookingMeetingTypes.Service,
            durationMinutes.ToString(CultureInfo.InvariantCulture),
            scheduledDate,
            startTime);

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material))).ToLowerInvariant();
    }
}
