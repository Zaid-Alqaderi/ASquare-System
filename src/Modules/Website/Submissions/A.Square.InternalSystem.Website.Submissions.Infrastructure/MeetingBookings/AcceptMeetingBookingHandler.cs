using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Persistence;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.MeetingBookings.AcceptMeetingBooking;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;

internal sealed class AcceptMeetingBookingHandler(
    InternalSystemDbContext dbContext,
    IOptions<SubmissionsOptions> submissionsOptions,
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
        if (!submissionsOptions.Value.MeetingBookings.Enabled)
        {
            return new AcceptMeetingBookingFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                "Meeting bookings are temporarily unavailable.");
        }

        var validationError = Validate(command.Body);
        if (validationError is not null)
        {
            return validationError;
        }

        var body = command.Body;
        var fingerprint = ComputeFingerprint(command.IdempotencyKey, body);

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

        var scheduledDate = DateOnly.ParseExact(
            body.ScheduledDate,
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture);
        var startTime = TimeOnly.ParseExact(
            body.StartTime,
            "HH:mm",
            CultureInfo.InvariantCulture);
        var now = timeProvider.GetUtcNow();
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
            MeetingType = body.MeetingType,
            DurationMinutes = body.DurationMinutes,
            ScheduledDate = scheduledDate,
            StartTime = startTime,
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
        catch (DbUpdateException)
        {
            if (!await IdempotencyExistsAsync(command.IdempotencyKey, cancellationToken))
            {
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

        if (!MeetingBookingMeetingTypes.All.Contains(body.MeetingType, StringComparer.Ordinal))
        {
            return Validation("meetingType must be one of: general, project, partnership.");
        }

        if (!MeetingBookingDurations.All.Contains(body.DurationMinutes))
        {
            return Validation("durationMinutes must be one of: 30, 60.");
        }

        if (!DateOnly.TryParseExact(
                body.ScheduledDate,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _))
        {
            return Validation("scheduledDate must be a valid YYYY-MM-DD date.");
        }

        if (!TimeOnly.TryParseExact(
                body.StartTime,
                "HH:mm",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _))
        {
            return Validation("startTime must be a valid HH:mm time.");
        }

        if (!body.PrivacyConsent)
        {
            return Validation("privacyConsent must be true.");
        }

        return null;
    }

    private static AcceptMeetingBookingFailure Validation(string detail) =>
        new(StatusCodes.Status400BadRequest, "ASQ-VALIDATION", detail);

    private static string ComputeFingerprint(Guid idempotencyKey, AcceptMeetingBookingRequest body)
    {
        var material = string.Join(
            '|',
            idempotencyKey.ToString("D"),
            body.RequesterName.Trim(),
            body.Email.Trim().ToLowerInvariant(),
            body.Topic.Trim(),
            (body.Notes ?? string.Empty).Trim(),
            body.MeetingType,
            body.DurationMinutes.ToString(CultureInfo.InvariantCulture),
            body.ScheduledDate,
            body.StartTime,
            body.PrivacyConsent ? "1" : "0");

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status409Conflict = 409;
        public const int Status503ServiceUnavailable = 503;
    }
}
