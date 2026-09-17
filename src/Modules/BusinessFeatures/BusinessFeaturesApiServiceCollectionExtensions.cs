using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.BusinessFeatures;

public static class BusinessFeaturesApiServiceCollectionExtensions
{
    public static IMvcBuilder AddBusinessFeaturesApi(this IMvcBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddApplicationPart(typeof(BusinessFeaturesApiServiceCollectionExtensions).Assembly);
    }
}
