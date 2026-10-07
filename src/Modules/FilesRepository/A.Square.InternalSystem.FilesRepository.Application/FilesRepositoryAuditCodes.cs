namespace A.Square.InternalSystem.FilesRepository.Application;

public static class FilesRepositoryAuditCodes
{
    public const string ModuleCode = "FilesRepository";
    public const string ResourceType = "RepositoryFile";
    public const string ResourceTypeLink = "RepositoryExternalLink";
    public const int SnapshotSchemaVersion = 1;

    public const string FileUploaded = "FileUploaded";
    public const string FileMetadataUpdated = "FileMetadataUpdated";
    public const string FileReplaced = "FileReplaced";
    public const string FileArchived = "FileArchived";
    public const string FileRestored = "FileRestored";
    public const string FileManageDenied = "FileManageDenied";

    public const string ExternalLinkCreated = "ExternalLinkCreated";
    public const string ExternalLinkUpdated = "ExternalLinkUpdated";
    public const string ExternalLinkArchived = "ExternalLinkArchived";
    public const string ExternalLinkRestored = "ExternalLinkRestored";
    public const string ExternalLinkManageDenied = "ExternalLinkManageDenied";
}
