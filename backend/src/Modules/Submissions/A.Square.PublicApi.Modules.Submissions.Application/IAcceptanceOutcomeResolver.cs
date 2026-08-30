namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Resolves acceptance outcomes using an independent DI scope/DbContext
/// (for ambiguous commit and cancellation paths).
/// </summary>
public interface ICareerAcceptanceOutcomeResolver
{
    Task<CareerApplicationAcceptanceRecord?> FindFreshAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken);
}

public interface IServiceRequestAcceptanceOutcomeResolver
{
    Task<ServiceRequestAcceptanceRecord?> FindFreshAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken);
}
