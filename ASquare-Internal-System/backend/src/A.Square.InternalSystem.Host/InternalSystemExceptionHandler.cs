using A.Square.InternalSystem.Modules.Employment.Application;
using A.Square.InternalSystem.Modules.Files.Application;
using A.Square.InternalSystem.Modules.Tasks.Application;
using A.Square.InternalSystem.Modules.Tasks.Domain;
using A.Square.InternalSystem.Modules.Vendors.Application;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace A.Square.InternalSystem.Host;

public sealed class InternalSystemExceptionHandler : IExceptionHandler
{
    private readonly IProblemDetailsService _problemDetails;
    private readonly ILogger<InternalSystemExceptionHandler> _logger;

    public InternalSystemExceptionHandler(
        IProblemDetailsService problemDetails,
        ILogger<InternalSystemExceptionHandler> logger)
    {
        _problemDetails = problemDetails ?? throw new ArgumentNullException(nameof(problemDetails));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            FileTooLargeException => (StatusCodes.Status413PayloadTooLarge, "File too large", "The uploaded file exceeds the configured technical size limit."),
            BadHttpRequestException badRequest when badRequest.StatusCode == StatusCodes.Status413PayloadTooLarge => (StatusCodes.Status413PayloadTooLarge, "File too large", "The uploaded request exceeds the configured technical size limit."),
            FileValidationException => (StatusCodes.Status400BadRequest, "Validation failed", exception.Message),
            FileAccessDeniedException => (StatusCodes.Status403Forbidden, "Forbidden", "The authenticated employee cannot perform this operation."),
            RepositoryFileNotFoundException => (StatusCodes.Status404NotFound, "File not found", "The requested repository file was not found."),
            FileNotCleanException => (StatusCodes.Status422UnprocessableEntity, "File unavailable", "The file did not pass the required safety scan."),
            FileConcurrencyException => (StatusCodes.Status409Conflict, "Concurrency conflict", "The file changed before this operation completed."),
            FileDependencyUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Dependency unavailable", "A required file dependency is unavailable."),
            FileStorageConsistencyException => (StatusCodes.Status503ServiceUnavailable, "Storage consistency failure", "The file operation could not be completed safely."),
            TaskValidationException => (StatusCodes.Status400BadRequest, "Validation failed", exception.Message),
            TaskAccessDeniedException => (StatusCodes.Status403Forbidden, "Forbidden", "The authenticated employee cannot perform this task operation."),
            TaskNotFoundException => (StatusCodes.Status404NotFound, "Task not found", "The requested task was not found."),
            TaskConcurrencyException => (StatusCodes.Status409Conflict, "Concurrency conflict", "The task changed before this operation completed."),
            TaskDomainException => (StatusCodes.Status422UnprocessableEntity, "Invalid task transition", exception.Message),
            TaskDependencyUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Dependency unavailable", "A required task dependency is unavailable."),
            EmploymentValidationException => (StatusCodes.Status400BadRequest, "Validation failed", exception.Message),
            EmploymentAccessDeniedException => (StatusCodes.Status403Forbidden, "Forbidden", "Only the active CEO can use the Employment Portal."),
            EmploymentNotFoundException => (StatusCodes.Status404NotFound, "Employee not found", "The requested employee was not found."),
            EmploymentConcurrencyException => (StatusCodes.Status409Conflict, "Concurrency conflict", "The employee record changed before this operation completed."),
            EmploymentPrerequisiteException => (StatusCodes.Status422UnprocessableEntity, "Employment prerequisite missing", exception.Message),
            EmploymentDependencyUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Dependency unavailable", "A required employment dependency is unavailable."),
            VendorValidationException => (StatusCodes.Status400BadRequest, "Validation failed", exception.Message),
            VendorAccessDeniedException => (StatusCodes.Status403Forbidden, "Forbidden", "The authenticated employee cannot perform this vendor operation."),
            VendorNotFoundException => (StatusCodes.Status404NotFound, "Vendor not found", "The requested vendor was not found."),
            VendorConcurrencyException => (StatusCodes.Status409Conflict, "Concurrency conflict", "The vendor changed before this operation completed."),
            VendorDependencyUnavailableException => (StatusCodes.Status503ServiceUnavailable, "Dependency unavailable", "A required vendor dependency is unavailable."),
            _ => (StatusCodes.Status500InternalServerError, "Unexpected error", "An unexpected error occurred."),
        };

        if (statusCode >= StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Internal System request failed.");
        }

        httpContext.Response.StatusCode = statusCode;
        return await _problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = statusCode,
                Title = title,
                Detail = detail,
                Type = $"https://httpstatuses.com/{statusCode}",
            },
        });
    }
}
