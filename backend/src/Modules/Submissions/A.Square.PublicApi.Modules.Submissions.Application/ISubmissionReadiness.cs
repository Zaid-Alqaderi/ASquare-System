namespace A.Square.PublicApi.Modules.Submissions.Application;

public interface ISubmissionReadiness
{
    bool CanProduceSettingsRepresentation { get; }

    bool CareerApplicationsAreEffectivelyEnabled { get; }

    bool ServiceRequestsAreEffectivelyEnabled { get; }

    string PublicPrivacyPolicyVersion { get; }

    string? StaffNotificationRecipient { get; }
}
