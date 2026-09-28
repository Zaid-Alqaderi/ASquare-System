using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.Ports;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Queries;

internal sealed class SubmissionSettingsQueries(
    IInternalSystemDbSession dbContext,
    IWebsiteIntakeGate intakeGate,
    TimeProvider timeProvider) : ISubmissionSettingsQueries
{
    public async Task<SubmissionSettingsDto> GetAsync(CancellationToken cancellationToken)
    {
        var privacyVersion = await ResolvePrivacyPolicyVersionAsync(cancellationToken);
        var intake = await intakeGate.LoadAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();
        var careers = intake.Evaluate(IntakeChannel.Careers, now);
        var services = intake.Evaluate(IntakeChannel.ServiceRequests, now);
        var meetings = intake.Evaluate(IntakeChannel.MeetingBookings, now);

        return new SubmissionSettingsDto(
            privacyVersion,
            new CareerApplicationSettingsDto(
                Enabled: careers == IntakeClosedReason.Open,
                AllowedCvExtensions: SubmissionPublicSettings.AllowedCvExtensions,
                MaxCvBytes: SubmissionFileLimits.MaxCareerCvBytes,
                ExactlyOneCvRequired: true,
                ClosedReason: IntakeSnapshot.Code(careers)),
            new ServiceRequestSettingsDto(
                Enabled: services == IntakeClosedReason.Open,
                AllowedAttachmentExtensions: SubmissionPublicSettings.AllowedAttachmentExtensions,
                MaxAttachmentCount: SubmissionFileLimits.MaxServiceAttachmentCount,
                MaxAttachmentBytes: SubmissionFileLimits.MaxServiceAttachmentBytes,
                MaxTotalAttachmentBytes: SubmissionFileLimits.MaxServiceAttachmentTotalBytes,
                ClosedReason: IntakeSnapshot.Code(services)),
            new MeetingBookingSettingsDto(
                Enabled: meetings == IntakeClosedReason.Open,
                NameMax: SubmissionPublicSettings.MeetingNameMax,
                EmailMax: SubmissionPublicSettings.MeetingEmailMax,
                TopicMax: SubmissionPublicSettings.MeetingTopicMax,
                NotesMax: SubmissionPublicSettings.MeetingNotesMax,
                ClosedReason: IntakeSnapshot.Code(meetings),
                Availability: new MeetingAvailabilitySettingsDto(
                    intake.Schedule.TimeZoneId,
                    intake.Schedule.Windows
                        .Select(window => new AvailabilityWindowDto(window.DayOfWeek, window.Start, window.End))
                        .ToArray())));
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
            return label.Trim();
        }

        return SubmissionPublicSettings.FallbackPrivacyPolicyVersion;
    }
}
