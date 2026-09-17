using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalApi.Modules.ContentGovernance.Api;

public static class ContentGovernanceApiServiceCollectionExtensions
{
    public static IMvcBuilder AddContentGovernanceInternalApi(this IMvcBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddApplicationPart(typeof(ContentGovernanceApiServiceCollectionExtensions).Assembly);
    }
}
