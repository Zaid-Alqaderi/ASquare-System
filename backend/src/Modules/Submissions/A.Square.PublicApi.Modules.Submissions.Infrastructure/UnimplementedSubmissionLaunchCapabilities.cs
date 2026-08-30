using A.Square.PublicApi.Modules.Submissions.Application;

namespace A.Square.PublicApi.Modules.Submissions.Infrastructure;

internal sealed class UnimplementedSubmissionLaunchCapabilities : ISubmissionLaunchCapabilities
{
    public bool ScanResultProcessingIsReady => false;

    public bool ReceiptDeliveryIsReady => false;

    public bool InternalInboxIsReady => false;

    public bool MalwareScanningOperationsAreReady => false;

    public bool CostSuitabilityIsApproved => false;

    public bool PrivacyNoticeIsPublished => false;
}
