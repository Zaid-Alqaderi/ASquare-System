using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.AcceptMeetingBooking;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace A.Square.InternalSystem.Website.Submissions.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/v1/meeting-bookings")]
public sealed class MeetingBookingsController(IAcceptMeetingBooking acceptMeetingBooking) : ControllerBase
{
    [HttpPost]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> PostAsync(
        [FromBody] AcceptMeetingBookingRequest body,
        [FromHeader(Name = "Idempotency-Key")] Guid? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (idempotencyKey is null || idempotencyKey == Guid.Empty)
        {
            return ValidationProblem("Idempotency-Key header must be a valid UUID.");
        }

        if (body is null)
        {
            return ValidationProblem("Request body must be a JSON object.");
        }

        var result = await acceptMeetingBooking.ExecuteAsync(
            new AcceptMeetingBookingCommand(
                body,
                idempotencyKey.Value,
                HttpContext.TraceIdentifier),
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
