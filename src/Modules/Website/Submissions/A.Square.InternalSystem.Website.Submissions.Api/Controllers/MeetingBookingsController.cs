using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.AcceptMeetingBooking;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.GetMeetingAvailability;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.GetMeetingAvailableDates;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;

namespace A.Square.InternalSystem.Website.Submissions.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/meeting-bookings")]
public sealed class MeetingBookingsController(
    IAcceptMeetingBooking acceptMeetingBooking,
    IGetMeetingAvailability getMeetingAvailability,
    IGetMeetingAvailableDates getMeetingAvailableDates) : ControllerBase
{
    private const string TurnstileHeaderName = "X-ASQ-Turnstile-Token";
    private const int TurnstileMaxLength = 2048;

    /// <summary>Bookable slots for one day of the global schedule: <c>?date=YYYY-MM-dd&amp;durationMinutes=30|60</c>.</summary>
    [HttpGet("availability")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetAvailabilityAsync(
        [FromQuery] string? date,
        [FromQuery] string? durationMinutes,
        CancellationToken cancellationToken)
    {
        var result = await getMeetingAvailability.ExecuteAsync(date, durationMinutes, cancellationToken);
        return result switch
        {
            GetMeetingAvailabilitySuccess success => Ok(success.Availability),
            GetMeetingAvailabilityFailure failure => Problem(
                statusCode: failure.Status,
                title: failure.Title,
                detail: failure.Detail),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "ASQ-INTERNAL",
                detail: "Unexpected availability outcome."),
        };
    }

    /// <summary>Dates with at least one free slot: <c>?from=YYYY-MM-dd&amp;to=YYYY-MM-dd&amp;durationMinutes=30|60</c>.</summary>
    [HttpGet("available-dates")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetAvailableDatesAsync(
        [FromQuery] string? from,
        [FromQuery] string? to,
        [FromQuery] string? durationMinutes,
        CancellationToken cancellationToken)
    {
        var result = await getMeetingAvailableDates.ExecuteAsync(from, to, durationMinutes, cancellationToken);
        return result switch
        {
            GetMeetingAvailableDatesSuccess success => Ok(success.AvailableDates),
            GetMeetingAvailableDatesFailure failure => Problem(
                statusCode: failure.Status,
                title: failure.Title,
                detail: failure.Detail),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "ASQ-INTERNAL",
                detail: "Unexpected available dates outcome."),
        };
    }

    [HttpPost]
    [EnableRateLimiting(SubmissionRateLimitingPolicyNames.PublicIntake)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> PostAsync(
        [FromBody] AcceptMeetingBookingRequest body,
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

        if (body is null)
        {
            return ValidationProblem("Request body must be a JSON object.");
        }

        var result = await acceptMeetingBooking.ExecuteAsync(
            new AcceptMeetingBookingCommand(
                body,
                idempotencyKey.Value,
                HttpContext.TraceIdentifier,
                token),
            cancellationToken);

        return result switch
        {
            AcceptMeetingBookingSuccess success => StatusCode(
                success.AlreadyAccepted ? StatusCodes.Status200OK : StatusCodes.Status201Created,
                success.Response),
            AcceptMeetingBookingFailure failure => Problem(
                statusCode: failure.Status,
                title: failure.Title,
                detail: failure.Detail),
            _ => Problem(
                statusCode: StatusCodes.Status500InternalServerError,
                title: "ASQ-INTERNAL",
                detail: "Unexpected meeting booking outcome."),
        };
    }

    private ObjectResult ValidationProblem(string detail) =>
        Problem(
            statusCode: StatusCodes.Status400BadRequest,
            title: "ASQ-VALIDATION",
            detail: detail);
}
