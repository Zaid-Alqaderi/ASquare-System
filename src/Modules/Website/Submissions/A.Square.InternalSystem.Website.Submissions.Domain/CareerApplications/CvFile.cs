namespace A.Square.InternalSystem.Website.Submissions.Domain;

public sealed class CvFile
{
    public Guid Id { get; set; }

    public Guid ApplicationId { get; set; }

    public required string OriginalFilename { get; set; }

    public required string StorageKey { get; set; }

    public required string ContentType { get; set; }

    public long SizeBytes { get; set; }

    public required string Checksum { get; set; }

    public required string ScanStatus { get; set; }

    public DateTimeOffset? ScannedAt { get; set; }

    public DateTimeOffset UploadedAt { get; set; }
}
