namespace A.Square.InternalSystem.FileStorage.Domain;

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
        string scanStatus,
        DateTimeOffset? scannedAt,
        DateTimeOffset createdAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A stored-object id is required.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(blobContainer))
        {
            throw new ArgumentException("A blob container is required.", nameof(blobContainer));
        }

        if (string.IsNullOrWhiteSpace(blobKey))
        {
            throw new ArgumentException("A blob key is required.", nameof(blobKey));
        }

        if (string.IsNullOrWhiteSpace(contentType))
        {
            throw new ArgumentException("A content type is required.", nameof(contentType));
        }

        if (sizeBytes is < 1 or > FileStorageLimits.MaxFileSizeBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(sizeBytes), "Size must be between 1 and 104857600 bytes.");
        }

        if (sha256Hash is not { Length: 64 } || sha256Hash.Any(character =>
                character is not (>= '0' and <= '9' or >= 'a' and <= 'f')))
        {
            throw new ArgumentException("SHA-256 must be 64 lowercase hex characters.", nameof(sha256Hash));
        }

        if (!FileScanStatuses.All.Contains(scanStatus))
        {
            throw new ArgumentException("Scan status is invalid.", nameof(scanStatus));
        }

        if ((scanStatus == FileScanStatuses.Pending) != (scannedAt is null))
        {
            throw new ArgumentException("Pending scan status requires a null scanned_at; other statuses require a timestamp.");
        }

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

    public string ScanStatus { get; private set; } = null!;

    public DateTimeOffset? ScannedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsClean => string.Equals(ScanStatus, FileScanStatuses.Clean, StringComparison.Ordinal);
}

public static class FileStorageLimits
{
    public const long MaxFileSizeBytes = 104_857_600;
}
