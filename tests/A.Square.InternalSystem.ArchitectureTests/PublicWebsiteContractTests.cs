using A.Square.InternalSystem.Website.Content.Domain;
using A.Square.InternalSystem.Website.Submissions.Application.Contracts;
using A.Square.InternalSystem.Website.Submissions.Application.Ports;
using A.Square.InternalSystem.Website.Submissions.Application.Settings.GetSubmissionSettings;
using A.Square.InternalSystem.Website.Submissions.Domain;

namespace A.Square.InternalSystem.ArchitectureTests;

public sealed class PublicWebsiteContractTests
{
    [Fact]
    public void Legal_document_kind_slugs_match_frontend_loaders()
    {
        Assert.Equal(LegalDocumentKinds.Privacy, LegalDocumentKinds.FromSlug("privacy"));
        Assert.Equal(LegalDocumentKinds.TermsAndConditions, LegalDocumentKinds.FromSlug("terms-and-conditions"));
        Assert.Equal(LegalDocumentKinds.PoliciesAndTerms, LegalDocumentKinds.FromSlug("policies-and-terms"));
        Assert.Null(LegalDocumentKinds.FromSlug("unknown"));
    }

    [Fact]
    public async Task Submission_settings_handler_returns_fail_closed_public_defaults()
    {
        // Channel Enabled flags are host-configured (Submissions:*:Enabled); this stub
        // asserts fail-closed defaults and stable public limits when channels are off.
        var handler = new GetSubmissionSettingsHandler(new StubSubmissionSettingsQueries());
        var settings = await handler.ExecuteAsync(CancellationToken.None);

        Assert.Equal(SubmissionPublicSettings.FallbackPrivacyPolicyVersion, settings.PrivacyPolicyVersion);
        Assert.False(settings.CareerApplications.Enabled);
        Assert.Equal(SubmissionFileLimits.MaxCareerCvBytes, settings.CareerApplications.MaxCvBytes);
        Assert.Equal(SubmissionPublicSettings.AllowedCvExtensions, settings.CareerApplications.AllowedCvExtensions);
        Assert.False(settings.ServiceRequests.Enabled);
        Assert.Equal(SubmissionFileLimits.MaxServiceAttachmentCount, settings.ServiceRequests.MaxAttachmentCount);
        Assert.False(settings.MeetingBookings.Enabled);
        Assert.Equal(SubmissionPublicSettings.MeetingNameMax, settings.MeetingBookings.NameMax);
    }

    private sealed class StubSubmissionSettingsQueries : ISubmissionSettingsQueries
    {
        public Task<SubmissionSettingsDto> GetAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new SubmissionSettingsDto(
                SubmissionPublicSettings.FallbackPrivacyPolicyVersion,
                new CareerApplicationSettingsDto(
                    false,
                    SubmissionPublicSettings.AllowedCvExtensions,
                    SubmissionFileLimits.MaxCareerCvBytes,
                    true),
                new ServiceRequestSettingsDto(
                    false,
                    SubmissionPublicSettings.AllowedAttachmentExtensions,
                    SubmissionFileLimits.MaxServiceAttachmentCount,
                    SubmissionFileLimits.MaxServiceAttachmentBytes,
                    SubmissionFileLimits.MaxServiceAttachmentTotalBytes),
                new MeetingBookingSettingsDto(
                    false,
                    SubmissionPublicSettings.MeetingNameMax,
                    SubmissionPublicSettings.MeetingEmailMax,
                    SubmissionPublicSettings.MeetingTopicMax,
                    SubmissionPublicSettings.MeetingNotesMax)));
    }
}
