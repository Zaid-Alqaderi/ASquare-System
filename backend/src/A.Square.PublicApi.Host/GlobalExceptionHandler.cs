using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.PublicApi.Host;

internal sealed class GlobalExceptionHandler(
    ILogger<GlobalExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (IsClientAbortedCancellation(exception, httpContext))
        {
            logger.LogDebug(
                exception,
                "Request aborted for trace {TraceId}",
                httpContext.TraceIdentifier);

            // Client gone / response already started: do not attempt an unsafe write or LogError-as-500.
            if (httpContext.Response.HasStarted)
            {
                return true;
            }

            return true;
        }

        if (IsRequestBodyTooLarge(exception))
        {
            logger.LogWarning(
                "Request body exceeded the configured limit for trace {TraceId}",
                httpContext.TraceIdentifier);

            var tooLarge = new ProblemDetails
            {
                Status = StatusCodes.Status413PayloadTooLarge,
                Title = "The uploaded file exceeds the allowed size.",
            };
            tooLarge.Extensions["errorCode"] = PublicApiErrorCodes.FileTooLarge;
            tooLarge.Extensions["traceId"] = httpContext.TraceIdentifier;

            httpContext.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
            await WriteProblemDetailsAsync(httpContext, tooLarge, cancellationToken);
            return true;
        }

        logger.LogError(
            exception,
            "Unhandled exception for trace {TraceId}",
            httpContext.TraceIdentifier);

        var problemDetails = new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
        };

        problemDetails.Extensions["errorCode"] = PublicApiErrorCodes.Unexpected;
        problemDetails.Extensions["traceId"] = httpContext.TraceIdentifier;

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await WriteProblemDetailsAsync(httpContext, problemDetails, cancellationToken);
        return true;
    }

    private static bool IsClientAbortedCancellation(Exception exception, HttpContext httpContext)
    {
        if (exception is not OperationCanceledException)
        {
            return false;
        }

        return httpContext.RequestAborted.IsCancellationRequested;
    }

    private static bool IsRequestBodyTooLarge(Exception exception)
    {
        if (exception is BadHttpRequestException badHttpRequest
            && badHttpRequest.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return true;
        }

        var exceptionType = exception.GetType();
        if (exceptionType.FullName == "Microsoft.AspNetCore.Server.Kestrel.Core.BadHttpRequestException")
        {
            var reasonProperty = exceptionType.GetProperty("Reason");
            if (reasonProperty?.GetValue(exception) is Enum reason
                && string.Equals(reason.ToString(), "RequestBodyTooLarge", StringComparison.Ordinal))
            {
                return true;
            }

            var statusCodeProperty = exceptionType.GetProperty("StatusCode");
            if (statusCodeProperty?.GetValue(exception) is int statusCode
                && statusCode == StatusCodes.Status413PayloadTooLarge)
            {
                return true;
            }
        }

        return false;
    }

    private async Task WriteProblemDetailsAsync(
        HttpContext httpContext,
        ProblemDetails problemDetails,
        CancellationToken cancellationToken)
    {
        var wasWritten = await problemDetailsService.TryWriteAsync(
            new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problemDetails,
            });

        if (!wasWritten)
        {
            httpContext.Response.ContentType = "application/problem+json";
            httpContext.Response.Headers.CacheControl = "no-store";
            await httpContext.Response.WriteAsJsonAsync(
                problemDetails,
                cancellationToken: cancellationToken);
        }
    }
}
