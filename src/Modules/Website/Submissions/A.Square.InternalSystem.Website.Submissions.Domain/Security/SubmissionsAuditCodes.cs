namespace A.Square.InternalSystem.Website.Submissions.Domain;

/// <summary>
/// Shared Audit vocabulary for reviewer actions on submissions. Snapshots are deliberately minimal: the
/// business status only, never applicant contact details or file metadata.
/// </summary>
public static class SubmissionsAuditCodes
{
    public const string ModuleCode = "Submissions";
    public const int SnapshotSchemaVersion = 1;

    public const string ResourceTypeCareerApplication = "CareerApplication";
    public const string ResourceTypeServiceRequest = "ServiceRequest";
    public const string ResourceTypeMeetingBooking = "MeetingBooking";

    public const string CareerApplicationStatusChanged = "CareerApplicationStatusChanged";
    public const string ServiceRequestStatusChanged = "ServiceRequestStatusChanged";
    public const string MeetingBookingStatusChanged = "MeetingBookingStatusChanged";

    public const string SnapshotBusinessStatusKey = "business_status";
}
