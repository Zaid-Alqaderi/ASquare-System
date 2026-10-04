using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceRequests.AcceptServiceRequest;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Submissions.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/service-requests")]
public sealed class ServiceRequestsController(IAcceptServiceRequest acceptServiceRequest) : ControllerBase
{
    private const string TurnstileHeaderName = "X-ASQ-Turnstile-Token";
    private const int TurnstileMaxLength = 2048;

    [HttpPost]
    [EnableRateLimiting(SubmissionRateLimitingPolicyNames.PublicIntake)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [RequestSizeLimit(60_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 60_000_000)]
    public async Task<IActionResult> PostAsync(
        [FromForm] AcceptServiceRequestForm form,
        [FromForm] List<IFormFile>? attachments,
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

        if (form is null)
        {
            return ValidationProblem("Request body must be multipart form data.");
        }

        var privacyConsent = string.Equals(form.PrivacyConsent, "true", StringComparison.OrdinalIgnoreCase);
        var body = new AcceptServiceRequestRequest(
            form.RequesterName ?? string.Empty,
            form.Email ?? string.Empty,
            form.DepartmentSlug ?? string.Empty,
            string.IsNullOrWhiteSpace(form.ServiceSlug) ? null : form.ServiceSlug,
            form.RequestTitle ?? string.Empty,
            form.DetailedDescription ?? string.Empty,
            string.IsNullOrWhiteSpace(form.Organization) ? null : form.Organization,
            string.IsNullOrWhiteSpace(form.PreferredTimeline) ? null : form.PreferredTimeline,
            privacyConsent,
            form.RequestMeeting,
            form.ScheduledDate,
            form.StartTime,
            form.DurationMinutes);

        var uploads = (attachments ?? [])
            .Where(file => file.Length > 0)
            .Select(file => new ServiceRequestAttachmentUpload
            {
                FileName = file.FileName,
                ContentType = file.ContentType,
                Length = file.Length,
                OpenReadStream = file.OpenReadStream,
            })
            .ToList();

        var result = await acceptServiceRequest.ExecuteAsync(
            new AcceptServiceRequestCommand(
                body,
                uploads,
                idempotencyKey.Value,
                token,
                HttpContext.TraceIdentifier),
            cancellationToken);

        return result switch
        {
            AcceptServiceRequestSuccess success => StatusCode(
                success.AlreadyAccepted ? StatusCodes.Status200OK : StatusCodes.Status201Created,
                success.Response),
            AcceptServiceRequestFailure failure => Problem(
                statusCode: failure.Status,
                title: failure.Title,
                detail: failure.Detail),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "ASQ-INTERNAL",
                detail: "Unexpected service request outcome."),
        };
    }

    private ObjectResult ValidationProblem(string detail) =>
        Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "ASQ-VALIDATION",
            detail: detail);
}

public sealed class AcceptServiceRequestForm
{
    public string? RequesterName { get; set; }

    public string? Email { get; set; }

    public string? DepartmentSlug { get; set; }

    public string? ServiceSlug { get; set; }

    public string? RequestTitle { get; set; }

    public string? DetailedDescription { get; set; }

    public string? Organization { get; set; }

    public string? PreferredTimeline { get; set; }

    public string? PrivacyConsent { get; set; }

    public string? PrivacyPolicyVersion { get; set; }

    public string? RequestMeeting { get; set; }

    public string? ScheduledDate { get; set; }

    public string? StartTime { get; set; }

    public string? DurationMinutes { get; set; }
}
