namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;

/// <summary>
/// Host configuration for public submission channel enablement.
/// Bound from the <c>Submissions</c> appsettings section; defaults fail closed.
/// </summary>
public sealed class SubmissionsOptions
{
    public const string SectionName = "Submissions";

    public SubmissionChannelOptions Careers { get; set; } = new();

    public SubmissionChannelOptions ServiceRequests { get; set; } = new();

    public SubmissionChannelOptions MeetingBookings { get; set; } = new();
}

public sealed class SubmissionChannelOptions
{
    public bool Enabled { get; set; }
}
