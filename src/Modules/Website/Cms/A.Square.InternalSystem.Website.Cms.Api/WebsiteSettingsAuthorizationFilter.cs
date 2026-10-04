using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Website.Cms.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace A.Square.InternalSystem.Website.Cms.Api;

/// <summary>
/// Website settings panel: CEO or global Administration only. CMS Edit/Publish grants do not open this surface.
/// </summary>
public sealed class WebsiteSettingsAuthorizationFilter(
    ICurrentEmployeeAccessor currentEmployeeAccessor) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var employee = await currentEmployeeAccessor.GetAsync(context.HttpContext.RequestAborted);
        if (employee is null)
        {
            context.Result = Problem(
                CmsErrorCodes.Unauthorized,
                "Authentication required.",
                StatusCodes.Status401Unauthorized);
            return;
        }

        if (!CmsContentAccess.CanManageWebsiteSettings(employee))
        {
            context.Result = Problem(
                CmsErrorCodes.Forbidden,
                "Website settings require CEO or global Administration.",
                StatusCodes.Status403Forbidden);
            return;
        }

        await next();
    }

    private static ObjectResult Problem(string errorCode, string detail, int status) =>
        new(new ProblemDetails
        {
            Status = status,
            Title = errorCode,
            Detail = detail,
        })
        {
            StatusCode = status,
        };
}
