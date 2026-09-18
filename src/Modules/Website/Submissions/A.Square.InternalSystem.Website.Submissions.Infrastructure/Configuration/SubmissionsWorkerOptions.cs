namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;

public sealed class SubmissionsWorkerOptions
{
    public const string SectionName = "Submissions:Workers";

    public int PollIntervalSeconds { get; set; } = 5;

    public int BatchSize { get; set; } = 20;

    public int MaxAttempts { get; set; } = 8;
}
