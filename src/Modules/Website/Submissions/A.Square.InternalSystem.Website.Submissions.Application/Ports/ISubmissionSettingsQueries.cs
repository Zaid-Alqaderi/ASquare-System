using A.Square.InternalSystem.Website.Submissions.Application.Contracts;

namespace A.Square.InternalSystem.Website.Submissions.Application.Ports;

public interface ISubmissionSettingsQueries
{
    Task<SubmissionSettingsDto> GetAsync(CancellationToken cancellationToken);
}
