namespace A.Square.PublicApi.Modules.Submissions.Application;

public sealed class GetSubmissionSettingsQuery : IGetSubmissionSettingsQuery
{
    private readonly ISubmissionReadiness _readiness;

    public GetSubmissionSettingsQuery(ISubmissionReadiness readiness)
    {
        _readiness = readiness;
    }

    public SubmissionSettingsResult Execute()
    {
        if (!_readiness.CanProduceSettingsRepresentation)
        {
            return new SubmissionSettingsResult
            {
                CanProduceRepresentation = false,
            };
        }

        return new SubmissionSettingsResult
        {
            CanProduceRepresentation = true,
            Settings = new SubmissionSettingsDto(
                _readiness.PublicPrivacyPolicyVersion,
                new CareerApplicationSettingsDto(
                    _readiness.CareerApplicationsAreEffectivelyEnabled,
                    SubmissionLimits.AllowedCvExtensions,
                    SubmissionLimits.MaxCareerCvBytes,
                    ExactlyOneCvRequired: true),
                new ServiceRequestSettingsDto(
                    _readiness.ServiceRequestsAreEffectivelyEnabled,
                    SubmissionLimits.AllowedServiceAttachmentExtensions,
                    SubmissionLimits.MaxServiceAttachmentCount,
                    SubmissionLimits.MaxServiceAttachmentBytes,
                    SubmissionLimits.MaxServiceAttachmentTotalBytes)),
        };
    }
}
