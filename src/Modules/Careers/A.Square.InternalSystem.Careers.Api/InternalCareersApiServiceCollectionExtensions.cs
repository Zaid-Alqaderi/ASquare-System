using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Careers.Api;

public static class InternalCareersApiServiceCollectionExtensions
{
    public static IMvcBuilder AddInternalCareersApi(this IMvcBuilder builder)
    {
        builder.AddApplicationPart(typeof(InternalCareersApiServiceCollectionExtensions).Assembly);
        return builder;
    }
}

