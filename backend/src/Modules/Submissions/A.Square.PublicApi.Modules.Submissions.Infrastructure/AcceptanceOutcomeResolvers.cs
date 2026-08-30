using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class CareerAcceptanceOutcomeResolver : ICareerAcceptanceOutcomeResolver
{
    private readonly IServiceScopeFactory _scopeFactory;

    public CareerAcceptanceOutcomeResolver(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<CareerApplicationAcceptanceRecord?> FindFreshAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<ICareerApplicationAcceptanceStore>();
        return await store.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
    }
}

internal sealed class ServiceRequestAcceptanceOutcomeResolver : IServiceRequestAcceptanceOutcomeResolver
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ServiceRequestAcceptanceOutcomeResolver(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory;
    }

    public async Task<ServiceRequestAcceptanceRecord?> FindFreshAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IServiceRequestAcceptanceStore>();
        return await store.FindByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
    }
}
