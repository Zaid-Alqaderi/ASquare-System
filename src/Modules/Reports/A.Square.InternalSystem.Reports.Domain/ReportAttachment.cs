namespace A.Square.InternalSystem.Reports.Domain;

public sealed class ReportAttachment
{
    private ReportAttachment() { }
    public ReportAttachment(Guid id, Guid reportId, Guid storedFileObjectId, string originalFileName, Guid uploadedByEmployeeId, DateTimeOffset uploadedAt)
    {
        if (id == Guid.Empty || reportId == Guid.Empty || storedFileObjectId == Guid.Empty || uploadedByEmployeeId == Guid.Empty)
            throw new ArgumentException("Attachment identifiers must be non-empty.");
        Id = id;
        ReportId = reportId;
        StoredFileObjectId = storedFileObjectId;
        OriginalFileName = originalFileName;
        UploadedByEmployeeId = uploadedByEmployeeId;
        UploadedAt = uploadedAt;
    }
    public Guid Id { get; private set; }
    public Guid ReportId { get; private set; }
    public Guid StoredFileObjectId { get; private set; }
    public string OriginalFileName { get; private set; } = null!;
    public Guid UploadedByEmployeeId { get; private set; }
    public DateTimeOffset UploadedAt { get; private set; }
}
