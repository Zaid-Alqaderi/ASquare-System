namespace A.Square.InternalSystem.Reports.Application;

public static class ReportsAuditCodes
{
    public const string ModuleCode = "Reports";
    public const string ResourceType = "Report";
    public static readonly IReadOnlySet<string> Actions = new HashSet<string>(StringComparer.Ordinal)
    {
        "ReportCreated", "ReportUpdated", "ReportSubmitted", "ReportReviewApproved", "ReportCascadeAdvanced",
        "ReportApproved", "ReportReturned", "ReportAttachmentAdded",
    };
}
