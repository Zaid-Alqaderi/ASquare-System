namespace A.Square.InternalSystem.Website.Submissions.Domain;

public sealed class NotificationOutbox
{
    public Guid Id { get; set; }

    public required string NotificationType { get; set; }

    public required string Recipient { get; set; }

    public required string AggregateType { get; set; }

    public Guid AggregateId { get; set; }

    public required string PayloadJson { get; set; }

    public required string Status { get; set; }

    public int AttemptCount { get; set; }

    public DateTimeOffset NextAttemptAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? SentAt { get; set; }

    /// <summary>When a worker claimed the row (status Processing); cleared when processing ends. Used for stale-claim recovery.</summary>
    public DateTimeOffset? ClaimedAt { get; set; }

    public string? LastError { get; set; }
}
