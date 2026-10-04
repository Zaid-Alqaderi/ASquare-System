using A.Square.InternalSystem.Calendar.Application;
using A.Square.InternalSystem.FileStorage.Application;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Services.Domain;
using A.Square.InternalSystem.Turnstile;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.ServiceRequests.AcceptServiceRequest;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.MeetingBookings;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.ServiceRequests;

internal sealed class AcceptServiceRequestHandler(
    IInternalSystemDbSession dbContext,
    IFileObjectStore objectStore,
    ITurnstileVerifier turnstileVerifier,
    IWebsiteIntakeGate intakeGate,
    ICalendarBusyTimeReader calendar,
    SubmissionReferenceCodeGenerator referenceCodeGenerator,
    TimeProvider timeProvider) : IAcceptServiceRequest
{
    private const string ReceiptMessage =
        "We received your service request. Our team will follow up by email.";

    private const int RequesterNameMax = 100;
    private const int EmailMax = 254;
    private const int OrganizationMax = 150;
    private const int RequestTitleMax = 160;
    private const int PreferredTimelineMax = 200;
    private const int DetailedDescriptionMax = 20_000;

    private static readonly JsonSerializerOptions PayloadJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AcceptServiceRequestResult> ExecuteAsync(
        AcceptServiceRequestCommand command,
        CancellationToken cancellationToken)
    {
        var intake = await intakeGate.LoadAsync(cancellationToken);
        var closed = intake.Evaluate(IntakeChannel.ServiceRequests, timeProvider.GetUtcNow());
        if (closed != IntakeClosedReason.Open)
        {
            return new AcceptServiceRequestFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                closed == IntakeClosedReason.OutsideHours
                    ? "Service requests are only accepted during our available hours."
                    : "Service requests are temporarily unavailable.");
        }

        var turnstileOutcome = await turnstileVerifier.VerifyAsync(
            command.TurnstileToken ?? string.Empty,
            remoteIp: null,
            cancellationToken);
        if (turnstileOutcome == TurnstileVerificationOutcome.Invalid)
        {
            return new AcceptServiceRequestFailure(
                StatusCodes.Status400BadRequest,
                "ASQ-VALIDATION",
                "X-ASQ-Turnstile-Token is invalid.");
        }

        if (turnstileOutcome == TurnstileVerificationOutcome.Unavailable)
        {
            return new AcceptServiceRequestFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                "Turnstile verification is temporarily unavailable.");
        }

        var validationError = Validate(command.Body, command.Attachments);
        if (validationError is not null)
        {
            return validationError;
        }

        var body = command.Body;
        var department = await ResolveDepartmentAsync(body.DepartmentSlug.Trim(), cancellationToken);
        if (department is null)
        {
            return new AcceptServiceRequestFailure(
                StatusCodes.Status409Conflict,
                "ASQ-SELECTION-STALE",
                "The selected department is no longer available.");
        }

        Guid? serviceId = null;
        if (!string.IsNullOrWhiteSpace(body.ServiceSlug))
        {
            var service = await ResolveServiceAsync(
                department.OrganizationDepartmentId,
                body.ServiceSlug.Trim(),
                cancellationToken);
            if (service is null)
            {
                return new AcceptServiceRequestFailure(
                    StatusCodes.Status409Conflict,
                    "ASQ-SELECTION-STALE",
                    "The selected service is no longer available for that department.");
            }

            serviceId = service.Id;
        }

        var preparedAttachments = new List<PreparedAttachment>(command.Attachments.Count);
        foreach (var upload in command.Attachments)
        {
            await using var source = upload.OpenReadStream();
            var buffer = new MemoryStream();
            await source.CopyToAsync(buffer, cancellationToken);
            buffer.Position = 0;
            var checksum = Convert.ToHexString(SHA256.HashData(buffer.ToArray())).ToLowerInvariant();
            buffer.Position = 0;
            preparedAttachments.Add(new PreparedAttachment(
                upload.FileName,
                string.IsNullOrWhiteSpace(upload.ContentType) ? null : upload.ContentType.Trim(),
                buffer.Length,
                checksum,
                buffer));
        }

        var fingerprint = ComputeFingerprint(
            command.IdempotencyKey,
            body,
            department.Slug,
            body.ServiceSlug?.Trim(),
            preparedAttachments);

        var existing = await dbContext.Set<ServiceRequest>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                request => request.IdempotencyKey == command.IdempotencyKey,
                cancellationToken);

        if (existing is not null)
        {
            DisposePrepared(preparedAttachments);
            if (!string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return new AcceptServiceRequestFailure(
                    StatusCodes.Status409Conflict,
                    "ASQ-IDEMPOTENCY-CONFLICT",
                    "Idempotency-Key was reused with a different request payload.");
            }

            return new AcceptServiceRequestSuccess(
                new SubmissionAcceptedDto(
                    existing.ReferenceCode,
                    existing.CreatedAt,
                    ReceiptMessage),
                AlreadyAccepted: true);
        }

        var serviceRequestId = Guid.NewGuid();
        var now = timeProvider.GetUtcNow();

        // A request that books a meeting is bound by the meeting gate, the global schedule and the double-booking guard.
        // Checked after the idempotent replay above so a retry of an accepted request still succeeds.
        if (string.Equals(body.RequestMeeting, "true", StringComparison.Ordinal))
        {
            var meetingProblem = await ValidateEmbeddedMeetingSlotAsync(intake, body, now, cancellationToken);
            if (meetingProblem is not null)
            {
                DisposePrepared(preparedAttachments);
                return meetingProblem;
            }
        }

        var privacyPolicyVersion = await ResolvePrivacyPolicyVersionAsync(cancellationToken);
        var hasAttachments = preparedAttachments.Count > 0;
        var writtenKeys = new List<string>();
        var attachmentEntities = new List<ServiceRequestAttachment>();

        try
        {
            if (hasAttachments)
            {
                var blobDirectory = $"service-requests/{serviceRequestId:D}/attachments";
                foreach (var prepared in preparedAttachments)
                {
                    var blobKey = SubmissionFileStorage.NewBlobKey(blobDirectory, prepared.FileName);
                    prepared.Content.Position = 0;
                    await objectStore.UploadAsync(
                        SubmissionFileStorage.Container,
                        blobKey,
                        prepared.Content,
                        prepared.ContentType ?? "application/octet-stream",
                        prepared.SizeBytes,
                        prepared.Checksum,
                        cancellationToken);
                    writtenKeys.Add(blobKey);

                    attachmentEntities.Add(new ServiceRequestAttachment
                    {
                        Id = Guid.NewGuid(),
                        ServiceRequestId = serviceRequestId,
                        OriginalFilename = Path.GetFileName(prepared.FileName),
                        StorageKey = blobKey,
                        ContentType = prepared.ContentType ?? "application/octet-stream",
                        SizeBytes = prepared.SizeBytes,
                        Checksum = prepared.Checksum,
                        ScanStatus = FileScanStatuses.Pending,
                        ScannedAt = null,
                        UploadedAt = now,
                    });
                }
            }

            var request = new ServiceRequest
            {
                Id = serviceRequestId,
                ReferenceCode = await AllocateReferenceCodeAsync(cancellationToken),
                IdempotencyKey = command.IdempotencyKey,
                RequestFingerprint = fingerprint,
                DepartmentId = department.OrganizationDepartmentId,
                ServiceId = serviceId,
                RequesterName = body.RequesterName.Trim(),
                Email = body.Email.Trim(),
                Phone = null,
                Organization = string.IsNullOrWhiteSpace(body.Organization)
                    ? null
                    : body.Organization.Trim(),
                RequestTitle = body.RequestTitle.Trim(),
                DetailedDescription = body.DetailedDescription.Trim(),
                PreferredTimeline = string.IsNullOrWhiteSpace(body.PreferredTimeline)
                    ? null
                    : body.PreferredTimeline.Trim(),
                BudgetRange = null,
                SecurityStatus = hasAttachments
                    ? SubmissionSecurityStatuses.PendingScan
                    : SubmissionSecurityStatuses.Clean,
                BusinessStatus = hasAttachments
                    ? null
                    : ServiceRequestBusinessStatuses.Submitted,
                WorkflowVersion = 1,
                PrivacyConsentAt = now,
                PrivacyPolicyVersion = privacyPolicyVersion,
                CreatedAt = now,
            };

            dbContext.Set<ServiceRequest>().Add(request);
            if (attachmentEntities.Count > 0)
            {
                dbContext.Set<ServiceRequestAttachment>().AddRange(attachmentEntities);
            }

            if (!hasAttachments)
            {
                dbContext.Set<ServiceRequestStatusHistory>().Add(new ServiceRequestStatusHistory
                {
                    Id = Guid.NewGuid(),
                    ServiceRequestId = serviceRequestId,
                    PreviousBusinessStatus = null,
                    NewBusinessStatus = ServiceRequestBusinessStatuses.Submitted,
                    ChangedAt = now,
                    ReviewerSubject = SystemActors.ReviewerSubject,
                    ReviewerDisplaySnapshot = null,
                    Reason = SystemActors.AcceptanceReason,
                    CorrelationId = command.CorrelationId,
                });
            }

            var receiptPayload = JsonSerializer.Serialize(
                new
                {
                    referenceCode = request.ReferenceCode,
                    submittedAt = request.CreatedAt,
                    departmentSlug = department.Slug,
                    serviceSlug = body.ServiceSlug?.Trim(),
                    attachmentCount = attachmentEntities.Count,
                },
                PayloadJsonOptions);

            dbContext.Set<NotificationOutbox>().Add(new NotificationOutbox
            {
                Id = Guid.NewGuid(),
                NotificationType = NotificationTypes.ServiceRequestReceipt,
                Recipient = request.Email,
                AggregateType = NotificationAggregateTypes.ServiceRequest,
                AggregateId = serviceRequestId,
                PayloadJson = receiptPayload,
                Status = NotificationOutboxStatuses.Pending,
                AttemptCount = 0,
                NextAttemptAt = now,
                CreatedAt = now,
            });

            if (string.Equals(body.RequestMeeting, "true", StringComparison.Ordinal))
            {
                var meetingFailure = await AddEmbeddedServiceMeetingAsync(
                    request,
                    body,
                    privacyPolicyVersion,
                    command.CorrelationId,
                    now,
                    cancellationToken);
                if (meetingFailure is not null)
                {
                    await CompensateStoredFilesAsync(writtenKeys, CancellationToken.None);
                    DisposePrepared(preparedAttachments);
                    return meetingFailure;
                }
            }

            await dbContext.SaveChangesAsync(cancellationToken);

            return new AcceptServiceRequestSuccess(
                new SubmissionAcceptedDto(
                    request.ReferenceCode,
                    request.CreatedAt,
                    ReceiptMessage),
                AlreadyAccepted: false);
        }
        catch (Exception exception) when (MeetingSlotRules.IsSaveFailure(exception))
        {
            await CompensateStoredFilesAsync(writtenKeys, CancellationToken.None);

            if (!await IdempotencyExistsAsync(command.IdempotencyKey, cancellationToken))
            {
                if (MeetingSlotRules.IsSlotConflict(exception))
                {
                    return new AcceptServiceRequestFailure(
                        StatusCodes.Status409Conflict,
                        "ASQ-SLOT-UNAVAILABLE",
                        MeetingSlotRules.SlotTakenDetail);
                }

                throw;
            }

            var raced = await dbContext.Set<ServiceRequest>()
                .AsNoTracking()
                .SingleAsync(
                    requestRow => requestRow.IdempotencyKey == command.IdempotencyKey,
                    cancellationToken);

            if (!string.Equals(raced.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return new AcceptServiceRequestFailure(
                    StatusCodes.Status409Conflict,
                    "ASQ-IDEMPOTENCY-CONFLICT",
                    "Idempotency-Key was reused with a different request payload.");
            }

            return new AcceptServiceRequestSuccess(
                new SubmissionAcceptedDto(
                    raced.ReferenceCode,
                    raced.CreatedAt,
                    ReceiptMessage),
                AlreadyAccepted: true);
        }
        catch
        {
            await CompensateStoredFilesAsync(writtenKeys, CancellationToken.None);
            throw;
        }
        finally
        {
            DisposePrepared(preparedAttachments);
        }
    }

    private async Task CompensateStoredFilesAsync(
        IReadOnlyList<string> writtenKeys,
        CancellationToken cancellationToken)
    {
        foreach (var key in writtenKeys)
        {
            try
            {
                await objectStore.DeleteIfExistsAsync(SubmissionFileStorage.Container, key, cancellationToken);
            }
            catch
            {
                // Best-effort orphan cleanup.
            }
        }
    }

    private async Task<AcceptServiceRequestFailure?> ValidateEmbeddedMeetingSlotAsync(
        IntakeSnapshot intake,
        AcceptServiceRequestRequest body,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (intake.Evaluate(IntakeChannel.MeetingBookings, now) != IntakeClosedReason.Open)
        {
            return new AcceptServiceRequestFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                "Meeting bookings are temporarily unavailable.");
        }

        var durationMinutes = int.Parse(
            body.DurationMinutes!,
            NumberStyles.None,
            CultureInfo.InvariantCulture);
        var schedule = MeetingBookingScheduleRules.ParseSchedule(
            body.ScheduledDate!,
            body.StartTime!,
            durationMinutes);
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

        return await MeetingSlotRules.IsTakenAsync(
            dbContext,
            calendar,
            intake.Schedule,
            schedule.ScheduledDate,
            schedule.StartTime,
            schedule.DurationMinutes,
            cancellationToken)
            ? new AcceptServiceRequestFailure(
                StatusCodes.Status409Conflict,
                "ASQ-SLOT-UNAVAILABLE",
                MeetingSlotRules.SlotTakenDetail)
            : null;
    }

    private async Task<AcceptServiceRequestFailure?> AddEmbeddedServiceMeetingAsync(
        ServiceRequest request,
        AcceptServiceRequestRequest body,
        string privacyPolicyVersion,
        string? correlationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var meetingType = await dbContext.Set<MeetingType>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                type => type.IsActive && type.Code == MeetingBookingMeetingTypes.Service,
                cancellationToken);
        if (meetingType is null)
        {
            return new AcceptServiceRequestFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                "Service meeting type is not configured.");
        }

        var durationMinutes = int.Parse(
            body.DurationMinutes!,
            NumberStyles.None,
            CultureInfo.InvariantCulture);
        var schedule = MeetingBookingScheduleRules.ParseSchedule(
            body.ScheduledDate!,
            body.StartTime!,
            durationMinutes);

        var notes = body.DetailedDescription.Trim();
        if (notes.Length > SubmissionPublicSettings.MeetingNotesMax)
        {
            notes = notes[..SubmissionPublicSettings.MeetingNotesMax];
        }

        var meetingIdempotencyKey = MeetingBookingScheduleRules.DeriveEmbeddedMeetingIdempotencyKey(
            request.IdempotencyKey);
        var fingerprint = MeetingBookingScheduleRules.ComputeEmbeddedFingerprint(
            meetingIdempotencyKey,
            request.RequesterName,
            request.Email,
            request.RequestTitle,
            notes,
            schedule.DurationMinutes,
            body.ScheduledDate!,
            body.StartTime!);

        var booking = new MeetingBooking
        {
            Id = Guid.NewGuid(),
            ReferenceCode = await AllocateMeetingReferenceCodeAsync(cancellationToken),
            IdempotencyKey = meetingIdempotencyKey,
            RequestFingerprint = fingerprint,
            RequesterName = request.RequesterName,
            Email = request.Email,
            Topic = request.RequestTitle,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes,
            MeetingTypeId = meetingType.Id,
            ServiceRequestId = request.Id,
            DurationMinutes = schedule.DurationMinutes,
            ScheduledDate = schedule.ScheduledDate,
            StartTime = schedule.StartTime,
            SecurityStatus = MeetingBookingSecurityStatuses.Clean,
            BusinessStatus = MeetingBookingBusinessStatuses.Submitted,
            PrivacyConsentAt = now,
            PrivacyPolicyVersion = privacyPolicyVersion,
            CreatedAt = now,
        };

        dbContext.Set<MeetingBooking>().Add(booking);
        dbContext.Set<MeetingBookingStatusHistory>().Add(new MeetingBookingStatusHistory
        {
            Id = Guid.NewGuid(),
            MeetingBookingId = booking.Id,
            PreviousBusinessStatus = null,
            NewBusinessStatus = MeetingBookingBusinessStatuses.Submitted,
            ChangedAt = now,
            ReviewerSubject = SystemActors.ReviewerSubject,
            ReviewerDisplaySnapshot = null,
            Reason = SystemActors.AcceptanceReason,
            CorrelationId = correlationId,
        });

        return null;
    }

    private async Task<string> AllocateMeetingReferenceCodeAsync(CancellationToken cancellationToken)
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

    private async Task<bool> IdempotencyExistsAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken) =>
        await dbContext.Set<ServiceRequest>()
            .AsNoTracking()
            .AnyAsync(request => request.IdempotencyKey == idempotencyKey, cancellationToken);

    private async Task<string> AllocateReferenceCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var code = referenceCodeGenerator.Generate();
            var exists = await dbContext.Set<ServiceRequest>()
                .AsNoTracking()
                .AnyAsync(request => request.ReferenceCode == code, cancellationToken);
            if (!exists)
            {
                return code;
            }
        }

        throw new InvalidOperationException("Unable to allocate a unique service request reference code.");
    }

    private async Task<DepartmentPageContent?> ResolveDepartmentAsync(
        string departmentSlug,
        CancellationToken cancellationToken) =>
        await dbContext.Set<DepartmentPageContent>()
            .AsNoTracking()
            .Where(entity =>
                !entity.IsArchived
                && entity.IsPublished
                && entity.PublishedRevisionId != null
                && entity.Slug == departmentSlug)
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<Service?> ResolveServiceAsync(
        Guid departmentId,
        string serviceSlug,
        CancellationToken cancellationToken) =>
        await dbContext.Set<Service>()
            .AsNoTracking()
            .Where(entity =>
                !entity.IsArchived
                && entity.IsPublished
                && entity.PublishedRevisionId != null
                && entity.DepartmentId == departmentId
                && entity.Slug == serviceSlug)
            .SingleOrDefaultAsync(cancellationToken);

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

    private static AcceptServiceRequestFailure? Validate(
        AcceptServiceRequestRequest body,
        IReadOnlyList<ServiceRequestAttachmentUpload> attachments)
    {
        if (string.IsNullOrWhiteSpace(body.RequesterName)
            || body.RequesterName.Trim().Length > RequesterNameMax)
        {
            return Validation("requesterName is required and must be at most 100 characters.");
        }

        if (string.IsNullOrWhiteSpace(body.Email)
            || body.Email.Trim().Length > EmailMax
            || !body.Email.Contains('@', StringComparison.Ordinal))
        {
            return Validation("email is required and must be a valid email address.");
        }

        if (string.IsNullOrWhiteSpace(body.DepartmentSlug)
            || !IsSlug(body.DepartmentSlug.Trim()))
        {
            return Validation("departmentSlug must be a valid slug.");
        }

        if (body.ServiceSlug is not null
            && (string.IsNullOrWhiteSpace(body.ServiceSlug) || !IsSlug(body.ServiceSlug.Trim())))
        {
            return Validation("serviceSlug must be a valid slug when provided.");
        }

        if (string.IsNullOrWhiteSpace(body.RequestTitle)
            || body.RequestTitle.Trim().Length > RequestTitleMax)
        {
            return Validation("requestTitle is required and must be at most 160 characters.");
        }

        if (string.IsNullOrWhiteSpace(body.DetailedDescription)
            || body.DetailedDescription.Trim().Length > DetailedDescriptionMax)
        {
            return Validation("detailedDescription is required.");
        }

        if (body.Organization is { Length: > OrganizationMax })
        {
            return Validation("organization must be at most 150 characters.");
        }

        if (body.PreferredTimeline is { Length: > PreferredTimelineMax })
        {
            return Validation("preferredTimeline must be at most 200 characters.");
        }

        if (!body.PrivacyConsent)
        {
            return Validation("privacyConsent must be true.");
        }

        if (body.RequestMeeting is not null
            && body.RequestMeeting is not ("true" or "false"))
        {
            return Validation("requestMeeting must be true or false when provided.");
        }

        if (string.Equals(body.RequestMeeting, "true", StringComparison.Ordinal))
        {
            var scheduleError = MeetingBookingScheduleRules.ValidateScheduleFields(
                body.ScheduledDate,
                body.StartTime,
                body.DurationMinutes);
            if (scheduleError is not null)
            {
                return Validation(scheduleError);
            }
        }
        else if (
            body.ScheduledDate is not null
            || body.StartTime is not null
            || body.DurationMinutes is not null)
        {
            return Validation(
                "scheduledDate, startTime, and durationMinutes require requestMeeting=true.");
        }

        if (attachments.Count > SubmissionFileLimits.MaxServiceAttachmentCount)
        {
            return Validation(
                $"attachments must contain at most {SubmissionFileLimits.MaxServiceAttachmentCount} files.");
        }

        long totalBytes = 0;
        foreach (var attachment in attachments)
        {
            if (attachment.Length <= 0)
            {
                return Validation("attachments must not include empty files.");
            }

            if (attachment.Length > SubmissionFileLimits.MaxServiceAttachmentBytes)
            {
                return Validation(
                    $"Each attachment must be at most {SubmissionFileLimits.MaxServiceAttachmentBytes} bytes.");
            }

            totalBytes += attachment.Length;
            var extension = Path.GetExtension(attachment.FileName)?.ToLowerInvariant() ?? string.Empty;
            if (!SubmissionPublicSettings.AllowedAttachmentExtensions.Contains(
                    extension,
                    StringComparer.Ordinal))
            {
                return Validation("attachments contain a disallowed file type.");
            }
        }

        if (totalBytes > SubmissionFileLimits.MaxServiceAttachmentTotalBytes)
        {
            return Validation(
                $"Total attachment size must be at most {SubmissionFileLimits.MaxServiceAttachmentTotalBytes} bytes.");
        }

        return null;
    }

    private static bool IsSlug(string value)
    {
        if (value.Length == 0)
        {
            return false;
        }

        for (var index = 0; index < value.Length; index++)
        {
            var ch = value[index];
            var isValid =
                (ch is >= 'a' and <= 'z')
                || (ch is >= '0' and <= '9')
                || ch == '-';
            if (!isValid)
            {
                return false;
            }
        }

        return true;
    }

    private static AcceptServiceRequestFailure Validation(string detail) =>
        new(StatusCodes.Status400BadRequest, "ASQ-VALIDATION", detail);

    private static string ComputeFingerprint(
        Guid idempotencyKey,
        AcceptServiceRequestRequest body,
        string departmentSlug,
        string? serviceSlug,
        IReadOnlyList<PreparedAttachment> attachments)
    {
        var attachmentMaterial = string.Join(
            ';',
            attachments
                .OrderBy(item => item.Checksum, StringComparer.Ordinal)
                .ThenBy(item => item.FileName, StringComparer.Ordinal)
                .Select(item =>
                    $"{item.Checksum}:{item.SizeBytes}:{item.ContentType ?? ""}:{item.FileName}"));

        var material = string.Join(
            '|',
            "v1",
            idempotencyKey.ToString("D"),
            body.RequesterName.Trim(),
            body.Email.Trim().ToLowerInvariant(),
            departmentSlug,
            serviceSlug ?? string.Empty,
            body.RequestTitle.Trim(),
            body.DetailedDescription.Trim(),
            (body.Organization ?? string.Empty).Trim(),
            (body.PreferredTimeline ?? string.Empty).Trim(),
            body.PrivacyConsent ? "1" : "0",
            body.RequestMeeting ?? string.Empty,
            body.ScheduledDate ?? string.Empty,
            body.StartTime ?? string.Empty,
            body.DurationMinutes ?? string.Empty,
            attachmentMaterial);

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static void DisposePrepared(IEnumerable<PreparedAttachment> attachments)
    {
        foreach (var attachment in attachments)
        {
            attachment.Content.Dispose();
        }
    }

    private sealed record PreparedAttachment(
        string FileName,
        string? ContentType,
        long SizeBytes,
        string Checksum,
        MemoryStream Content);

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status409Conflict = 409;
        public const int Status503ServiceUnavailable = 503;
    }
}
