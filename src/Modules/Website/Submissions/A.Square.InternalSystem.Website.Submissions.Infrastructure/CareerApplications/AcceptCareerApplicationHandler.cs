using A.Square.InternalSystem.FileStorage.Application;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using A.Square.InternalSystem.Careers.Domain;
using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Turnstile;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.CareerApplications.AcceptCareerApplication;
using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.CareerApplications;

internal sealed class AcceptCareerApplicationHandler(
    IInternalSystemDbSession dbContext,
    IFileObjectStore objectStore,
    ITurnstileVerifier turnstileVerifier,
    IWebsiteIntakeGate intakeGate,
    SubmissionReferenceCodeGenerator referenceCodeGenerator,
    TimeProvider timeProvider) : IAcceptCareerApplication
{
    private const string ReceiptMessage =
        "We received your application. Our team will follow up by email.";

    private const int FullNameMax = 100;
    private const int EmailMax = 254;
    private const int CoverNoteMax = 5_000;

    private static readonly JsonSerializerOptions PayloadJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<AcceptCareerApplicationResult> ExecuteAsync(
        AcceptCareerApplicationCommand command,
        CancellationToken cancellationToken)
    {
        var intake = await intakeGate.LoadAsync(cancellationToken);
        var closed = intake.Evaluate(IntakeChannel.Careers, timeProvider.GetUtcNow());
        if (closed != IntakeClosedReason.Open)
        {
            return new AcceptCareerApplicationFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                closed == IntakeClosedReason.OutsideHours
                    ? "Career applications are only accepted during our available hours."
                    : "Career applications are temporarily unavailable.");
        }

        var turnstileOutcome = await turnstileVerifier.VerifyAsync(
            command.TurnstileToken ?? string.Empty,
            remoteIp: null,
            cancellationToken);
        if (turnstileOutcome == TurnstileVerificationOutcome.Invalid)
        {
            return new AcceptCareerApplicationFailure(
                StatusCodes.Status400BadRequest,
                "ASQ-VALIDATION",
                "X-ASQ-Turnstile-Token is invalid.");
        }

        if (turnstileOutcome == TurnstileVerificationOutcome.Unavailable)
        {
            return new AcceptCareerApplicationFailure(
                StatusCodes.Status503ServiceUnavailable,
                "ASQ-DEPENDENCY-UNAVAILABLE",
                "Turnstile verification is temporarily unavailable.");
        }

        var opportunityOutcome = await ResolveOpportunityAsync(command.Slug, cancellationToken);
        if (opportunityOutcome.Failure is not null)
        {
            return opportunityOutcome.Failure;
        }

        var opportunity = opportunityOutcome.Opportunity!;

        var validationError = Validate(command.Body, command.Cv);
        if (validationError is not null)
        {
            return validationError;
        }

        await using var source = command.Cv.OpenReadStream();
        var buffer = new MemoryStream();
        await source.CopyToAsync(buffer, cancellationToken);
        buffer.Position = 0;
        var checksum = Convert.ToHexString(SHA256.HashData(buffer.ToArray())).ToLowerInvariant();
        buffer.Position = 0;

        var prepared = new PreparedCv(
            command.Cv.FileName,
            string.IsNullOrWhiteSpace(command.Cv.ContentType) ? null : command.Cv.ContentType.Trim(),
            buffer.Length,
            checksum,
            buffer);

        var body = command.Body;
        var fingerprint = ComputeFingerprint(
            command.IdempotencyKey,
            opportunity.Id,
            body,
            prepared);

        var existing = await dbContext.Set<CareerApplication>()
            .AsNoTracking()
            .SingleOrDefaultAsync(
                application => application.IdempotencyKey == command.IdempotencyKey,
                cancellationToken);

        if (existing is not null)
        {
            prepared.Content.Dispose();
            if (!string.Equals(existing.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return new AcceptCareerApplicationFailure(
                    StatusCodes.Status409Conflict,
                    "ASQ-IDEMPOTENCY-CONFLICT",
                    "Idempotency-Key was reused with a different request payload.");
            }

            return new AcceptCareerApplicationSuccess(
                new SubmissionAcceptedDto(
                    existing.ReferenceCode,
                    existing.CreatedAt,
                    ReceiptMessage),
                AlreadyAccepted: true);
        }

        var applicationId = Guid.NewGuid();
        var now = timeProvider.GetUtcNow();
        var privacyPolicyVersion = await ResolvePrivacyPolicyVersionAsync(cancellationToken);
        string? writtenKey = null;

        try
        {
            var blobKey = SubmissionFileStorage.NewBlobKey($"career-applications/{applicationId:D}/cv", prepared.FileName);
            prepared.Content.Position = 0;
            await objectStore.UploadAsync(
                SubmissionFileStorage.Container,
                blobKey,
                prepared.Content,
                prepared.ContentType ?? "application/octet-stream",
                prepared.SizeBytes,
                prepared.Checksum,
                cancellationToken);
            writtenKey = blobKey;

            var application = new CareerApplication
            {
                Id = applicationId,
                ReferenceCode = await AllocateReferenceCodeAsync(cancellationToken),
                IdempotencyKey = command.IdempotencyKey,
                RequestFingerprint = fingerprint,
                OpportunityId = opportunity.Id,
                ApplicantName = body.FullName.Trim(),
                Email = body.Email.Trim(),
                Phone = null,
                CoverNote = string.IsNullOrWhiteSpace(body.CoverNote) ? null : body.CoverNote.Trim(),
                SecurityStatus = SubmissionSecurityStatuses.PendingScan,
                BusinessStatus = null,
                WorkflowVersion = 1,
                PrivacyConsentAt = now,
                PrivacyPolicyVersion = privacyPolicyVersion,
                CreatedAt = now,
            };

            var cvFile = new CvFile
            {
                Id = Guid.NewGuid(),
                ApplicationId = applicationId,
                OriginalFilename = Path.GetFileName(prepared.FileName),
                StorageKey = blobKey,
                ContentType = prepared.ContentType ?? "application/octet-stream",
                SizeBytes = prepared.SizeBytes,
                Checksum = prepared.Checksum,
                ScanStatus = FileScanStatuses.Pending,
                ScannedAt = null,
                UploadedAt = now,
            };

            dbContext.Set<CareerApplication>().Add(application);
            dbContext.Set<CvFile>().Add(cvFile);

            var receiptPayload = JsonSerializer.Serialize(
                new
                {
                    referenceCode = application.ReferenceCode,
                    submittedAt = application.CreatedAt,
                    opportunitySlug = opportunity.Slug,
                    opportunityTitle = opportunity.Title,
                },
                PayloadJsonOptions);

            dbContext.Set<NotificationOutbox>().Add(new NotificationOutbox
            {
                Id = Guid.NewGuid(),
                NotificationType = NotificationTypes.CareerApplicationReceipt,
                Recipient = application.Email,
                AggregateType = NotificationAggregateTypes.CareerApplication,
                AggregateId = applicationId,
                PayloadJson = receiptPayload,
                Status = NotificationOutboxStatuses.Pending,
                AttemptCount = 0,
                NextAttemptAt = now,
                CreatedAt = now,
            });

            await dbContext.SaveChangesAsync(cancellationToken);

            return new AcceptCareerApplicationSuccess(
                new SubmissionAcceptedDto(
                    application.ReferenceCode,
                    application.CreatedAt,
                    ReceiptMessage),
                AlreadyAccepted: false);
        }
        catch (DbUpdateException)
        {
            if (writtenKey is not null)
            {
                await CompensateStoredFileAsync(writtenKey, CancellationToken.None);
            }

            if (!await IdempotencyExistsAsync(command.IdempotencyKey, cancellationToken))
            {
                throw;
            }

            var raced = await dbContext.Set<CareerApplication>()
                .AsNoTracking()
                .SingleAsync(
                    application => application.IdempotencyKey == command.IdempotencyKey,
                    cancellationToken);

            if (!string.Equals(raced.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            {
                return new AcceptCareerApplicationFailure(
                    StatusCodes.Status409Conflict,
                    "ASQ-IDEMPOTENCY-CONFLICT",
                    "Idempotency-Key was reused with a different request payload.");
            }

            return new AcceptCareerApplicationSuccess(
                new SubmissionAcceptedDto(
                    raced.ReferenceCode,
                    raced.CreatedAt,
                    ReceiptMessage),
                AlreadyAccepted: true);
        }
        catch
        {
            if (writtenKey is not null)
            {
                await CompensateStoredFileAsync(writtenKey, CancellationToken.None);
            }

            throw;
        }
        finally
        {
            prepared.Content.Dispose();
        }
    }

    private async Task CompensateStoredFileAsync(string writtenKey, CancellationToken cancellationToken)
    {
        try
        {
            await objectStore.DeleteIfExistsAsync(SubmissionFileStorage.Container, writtenKey, cancellationToken);
        }
        catch
        {
            // Best-effort orphan cleanup.
        }
    }

    private async Task<bool> IdempotencyExistsAsync(
        Guid idempotencyKey,
        CancellationToken cancellationToken) =>
        await dbContext.Set<CareerApplication>()
            .AsNoTracking()
            .AnyAsync(application => application.IdempotencyKey == idempotencyKey, cancellationToken);

    private async Task<string> AllocateReferenceCodeAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var code = referenceCodeGenerator.Generate();
            var exists = await dbContext.Set<CareerApplication>()
                .AsNoTracking()
                .AnyAsync(application => application.ReferenceCode == code, cancellationToken);
            if (!exists)
            {
                return code;
            }
        }

        throw new InvalidOperationException("Unable to allocate a unique career application reference code.");
    }

    private async Task<(CareerOpportunity? Opportunity, AcceptCareerApplicationFailure? Failure)>
        ResolveOpportunityAsync(string slug, CancellationToken cancellationToken)
    {
        var normalizedSlug = slug.Trim();
        if (normalizedSlug.Length == 0 || !IsSlug(normalizedSlug))
        {
            return (
                null,
                new AcceptCareerApplicationFailure(
                    StatusCodes.Status400BadRequest,
                    "ASQ-VALIDATION",
                    "slug must be a valid slug."));
        }

        var opportunity = await dbContext.Set<CareerOpportunity>()
            .AsNoTracking()
            .SingleOrDefaultAsync(entity => entity.Slug == normalizedSlug, cancellationToken);

        if (opportunity is null)
        {
            return (
                null,
                new AcceptCareerApplicationFailure(
                    StatusCodes.Status404NotFound,
                    "ASQ-NOT-FOUND",
                    "Opportunity was not found."));
        }

        var now = timeProvider.GetUtcNow();
        var isApplicable =
            opportunity.Status == CareerOpportunityStatuses.Open
            && opportunity.PublishedAt is not null
            && opportunity.PublishedAt <= now
            && (opportunity.Deadline is null || opportunity.Deadline >= now);

        if (isApplicable)
        {
            var departmentPublished = await dbContext.Set<DepartmentPageContent>()
                .AsNoTracking()
                .AnyAsync(
                    entity =>
                        !entity.IsArchived
                        && entity.IsPublished
                        && entity.PublishedRevisionId != null
                        && entity.OrganizationDepartmentId == opportunity.DepartmentId,
                    cancellationToken);
            isApplicable = departmentPublished;
        }

        if (!isApplicable)
        {
            return (
                null,
                new AcceptCareerApplicationFailure(
                    StatusCodes.Status409Conflict,
                    "ASQ-OPPORTUNITY-CLOSED",
                    "This opportunity is no longer accepting applications."));
        }

        return (opportunity, null);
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

    private static AcceptCareerApplicationFailure? Validate(
        AcceptCareerApplicationRequest body,
        CvFileUpload cv)
    {
        if (string.IsNullOrWhiteSpace(body.FullName)
            || body.FullName.Trim().Length > FullNameMax)
        {
            return Validation("fullName is required and must be at most 100 characters.");
        }

        if (string.IsNullOrWhiteSpace(body.Email)
            || body.Email.Trim().Length > EmailMax
            || !body.Email.Contains('@', StringComparison.Ordinal))
        {
            return Validation("email is required and must be a valid email address.");
        }

        if (body.CoverNote is { Length: > CoverNoteMax }
            || (body.CoverNote is not null && body.CoverNote.Trim().Length > CoverNoteMax))
        {
            return Validation($"coverNote must be at most {CoverNoteMax} characters.");
        }

        if (!body.PrivacyConsent)
        {
            return Validation("privacyConsent must be true.");
        }

        if (cv.Length <= 0)
        {
            return Validation("cv is required.");
        }

        if (cv.Length > SubmissionFileLimits.MaxCareerCvBytes)
        {
            return Validation($"cv must be at most {SubmissionFileLimits.MaxCareerCvBytes} bytes.");
        }

        var extension = Path.GetExtension(cv.FileName)?.ToLowerInvariant() ?? string.Empty;
        if (!SubmissionPublicSettings.AllowedCvExtensions.Contains(extension, StringComparer.Ordinal))
        {
            return Validation("cv must be a PDF or DOCX file.");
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

    private static AcceptCareerApplicationFailure Validation(string detail) =>
        new(StatusCodes.Status400BadRequest, "ASQ-VALIDATION", detail);

    private static string ComputeFingerprint(
        Guid idempotencyKey,
        Guid opportunityId,
        AcceptCareerApplicationRequest body,
        PreparedCv cv)
    {
        var material = string.Join(
            '|',
            "v1",
            idempotencyKey.ToString("D"),
            opportunityId.ToString("D"),
            body.FullName.Trim(),
            body.Email.Trim().ToLowerInvariant(),
            (body.CoverNote ?? string.Empty).Trim(),
            body.PrivacyConsent ? "1" : "0",
            $"{cv.Checksum}:{cv.SizeBytes}:{cv.ContentType ?? ""}:{cv.FileName}");

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed record PreparedCv(
        string FileName,
        string? ContentType,
        long SizeBytes,
        string Checksum,
        MemoryStream Content);

    private static class StatusCodes
    {
        public const int Status400BadRequest = 400;
        public const int Status404NotFound = 404;
        public const int Status409Conflict = 409;
        public const int Status503ServiceUnavailable = 503;
    }
}
