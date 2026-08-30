namespace A.Square.PublicApi.Modules.Submissions.Application;

/// <summary>
/// Launch capabilities that are not implemented in WP13. Production registration must
/// keep these false; later worker/inbox packages replace the adapter explicitly.
/// These values are never taken from a production configuration switch.
/// </summary>
public interface ISubmissionLaunchCapabilities
{
    bool ScanResultProcessingIsReady { get; }

    bool ReceiptDeliveryIsReady { get; }

    bool InternalInboxIsReady { get; }

    bool MalwareScanningOperationsAreReady { get; }

    bool CostSuitabilityIsApproved { get; }

    bool PrivacyNoticeIsPublished { get; }
}
