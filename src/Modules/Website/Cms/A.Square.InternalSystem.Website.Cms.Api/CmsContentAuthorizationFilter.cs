using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Website.Cms.Application;
using A.Square.InternalSystem.Website.Cms.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace A.Square.InternalSystem.Website.Cms.Api;

public sealed class CmsContentAuthorizationFilter(ICurrentEmployeeAccessor currentEmployeeAccessor) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var employee = await currentEmployeeAccessor.GetAsync(context.HttpContext.RequestAborted);
        if (employee is null)
        {
            context.Result = Problem(CmsErrorCodes.Unauthorized, "Authentication required.", StatusCodes.Status401Unauthorized);
            return;
        }

        if (!IsAllowed(context, employee))
        {
            context.Result = Problem(
                CmsErrorCodes.Forbidden,
                "Website content editing requires CEO, global Administration or a granted CMS permission.",
                StatusCodes.Status403Forbidden);
            return;
        }

        await next();
    }

    private static bool IsAllowed(ActionExecutingContext context, CurrentEmployeeAuthorizationContext employee)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method))
        {
            return CmsContentAccess.CanAccessWebsiteContent(employee);
        }

        return IsPublishAction(context)
            ? CmsContentAccess.CanPublishWebsiteContent(employee)
            : CmsContentAccess.CanEditWebsiteContent(employee);
    }

    private static bool IsPublishAction(ActionExecutingContext context)
    {
        var template = context.ActionDescriptor.AttributeRouteInfo?.Template;
        return template is not null &&
            template.TrimEnd('/').EndsWith("/publish", StringComparison.OrdinalIgnoreCase);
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
