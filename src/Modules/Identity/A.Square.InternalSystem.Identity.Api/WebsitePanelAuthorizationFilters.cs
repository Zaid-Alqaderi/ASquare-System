using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Identity.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace A.Square.InternalSystem.Identity.Api;

/// <summary>
/// Main Website panel (settings-equivalent surfaces, including the API client): CEO or global Administration.
/// Matches frontend <c>canAccessWebsites</c>.
/// </summary>
public sealed class WebsitePanelAuthorizationFilter(
    ICurrentEmployeeAccessor currentEmployeeAccessor) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var employee = await currentEmployeeAccessor.GetAsync(context.HttpContext.RequestAborted);
        if (employee is null)
        {
            context.Result = Problem(
                IdentityErrorCodes.Unauthorized,
                "Authentication required.",
                StatusCodes.Status401Unauthorized);
            return;
        }

        if (!CmsContentAccess.CanManageWebsitePanel(employee))
        {
            context.Result = Problem(
                IdentityErrorCodes.Forbidden,
                "Website panel access requires CEO or global Administration.",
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

/// <summary>
/// "Open CMS" issuance: CEO, global Administration, Cms.Edit, or Cms.Publish.
/// Matches frontend <c>canAccessCms</c>.
/// </summary>
public sealed class CmsAccessAuthorizationFilter(
    ICurrentEmployeeAccessor currentEmployeeAccessor) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var employee = await currentEmployeeAccessor.GetAsync(context.HttpContext.RequestAborted);
        if (employee is null)
        {
            context.Result = Problem(
                IdentityErrorCodes.Unauthorized,
                "Authentication required.",
                StatusCodes.Status401Unauthorized);
            return;
        }

        if (!CmsContentAccess.CanIssueCmsAccess(employee))
        {
            context.Result = Problem(
                IdentityErrorCodes.Forbidden,
                "CMS access requires CEO, global Administration, or a granted CMS permission.",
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
