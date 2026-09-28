using A.Square.InternalSystem.Website.Submissions.Application.CareerApplications.AcceptCareerApplication;
using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Submissions.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/career-opportunities/{slug}/applications")]
public sealed class CareerApplicationsController(IAcceptCareerApplication acceptCareerApplication)
    : ControllerBase
{
    private const string TurnstileHeaderName = "X-ASQ-Turnstile-Token";
    private const int TurnstileMaxLength = 2048;

    [HttpPost]
    [EnableRateLimiting(SubmissionRateLimitingPolicyNames.PublicIntake)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [RequestSizeLimit(12_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 12_000_000)]
    public async Task<IActionResult> PostAsync(
        string slug,
        [FromForm] AcceptCareerApplicationForm form,
        [FromForm] IFormFile? cv,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        [FromHeader(Name = TurnstileHeaderName)] string? turnstileToken,
        CancellationToken cancellationToken)
    {
        if (idempotencyKey is null || idempotencyKey == Guid.Empty)
        {
            return ValidationProblem("Idempotency-Key header must be a valid UUID.");
        }

        var token = turnstileToken?.Trim();
        if (string.IsNullOrEmpty(token))
        {
            return ValidationProblem("X-ASQ-Turnstile-Token header is required.");
        }

        if (token.Length > TurnstileMaxLength)
        {
            return ValidationProblem("X-ASQ-Turnstile-Token header must be at most 2048 characters.");
        }

        if (string.IsNullOrWhiteSpace(slug))
        {
            return ValidationProblem("slug is required.");
        }

        if (form is null)
        {
            return ValidationProblem("Request body must be multipart form data.");
        }

        if (cv is null || cv.Length <= 0)
        {
            return ValidationProblem("cv is required.");
        }

        var privacyConsent = string.Equals(form.PrivacyConsent, "true", StringComparison.OrdinalIgnoreCase);
        var body = new AcceptCareerApplicationRequest(
            form.FullName ?? string.Empty,
            form.Email ?? string.Empty,
            string.IsNullOrWhiteSpace(form.CoverNote) ? null : form.CoverNote,
            privacyConsent);

        var upload = new CvFileUpload
        {
            FileName = cv.FileName,
            ContentType = cv.ContentType,
            Length = cv.Length,
            OpenReadStream = cv.OpenReadStream,
        };

        var result = await acceptCareerApplication.ExecuteAsync(
            new AcceptCareerApplicationCommand(
                slug.Trim(),
                body,
                upload,
                idempotencyKey.Value,
                token,
                HttpContext.TraceIdentifier),
            cancellationToken);

        return result switch
        {
            AcceptCareerApplicationSuccess success => StatusCode(
                success.AlreadyAccepted ? StatusCodes.Status200OK : StatusCodes.Status201Created,
                success.Response),
            AcceptCareerApplicationFailure failure => Problem(
                statusCode: failure.Status,
                title: failure.Title,
                detail: failure.Detail),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "ASQ-INTERNAL",
                detail: "Unexpected career application outcome."),
        };
    }

    private ObjectResult ValidationProblem(string detail) =>
        Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "ASQ-VALIDATION",
            detail: detail);
}

public sealed class AcceptCareerApplicationForm
{
    public string? FullName { get; set; }

    public string? Email { get; set; }

    public string? CoverNote { get; set; }

    public string? PrivacyConsent { get; set; }

    public string? PrivacyPolicyVersion { get; set; }
}
