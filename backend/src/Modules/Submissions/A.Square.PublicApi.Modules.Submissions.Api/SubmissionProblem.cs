using A.Square.PublicApi.Modules.Submissions.Application;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.PublicApi.Modules.Submissions.Api;

internal static class SubmissionProblem
{
    public static IActionResult From(HttpContext httpContext, SubmissionException exception)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        var status = exception.Kind switch
        {
            SubmissionFailureKind.Validation => StatusCodes.Status400BadRequest,
            SubmissionFailureKind.FileTooLarge => StatusCodes.Status413PayloadTooLarge,
            SubmissionFailureKind.FileType => StatusCodes.Status415UnsupportedMediaType,
            SubmissionFailureKind.RateLimited => StatusCodes.Status429TooManyRequests,
            SubmissionFailureKind.IdempotencyConflict
                or SubmissionFailureKind.OpportunityClosed
                or SubmissionFailureKind.SelectionStale => StatusCodes.Status409Conflict,
            SubmissionFailureKind.SurfaceDisabled
                or SubmissionFailureKind.DependencyUnavailable => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError,
        };

        if (exception.RetryAfterSeconds is int retryAfter)
        {
            httpContext.Response.Headers.RetryAfter = retryAfter.ToString();
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = exception.Title,
        };
        problem.Extensions["errorCode"] = exception.ErrorCode;
        problem.Extensions["traceId"] = httpContext.TraceIdentifier;

        return new ObjectResult(problem)
        {
            StatusCode = status,
            ContentTypes = { "application/problem+json" },
        };
    }
}
