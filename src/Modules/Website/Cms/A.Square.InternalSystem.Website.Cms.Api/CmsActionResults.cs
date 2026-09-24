using A.Square.InternalSystem.Website.Cms.Application;
using A.Square.InternalSystem.Website.Cms.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Website.Cms.Api;

internal static class CmsActionResults
{
    public static IActionResult From<T>(CmsResult<T> result)
    {
        if (result.Succeeded)
        {
            return new OkObjectResult(result.Value);
        }

        return Failure(result.ErrorCode!, result.ErrorDetail!, result.Conflict);
    }

    private static ObjectResult Failure(string errorCode, string detail, object? conflict)
    {
        var status = errorCode switch
        {
            CmsErrorCodes.Unauthorized => StatusCodes.Status401Unauthorized,
            CmsErrorCodes.Forbidden => StatusCodes.Status403Forbidden,
            CmsErrorCodes.NotFound => StatusCodes.Status404NotFound,
            CmsErrorCodes.Conflict => StatusCodes.Status409Conflict,
            CmsErrorCodes.Validation => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status400BadRequest,
        };

        var problem = new ProblemDetails
        {
            Status = status,
            Title = errorCode,
            Detail = detail,
        };
        if (conflict is not null)
        {
            problem.Extensions["conflict"] = conflict;
        }

        return new ObjectResult(problem) { StatusCode = status };
    }
}
