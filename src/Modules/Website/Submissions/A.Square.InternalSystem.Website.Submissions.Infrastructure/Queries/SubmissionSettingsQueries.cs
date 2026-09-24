using A.Square.InternalSystem.Persistence.Abstractions;
using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.Ports;
using A.Square.InternalSystem.Website.Submissions.Domain;
using A.Square.InternalSystem.Website.Submissions.Infrastructure.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace A.Square.InternalSystem.Website.Submissions.Infrastructure.Queries;

internal sealed class SubmissionSettingsQueries(
    IInternalSystemDbSession dbContext,
    IOptions<SubmissionsOptions> submissionsOptions) : ISubmissionSettingsQueries
{
    public async Task<SubmissionSettingsDto> GetAsync(CancellationToken cancellationToken)
    {
        var privacyVersion = await ResolvePrivacyPolicyVersionAsync(cancellationToken);
        var options = submissionsOptions.Value;

        return new SubmissionSettingsDto(
            privacyVersion,
            new CareerApplicationSettingsDto(
                Enabled: options.Careers.Enabled,
                AllowedCvExtensions: SubmissionPublicSettings.AllowedCvExtensions,
                MaxCvBytes: SubmissionFileLimits.MaxCareerCvBytes,
                ExactlyOneCvRequired: true),
            new ServiceRequestSettingsDto(
                Enabled: options.ServiceRequests.Enabled,
                AllowedAttachmentExtensions: SubmissionPublicSettings.AllowedAttachmentExtensions,
                MaxAttachmentCount: SubmissionFileLimits.MaxServiceAttachmentCount,
                MaxAttachmentBytes: SubmissionFileLimits.MaxServiceAttachmentBytes,
                MaxTotalAttachmentBytes: SubmissionFileLimits.MaxServiceAttachmentTotalBytes),
            new MeetingBookingSettingsDto(
                Enabled: options.MeetingBookings.Enabled,
                NameMax: SubmissionPublicSettings.MeetingNameMax,
                EmailMax: SubmissionPublicSettings.MeetingEmailMax,
                TopicMax: SubmissionPublicSettings.MeetingTopicMax,
                NotesMax: SubmissionPublicSettings.MeetingNotesMax));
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
