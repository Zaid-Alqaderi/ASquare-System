using Microsoft.Extensions.DependencyInjection;

namespace A.Square.InternalSystem.Submissions.Api;

public static class InternalSubmissionsApiServiceCollectionExtensions
{
    public static IMvcBuilder AddInternalSubmissionsApi(this IMvcBuilder builder)
    {
        return builder.AddApplicationPart(typeof(InternalSubmissionsController).Assembly);
    }
}

