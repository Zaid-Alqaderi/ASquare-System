namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface IGetSubmissionSettingsQuery
{
    SubmissionSettingsResult Execute();
}

public sealed class SubmissionSettingsResult
{
    public required bool CanProduceRepresentation { get; init; }

    public SubmissionSettingsDto? Settings { get; init; }
}
