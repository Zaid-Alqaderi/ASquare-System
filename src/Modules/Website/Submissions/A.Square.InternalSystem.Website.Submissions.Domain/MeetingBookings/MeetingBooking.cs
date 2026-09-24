namespace A.Square.InternalSystem.Website.Submissions.Domain;

public sealed class MeetingBooking
{
    public Guid Id { get; set; }

    public required string ReferenceCode { get; set; }

    public Guid IdempotencyKey { get; set; }

    public required string RequestFingerprint { get; set; }

    public required string RequesterName { get; set; }

    public required string Email { get; set; }

    public required string Topic { get; set; }

    public string? Notes { get; set; }

    public Guid MeetingTypeId { get; set; }

    public Guid? ServiceRequestId { get; set; }

    public int DurationMinutes { get; set; }

    public DateOnly ScheduledDate { get; set; }

    public TimeOnly StartTime { get; set; }

    public required string SecurityStatus { get; set; }

    public string? BusinessStatus { get; set; }

    public DateTimeOffset PrivacyConsentAt { get; set; }

    public required string PrivacyPolicyVersion { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
