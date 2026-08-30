namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class CareerApplicationAcceptanceCommand
{
    public required Guid IdempotencyKey { get; init; }

    public required string OpportunitySlug { get; init; }

    public required IReadOnlyDictionary<string, string> ScalarFields { get; init; }

    public required InspectedUpload Cv { get; init; }

    public required string CorrelationId { get; init; }
}

public interface IAcceptCareerApplication
{
    Task<SubmissionAcceptedDto> ExecuteAsync(
        CareerApplicationAcceptanceCommand command,
        CancellationToken cancellationToken);
}
