using A.Square.InternalSystem.Website.Submissions.Application.Contracts;

namespace A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.AcceptMeetingBooking;

public sealed record AcceptMeetingBookingCommand(
    AcceptMeetingBookingRequest Body,
    Guid IdempotencyKey,
    string? CorrelationId,
    string? TurnstileToken = null);

public abstract record AcceptMeetingBookingResult;

public sealed record AcceptMeetingBookingSuccess(SubmissionAcceptedDto Response, bool AlreadyAccepted)
    : AcceptMeetingBookingResult;

public sealed record AcceptMeetingBookingFailure(int Status, string Title, string Detail)
    : AcceptMeetingBookingResult;

public interface IAcceptMeetingBooking
{
    Task<AcceptMeetingBookingResult> ExecuteAsync(
        AcceptMeetingBookingCommand command,
        CancellationToken cancellationToken);
}
