namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class ServiceRequestAcceptanceCommand
{
    public required Guid IdempotencyKey { get; init; }

    public required IReadOnlyDictionary<string, string> ScalarFields { get; init; }

    public required IReadOnlyList<InspectedUpload> Attachments { get; init; }

    public required string CorrelationId { get; init; }
}

public interface IAcceptServiceRequest
{
    Task<SubmissionAcceptedDto> ExecuteAsync(
        ServiceRequestAcceptanceCommand command,
        CancellationToken cancellationToken);
}
