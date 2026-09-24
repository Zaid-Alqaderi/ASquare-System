using A.Square.InternalSystem.Website.Submissions.Application.Contracts;

namespace A.Square.InternalSystem.Website.Submissions.Application.CareerApplications.AcceptCareerApplication;

public sealed record AcceptCareerApplicationCommand(
    string Slug,
    AcceptCareerApplicationRequest Body,
    CvFileUpload Cv,
    Guid IdempotencyKey,
    string? TurnstileToken,
    string? CorrelationId);

public abstract record AcceptCareerApplicationResult;

public sealed record AcceptCareerApplicationSuccess(SubmissionAcceptedDto Response, bool AlreadyAccepted)
    : AcceptCareerApplicationResult;

public sealed record AcceptCareerApplicationFailure(int Status, string Title, string Detail)
    : AcceptCareerApplicationResult;

public interface IAcceptCareerApplication
{
    Task<AcceptCareerApplicationResult> ExecuteAsync(
        AcceptCareerApplicationCommand command,
        CancellationToken cancellationToken);
}
