namespace A.Square.InternalSystem.FilesRepository.Domain;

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
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A version id is required.", nameof(id));
        }

        if (repositoryFileId == Guid.Empty)
        {
            throw new ArgumentException("A repository file id is required.", nameof(repositoryFileId));
        }

        if (versionNumber <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(versionNumber), "Version number must be positive.");
        }

        if (storedFileObjectId == Guid.Empty)
        {
            throw new ArgumentException("A stored file object id is required.", nameof(storedFileObjectId));
        }

        if (uploadedByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An uploader employee id is required.", nameof(uploadedByEmployeeId));
        }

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

    public RepositoryFile? RepositoryFile { get; private set; }
}
