using A.Square.InternalSystem.Modules.Files.Domain;

namespace A.Square.InternalSystem.Modules.Files.Application;

public interface IFilesService
{
    Task<IReadOnlyList<RepositoryFileSnapshot>> ListAsync(
        Guid actorEmployeeId,
        bool includeArchived,
        CancellationToken cancellationToken,
        Guid? departmentId = null);

    Task<RepositoryFileSnapshot> GetAsync(
        Guid actorEmployeeId,
        Guid repositoryFileId,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<RepositoryFileVersionSnapshot>> GetVersionsAsync(
        Guid actorEmployeeId,
        Guid repositoryFileId,
        bool includeArchived,
        CancellationToken cancellationToken);

    Task<RepositoryFileSnapshot> UploadAsync(
        UploadFileCommand command,
        CancellationToken cancellationToken);

    Task<RepositoryFileSnapshot> RenameAsync(
        RenameFileCommand command,
        CancellationToken cancellationToken);

    Task<RepositoryFileSnapshot> ReplaceAsync(
        ReplaceFileCommand command,
        CancellationToken cancellationToken);

    Task<RepositoryFileSnapshot> ArchiveAsync(
        ArchiveFileCommand command,
        CancellationToken cancellationToken);

    Task<RepositoryFileSnapshot> RestoreAsync(
        RestoreFileCommand command,
        CancellationToken cancellationToken);

    Task<FileDownload> DownloadAsync(
        Guid actorEmployeeId,
        Guid repositoryFileId,
        Guid? versionId,
        Guid correlationId,
        CancellationToken cancellationToken);
}
