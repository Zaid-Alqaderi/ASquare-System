using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace A.Square.InternalApi.Host;

internal static class InternalApiProblemDetails
{
    internal static string? ErrorCodeFor(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => InternalApiErrorCodes.Validation,
        StatusCodes.Status401Unauthorized => InternalApiErrorCodes.AuthenticationRequired,
        StatusCodes.Status403Forbidden => InternalApiErrorCodes.Forbidden,
        StatusCodes.Status404NotFound => InternalApiErrorCodes.NotFound,
        StatusCodes.Status500InternalServerError => InternalApiErrorCodes.Unexpected,
        StatusCodes.Status503ServiceUnavailable => InternalApiErrorCodes.DependencyUnavailable,
        _ => null,
    };

    internal static IActionResult InvalidModelState(ActionContext context)
    {
        var factory = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();
        var problem = factory.CreateValidationProblemDetails(
            context.HttpContext,
            context.ModelState,
            statusCode: StatusCodes.Status400BadRequest,
            title: "One or more validation errors occurred.");
        problem.Extensions["errorCode"] = InternalApiErrorCodes.Validation;
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        return new BadRequestObjectResult(problem)
        {
            ContentTypes = { "application/problem+json" },
        };
    }
}
