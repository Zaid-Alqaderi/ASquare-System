namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;

public sealed class SubmissionsWorkerOptions
{
    public const string SectionName = "Submissions:Workers";

    /// <summary>
    /// When false, the notification outbox and attachment scan hosted services do not poll. Disable on any host that
    /// shares a database with another host that is not meant to deliver email or scan files (e.g. test hosts).
    /// </summary>
    public bool Enabled { get; set; } = true;

    public int PollIntervalSeconds { get; set; } = 5;

    public int BatchSize { get; set; } = 20;

    public int MaxAttempts { get; set; } = 8;

    /// <summary>Minutes a row may stay in Processing before it is treated as abandoned and reset to Pending.</summary>
    public int ProcessingTimeoutMinutes { get; set; } = 5;
}
