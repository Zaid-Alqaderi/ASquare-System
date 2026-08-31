using A.Square.InternalApi.Modules.ContentGovernance.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalApi.Modules.ContentGovernance.Infrastructure;

public static class ContentGovernanceManagementServiceCollectionExtensions
{
    public static IServiceCollection AddContentGovernanceManagement(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IContentMutationReadiness, UnavailableContentMutationReadiness>();
        services.AddScoped<IContentManagementService, ContentManagementService>();
        return services;
    }
}

internal sealed class UnavailableContentMutationReadiness : IContentMutationReadiness
{
    public ValueTask<bool> IsReadyAsync(CancellationToken cancellationToken = default) =>
        ValueTask.FromResult(false);
}
