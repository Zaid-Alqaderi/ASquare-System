namespace A.Square.InternalSystem.Modules.Files.Domain;

public sealed class RepositoryFileVersion
{
    private RepositoryFileVersion()
    {
    }

    public RepositoryFileVersion(
        Guid id,
        Guid repositoryFileId,
        int versionNumber,
        Guid storedFileObjectId,
        string originalFileName,
        Guid uploadedByEmployeeId,
        DateTimeOffset uploadedAt)
    {
        Id = id;
        RepositoryFileId = repositoryFileId;
        VersionNumber = versionNumber;
        StoredFileObjectId = storedFileObjectId;
        OriginalFileName = originalFileName;
        UploadedByEmployeeId = uploadedByEmployeeId;
        UploadedAt = uploadedAt;
    }

    public Guid Id { get; private set; }

    public Guid RepositoryFileId { get; private set; }

    public int VersionNumber { get; private set; }

    public Guid StoredFileObjectId { get; private set; }

    public string OriginalFileName { get; private set; } = null!;

    public Guid UploadedByEmployeeId { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public RepositoryFile RepositoryFile { get; private set; } = null!;

    public StoredFileObject StoredFileObject { get; private set; } = null!;
}
