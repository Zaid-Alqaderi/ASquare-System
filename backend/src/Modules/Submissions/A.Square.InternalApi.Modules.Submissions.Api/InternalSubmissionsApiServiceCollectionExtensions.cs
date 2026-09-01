using A.Square.InternalApi.Modules.Submissions.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace A.Square.InternalApi.Modules.Submissions.Api;

public static class InternalSubmissionsApiServiceCollectionExtensions
{
    public static IMvcBuilder AddInternalSubmissionsApi(this IMvcBuilder builder)
    {
        builder.Services.TryAddSingleton<ISubmissionManagementService, UnavailableSubmissionManagementService>();
        return builder.AddApplicationPart(typeof(InternalSubmissionsController).Assembly);
    }
}
