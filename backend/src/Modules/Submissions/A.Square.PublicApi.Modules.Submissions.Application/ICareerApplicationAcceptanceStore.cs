using A.Square.PublicApi.Modules.Submissions.Domain;

namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class CareerApplicationAcceptanceRecord
{
    public required CareerApplication Application { get; init; }

    public required CvFile Cv { get; init; }
}

public interface ICareerApplicationAcceptanceStore
{
    Task<CareerApplicationAcceptanceRecord?> FindByIdempotencyKeyAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken);

    Task<CareerApplicationAcceptanceRecord> InsertAsync(
        CareerApplicationAcceptanceInsertRequest request,
        CancellationToken cancellationToken);
}

public sealed class CareerApplicationAcceptanceInsertRequest
{
    public required CareerApplication Application { get; init; }

    public required CvFile Cv { get; init; }

    public required NotificationOutbox Receipt { get; init; }

    public required string OpportunitySlug { get; init; }

    public required Func<CareerApplication, NotificationOutbox> RebuildReceipt { get; init; }
}
