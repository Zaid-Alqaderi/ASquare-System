using A.Square.InternalSystem.Website.Submissions.Application.Contracts;

namespace A.Square.InternalSystem.Website.Submissions.Application.ServiceRequests.AcceptServiceRequest;

public sealed record AcceptServiceRequestCommand(
    AcceptServiceRequestRequest Body,
    IReadOnlyList<ServiceRequestAttachmentUpload> Attachments,
    Guid IdempotencyKey,
    string? TurnstileToken,
    string? CorrelationId);

public abstract record AcceptServiceRequestResult;

public sealed record AcceptServiceRequestSuccess(SubmissionAcceptedDto Response, bool AlreadyAccepted)
    : AcceptServiceRequestResult;

public sealed record AcceptServiceRequestFailure(int Status, string Title, string Detail)
    : AcceptServiceRequestResult;

public interface IAcceptServiceRequest
{
    Task<AcceptServiceRequestResult> ExecuteAsync(
        AcceptServiceRequestCommand command,
        CancellationToken cancellationToken);
}
