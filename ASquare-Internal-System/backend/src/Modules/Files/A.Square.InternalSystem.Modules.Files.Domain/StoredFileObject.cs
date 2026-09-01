namespace A.Square.InternalSystem.Modules.Files.Domain;

public sealed class StoredFileObject
{
    private StoredFileObject()
    {
    }

    public StoredFileObject(
        Guid id,
        string blobContainer,
        string blobKey,
        string contentType,
        long sizeBytes,
        string sha256Hash,
        FileScanStatus scanStatus,
        DateTimeOffset? scannedAt,
        DateTimeOffset createdAt)
    {
        Id = id;
        BlobContainer = blobContainer;
        BlobKey = blobKey;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Sha256Hash = sha256Hash;
        ScanStatus = scanStatus;
        ScannedAt = scannedAt;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string BlobContainer { get; private set; } = null!;

    public string BlobKey { get; private set; } = null!;

    public string ContentType { get; private set; } = null!;

    public long SizeBytes { get; private set; }

    public string Sha256Hash { get; private set; } = null!;

    public FileScanStatus ScanStatus { get; private set; }

    public DateTimeOffset? ScannedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
}
