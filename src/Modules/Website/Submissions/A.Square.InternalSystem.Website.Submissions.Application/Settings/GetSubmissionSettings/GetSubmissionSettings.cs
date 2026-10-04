using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.Ports;

namespace A.Square.InternalSystem.Website.Submissions.Application.Settings.GetSubmissionSettings;

public interface IGetSubmissionSettings
{
    Task<SubmissionSettingsDto> ExecuteAsync(CancellationToken cancellationToken);
}

public sealed class GetSubmissionSettingsHandler(ISubmissionSettingsQueries queries) : IGetSubmissionSettings
{
    public Task<SubmissionSettingsDto> ExecuteAsync(CancellationToken cancellationToken) =>
        queries.GetAsync(cancellationToken);
}
