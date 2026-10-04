using System.Globalization;
using System.Text.Json;
using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Turnstile;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.AcceptMeetingBooking;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;

internal sealed class AcceptMeetingBookingHandler(
    IInternalSystemDbSession dbContext,
    IWebsiteIntakeGate intakeGate,
    ICalendarBusyTimeReader calendar,
    ITurnstileVerifier turnstileVerifier,
    SubmissionReferenceCodeGenerator referenceCodeGenerator,
    TimeProvider timeProvider) : IAcceptMeetingBooking
{
    private const string ReceiptMessage =
        "We received your meeting request. Our team will follow up by email.";

    private static readonly JsonSerializerOptions PayloadJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AcceptMeetingBookingResult> ExecuteAsync(
        AcceptMeetingBookingCommand command,
        CancellationToken cancellationToken)
    {
        var intake = await intakeGate.LoadAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (intake.Evaluate(IntakeChannel.MeetingBookings, now) != IntakeClosedReason.Open)
        {
            return new AcceptMeetingBookingFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                "Meeting bookings are temporarily unavailable.");
        }

        var turnstileOutcome = await turnstileVerifier.VerifyAsync(
            command.TurnstileToken ?? string.Empty,
            remoteIp: null,
            cancellationToken);
        if (turnstileOutcome == TurnstileVerificationOutcome.Invalid)
        {
            return new AcceptMeetingBookingFailure(
                StatusCodes.Status400BadRequest,
                "ASQ-VALIDATION",
                "X-ASQ-Turnstile-Token is invalid.");
        }

        if (turnstileOutcome == TurnstileVerificationOutcome.Unavailable)
        {
            return new AcceptMeetingBookingFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                "Turnstile verification is temporarily unavailable.");
        }

        var validationError = Validate(command.Body);
        if (validationError is not null)
        {
            return validationError;
        }

        var body = command.Body;
        var meetingType = await dbContext.Set<MeetingType>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                type => type.IsActive && type.Code == body.MeetingType,
                cancellationToken);
        if (meetingType is null)
        {
            return Validation("meetingType must be one of: general, project, partnership.");
        }

        var fingerprint = MeetingBookingScheduleRules.ComputeStandaloneFingerprint(
            command.IdempotencyKey,
            body.RequesterName,
            body.Email,
            body.Topic,
            body.Notes,
            body.MeetingType,
            body.DurationMinutes,
            body.ScheduledDate,
            body.StartTime,
            body.PrivacyConsent);

        var existing = await dbContext.Set<MeetingBooking>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                booking => booking.IdempotencyKey == command.IdempotencyKey,
                cancellationToken);

        if (existing is not null)
        {
            if (!string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return new AcceptMeetingBookingFailure(
                    StatusCodes.Status409Conflict,
                    "ASQ-IDEMPOTENCY-CONFLICT",
                    "Idempotency-Key was reused with a different request payload.");
            }

            return new AcceptMeetingBookingSuccess(
                new SubmissionAcceptedDto(
                    existing.ReferenceCode,
                    existing.CreatedAt,
                    ReceiptMessage),
                AlreadyAccepted: true);
        }

        var schedule = MeetingBookingScheduleRules.ParseSchedule(
            body.ScheduledDate,
            body.StartTime,
            body.DurationMinutes);

        // The slot must be in the future, inside the global schedule, and free. Checked after the idempotent replay
        // above so a retry of an accepted booking still succeeds.
        var windowError = MeetingSlotRules.ValidateWindow(
            intake,
            schedule.ScheduledDate,
            schedule.StartTime,
            schedule.DurationMinutes,
            now);
        if (windowError is not null)
        {
            return Validation(windowError);
        }

        if (await MeetingSlotRules.IsTakenAsync(
                dbContext,
                calendar,
                intake.Schedule,
                schedule.ScheduledDate,
                schedule.StartTime,
                schedule.DurationMinutes,
                cancellationToken))
        {
            return SlotTaken();
        }

        var privacyPolicyVersion = await ResolvePrivacyPolicyVersionAsync(cancellationToken);

        var booking = new MeetingBooking
        {
            Id = Guid.NewGuid(),
            ReferenceCode = await AllocateReferenceCodeAsync(cancellationToken),
            IdempotencyKey = command.IdempotencyKey,
            RequestFingerprint = fingerprint,
            RequesterName = body.RequesterName.Trim(),
            Email = body.Email.Trim(),
            Topic = body.Topic.Trim(),
            Notes = string.IsNullOrWhiteSpace(body.Notes) ? null : body.Notes.Trim(),
            MeetingTypeId = meetingType.Id,
            ServiceRequestId = null,
            DurationMinutes = schedule.DurationMinutes,
            ScheduledDate = schedule.ScheduledDate,
            StartTime = schedule.StartTime,
            SecurityStatus = MeetingBookingSecurityStatuses.Clean,
            BusinessStatus = MeetingBookingBusinessStatuses.Submitted,
            PrivacyConsentAt = now,
            PrivacyPolicyVersion = privacyPolicyVersion,
            CreatedAt = now,
        };

        var history = new MeetingBookingStatusHistory
        {
            Id = Guid.NewGuid(),
            MeetingBookingId = booking.Id,
            PreviousBusinessStatus = null,
            NewBusinessStatus = MeetingBookingBusinessStatuses.Submitted,
            ChangedAt = now,
            ReviewerSubject = SystemActors.ReviewerSubject,
            ReviewerDisplaySnapshot = null,
            Reason = SystemActors.AcceptanceReason,
            CorrelationId = command.CorrelationId,
        };

        var receiptPayload = JsonSerializer.Serialize(
            new
            {
                referenceCode = booking.ReferenceCode,
                submittedAt = booking.CreatedAt,
                scheduledDate = booking.ScheduledDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                startTime = booking.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture),
                durationMinutes = booking.DurationMinutes,
            },
            PayloadJsonOptions);

        var receiptOutbox = new NotificationOutbox
        {
            Id = Guid.NewGuid(),
            NotificationType = NotificationTypes.MeetingBookingReceipt,
            Recipient = booking.Email,
            AggregateType = NotificationAggregateTypes.MeetingBooking,
            AggregateId = booking.Id,
            PayloadJson = receiptPayload,
            Status = NotificationOutboxStatuses.Pending,
            AttemptCount = 0,
            NextAttemptAt = now,
            CreatedAt = now,
        };

        dbContext.Set<MeetingBooking>().Add(booking);
        dbContext.Set<MeetingBookingStatusHistory>().Add(history);
        dbContext.Set<NotificationOutbox>().Add(receiptOutbox);

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (MeetingSlotRules.IsSaveFailure(exception))
        {
            if (!await IdempotencyExistsAsync(command.IdempotencyKey, cancellationToken))
            {
                // Two requests for the same slot raced past the check above: the exclusion constraint let one win.
                if (MeetingSlotRules.IsSlotConflict(exception))
                {
                    return SlotTaken();
                }

                throw;
            }

            var raced = await dbContext.Set<MeetingBooking>()
                .AsNoTracking()
                .SingleAsync(
                    bookingRow => bookingRow.IdempotencyKey == command.IdempotencyKey,
                    cancellationToken);

            if (!string.Equals(raced.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return new AcceptMeetingBookingFailure(
                    StatusCodes.Status409Conflict,
                    "ASQ-IDEMPOTENCY-CONFLICT",
                    "Idempotency-Key was reused with a different request payload.");
            }

            return new AcceptMeetingBookingSuccess(
                new SubmissionAcceptedDto(
                    raced.ReferenceCode,
                    raced.CreatedAt,
                    ReceiptMessage),
                AlreadyAccepted: true);
        }

        return new AcceptMeetingBookingSuccess(
            new SubmissionAcceptedDto(
                booking.ReferenceCode,
                booking.CreatedAt,
                ReceiptMessage),
            AlreadyAccepted: false);
    }

    private async Task<bool> IdempotencyExistsAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken) =>
        await dbContext.Set<MeetingBooking>()
            .AsNoTracking()
            .AnyAsync(booking => booking.IdempotencyKey == idempotencyKey, cancellationToken);

    private async Task<string> AllocateReferenceCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var code = referenceCodeGenerator.Generate();
            var exists = await dbContext.Set<MeetingBooking>()
                .AsNoTracking()
                .AnyAsync(booking => booking.ReferenceCode == code, cancellationToken);
            if (!exists)
            {
                return code;
            }
        }

        throw new InvalidOperationException("Unable to allocate a unique meeting booking reference code.");
    }

    private async Task<string> ResolvePrivacyPolicyVersionAsync(CancellationToken cancellationToken)
    {
        var document = await dbContext.Set<LegalDocument>()
            .AsNoTracking()
            .Include(entity => entity.PublishedRevision)
            .Where(entity =>
                !entity.IsArchived
                && entity.IsPublished
                && entity.PublishedRevisionId != null
                && entity.Kind == LegalDocumentKinds.Privacy)
            .SingleOrDefaultAsync(cancellationToken);

        var label = document?.PublishedRevision?.LastUpdatedLabel;
        if (!string.IsNullOrWhiteSpace(label)
            && label.StartsWith("privacy-", StringComparison.OrdinalIgnoreCase))
        {
            return label;
        }

        return SubmissionPublicSettings.FallbackPrivacyPolicyVersion;
    }

    private static AcceptMeetingBookingFailure? Validate(AcceptMeetingBookingRequest body)
    {
        if (string.IsNullOrWhiteSpace(body.RequesterName)
            || body.RequesterName.Trim().Length > SubmissionPublicSettings.MeetingNameMax)
        {
            return Validation("requesterName is required and must be at most 160 characters.");
        }

        if (string.IsNullOrWhiteSpace(body.Email)
            || body.Email.Trim().Length > SubmissionPublicSettings.MeetingEmailMax
            || !body.Email.Contains('@', StringComparison.Ordinal))
        {
            return Validation("email is required and must be a valid email address.");
        }

        if (string.IsNullOrWhiteSpace(body.Topic)
            || body.Topic.Trim().Length > SubmissionPublicSettings.MeetingTopicMax)
        {
            return Validation("topic is required and must be at most 500 characters.");
        }

        if (body.Notes is { Length: > SubmissionPublicSettings.MeetingNotesMax })
        {
            return Validation("notes must be at most 4000 characters.");
        }

        if (!MeetingBookingMeetingTypes.PublicCodes.Contains(body.MeetingType, StringComparer.Ordinal))
        {
            return Validation("meetingType must be one of: general, project, partnership.");
        }

        if (!MeetingBookingDurations.All.Contains(body.DurationMinutes))
        {
            return Validation("durationMinutes must be one of: 30, 60.");
        }

        var scheduleError = MeetingBookingScheduleRules.ValidateScheduleFields(
            body.ScheduledDate,
            body.StartTime,
            body.DurationMinutes);
        if (scheduleError is not null)
        {
            return Validation(scheduleError);
        }

        if (!body.PrivacyConsent)
        {
            return Validation("privacyConsent must be true.");
        }

        return null;
    }

    private static AcceptMeetingBookingFailure SlotTaken() =>
        new(StatusCodes.Status409Conflict, "ASQ-SLOT-UNAVAILABLE", MeetingSlotRules.SlotTakenDetail);

    private static AcceptMeetingBookingFailure Validation(string detail) =>
        new(StatusCodes.Status400BadRequest, "ASQ-VALIDATION", detail);

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status409Conflict = 409;
        public const int Status503ServiceUnavailable = 503;
    }
}
