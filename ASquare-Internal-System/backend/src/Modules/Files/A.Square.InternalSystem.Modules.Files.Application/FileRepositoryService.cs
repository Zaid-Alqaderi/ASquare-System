using System.Text.Json;
using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Files.Domain;

namespace A.Square.InternalSystem.Modules.Files.Application;

public sealed class FileRepositoryService : IFilesService
{
    private readonly IFilesRepository _repository;
    private readonly IEmployeeAuthorization _employeeAuthorization;
    private readonly IArchivedFileAccessPolicy _archivedFileAccessPolicy;
    private readonly IFileObjectStore _objectStore;
    private readonly IFileScanner _scanner;
    private readonly FileValidator _validator;
    private readonly TimeProvider _timeProvider;

    public FileRepositoryService(
        IFilesRepository repository,
        IEmployeeAuthorization employeeAuthorization,
        IArchivedFileAccessPolicy archivedFileAccessPolicy,
        IFileObjectStore objectStore,
        IFileScanner scanner,
        FileValidator validator,
        TimeProvider timeProvider)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _employeeAuthorization = employeeAuthorization ?? throw new ArgumentNullException(nameof(employeeAuthorization));
        _archivedFileAccessPolicy = archivedFileAccessPolicy ?? throw new ArgumentNullException(nameof(archivedFileAccessPolicy));
        _objectStore = objectStore ?? throw new ArgumentNullException(nameof(objectStore));
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    public async Task<IReadOnlyList<RepositoryFileSnapshot>> ListAsync(
        Guid actorEmployeeId,
        bool includeArchived,
        CancellationToken cancellationToken,
        Guid? departmentId = null)
    {
        var authorization = await RequireActiveAsync(actorEmployeeId, cancellationToken);
        EnsureArchivedReadAllowed(authorization, includeArchived);
        var files = await _repository.ListAsync(
            authorization,
            departmentId,
            includeArchived,
            cancellationToken);
        return files
            .Where(file => FileVisibilityAuthorization.CanView(file, authorization))
            .Where(file => departmentId is null || file.VisibilityDepartmentId == departmentId)
            .ToArray();
    }

    public async Task<RepositoryFileSnapshot> GetAsync(
        Guid actorEmployeeId,
        Guid repositoryFileId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var authorization = await RequireActiveAsync(actorEmployeeId, cancellationToken);
        EnsureArchivedReadAllowed(authorization, includeArchived);
        return await RequireVisibleFileAsync(repositoryFileId, authorization, includeArchived, cancellationToken);
    }

    public async Task<IReadOnlyList<RepositoryFileVersionSnapshot>> GetVersionsAsync(
        Guid actorEmployeeId,
        Guid repositoryFileId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var authorization = await RequireActiveAsync(actorEmployeeId, cancellationToken);
        EnsureArchivedReadAllowed(authorization, includeArchived);
        var file = await RequireVisibleFileAsync(repositoryFileId, authorization, includeArchived, cancellationToken);
        var current = await _repository.FindVersionAsync(repositoryFileId, file.CurrentVersionId, cancellationToken);
        if (current is null)
        {
            throw new RepositoryFileNotFoundException();
        }

        return await _repository.GetVersionsAsync(repositoryFileId, cancellationToken);
    }

    public async Task<RepositoryFileSnapshot> UploadAsync(
        UploadFileCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var authorization = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        var visibilityDepartmentId = FileVisibilityAuthorization.ResolveDepartment(
            command.VisibilityScope,
            authorization);

        var upload = await _validator.ValidateAndBufferAsync(
            command.OriginalFileName,
            command.ContentType,
            command.DeclaredSizeBytes,
            command.Content,
            command.DisplayName,
            command.Description,
            cancellationToken);
        await EnsureCleanAsync(upload, cancellationToken);

        var now = _timeProvider.GetUtcNow();
        var repositoryFileId = Guid.NewGuid();
        var versionId = Guid.NewGuid();
        var storedObjectId = Guid.NewGuid();
        var blobKey = BuildBlobKey(repositoryFileId, versionId);
        var storedObject = new StoredFileObject(
            storedObjectId,
            _objectStore.ContainerName,
            blobKey,
            upload.ContentType,
            upload.SizeBytes,
            upload.Sha256Hash,
            FileScanStatus.Clean,
            now,
            now);
        var version = new RepositoryFileVersion(
            versionId,
            repositoryFileId,
            1,
            storedObjectId,
            upload.OriginalFileName,
            command.ActorEmployeeId,
            now);
        var repositoryFile = new RepositoryFile(
            repositoryFileId,
            upload.DisplayName,
            upload.Description,
            command.ActorEmployeeId,
            versionId,
            command.VisibilityScope,
            visibilityDepartmentId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "FileUploaded",
            repositoryFileId,
            null,
            new
            {
                repositoryFileId,
                versionId,
                upload.OriginalFileName,
                upload.ContentType,
                upload.SizeBytes,
                upload.Sha256Hash,
                visibilityScope = command.VisibilityScope.ToString(),
                visibilityDepartmentId,
            },
            command.CorrelationId,
            now);

        await PersistWithBlobCompensationAsync(
            blobKey,
            upload,
            persist: token => _repository.CreateAsync(repositoryFile, version, storedObject, audit, token),
            cancellationToken);

        return await RequireFileAsync(repositoryFileId, includeArchived: true, cancellationToken: cancellationToken);
    }

    public async Task<RepositoryFileSnapshot> RenameAsync(
        RenameFileCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var authorization = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        await EnsureManagerAccessAsync(
            command.RepositoryFileId,
            command.ActorEmployeeId,
            authorization.IsCeo,
            cancellationToken);
        var file = await RequireFileAsync(command.RepositoryFileId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureExpectedVersion(file, command.ExpectedRowVersion);
        if (file.ArchivedAt is not null)
        {
            throw new FileAccessDeniedException();
        }

        var metadata = _validator.ValidateMetadata(command.DisplayName, command.Description, file.DisplayName);

        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "FileRenamed",
            file.Id,
            new { file.DisplayName, file.Description },
            new { displayName = metadata.DisplayName, description = metadata.Description },
            command.CorrelationId,
            now);
        await _repository.RenameAsync(
            file.Id,
            command.ExpectedRowVersion,
            metadata.DisplayName,
            metadata.Description,
            now,
            audit,
            cancellationToken);
        return await RequireFileAsync(file.Id, includeArchived: true, cancellationToken: cancellationToken);
    }

    public async Task<RepositoryFileSnapshot> ReplaceAsync(
        ReplaceFileCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var authorization = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        await EnsureManagerAccessAsync(
            command.RepositoryFileId,
            command.ActorEmployeeId,
            authorization.IsCeo,
            cancellationToken);
        var file = await RequireFileAsync(command.RepositoryFileId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureExpectedVersion(file, command.ExpectedRowVersion);
        if (file.ArchivedAt is not null)
        {
            throw new FileAccessDeniedException();
        }

        var upload = await _validator.ValidateAndBufferAsync(
            command.OriginalFileName,
            command.ContentType,
            command.DeclaredSizeBytes,
            command.Content,
            file.DisplayName,
            file.Description,
            cancellationToken);
        await EnsureCleanAsync(upload, cancellationToken);

        var now = _timeProvider.GetUtcNow();
        var versionId = Guid.NewGuid();
        var storedObjectId = Guid.NewGuid();
        var blobKey = BuildBlobKey(file.Id, versionId);
        var storedObject = new StoredFileObject(
            storedObjectId,
            _objectStore.ContainerName,
            blobKey,
            upload.ContentType,
            upload.SizeBytes,
            upload.Sha256Hash,
            FileScanStatus.Clean,
            now,
            now);
        var version = new RepositoryFileVersion(
            versionId,
            file.Id,
            checked(file.CurrentVersion.VersionNumber + 1),
            storedObjectId,
            upload.OriginalFileName,
            command.ActorEmployeeId,
            now);
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "FileReplaced",
            file.Id,
            new
            {
                file.CurrentVersionId,
                file.CurrentVersion.VersionNumber,
                file.CurrentVersion.OriginalFileName,
                contentType = file.CurrentVersion.StoredFileObject.ContentType,
                sizeBytes = file.CurrentVersion.StoredFileObject.SizeBytes,
                sha256Hash = file.CurrentVersion.StoredFileObject.Sha256Hash,
            },
            new
            {
                versionId,
                version.VersionNumber,
                upload.OriginalFileName,
                upload.ContentType,
                upload.SizeBytes,
                upload.Sha256Hash,
            },
            command.CorrelationId,
            now);

        await PersistWithBlobCompensationAsync(
            blobKey,
            upload,
            persist: token => _repository.ReplaceAsync(
                file.Id,
                command.ExpectedRowVersion,
                version,
                storedObject,
                now,
                audit,
                token),
            cancellationToken);

        return await RequireFileAsync(file.Id, includeArchived: true, cancellationToken: cancellationToken);
    }

    public async Task<RepositoryFileSnapshot> ArchiveAsync(
        ArchiveFileCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var authorization = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        await EnsureManagerAccessAsync(
            command.RepositoryFileId,
            command.ActorEmployeeId,
            authorization.IsCeo,
            cancellationToken);
        var file = await RequireFileAsync(command.RepositoryFileId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureExpectedVersion(file, command.ExpectedRowVersion);
        if (file.ArchivedAt is not null)
        {
            return file;
        }

        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "FileArchived",
            file.Id,
            new { archivedAt = file.ArchivedAt, file.ArchivedByEmployeeId },
            new { archivedAt = now, archivedByEmployeeId = command.ActorEmployeeId },
            command.CorrelationId,
            now);
        await _repository.ArchiveAsync(
            file.Id,
            command.ExpectedRowVersion,
            command.ActorEmployeeId,
            now,
            audit,
            cancellationToken);
        return await RequireFileAsync(file.Id, includeArchived: true, cancellationToken: cancellationToken);
    }

    public async Task<RepositoryFileSnapshot> RestoreAsync(
        RestoreFileCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var authorization = await RequireActiveAsync(command.ActorEmployeeId, cancellationToken);
        await EnsureManagerAccessAsync(
            command.RepositoryFileId,
            command.ActorEmployeeId,
            authorization.IsCeo,
            cancellationToken);
        var file = await RequireFileAsync(command.RepositoryFileId, includeArchived: true, cancellationToken: cancellationToken);
        EnsureExpectedVersion(file, command.ExpectedRowVersion);
        if (file.ArchivedAt is null)
        {
            return file;
        }

        var now = _timeProvider.GetUtcNow();
        var audit = CreateAudit(
            command.ActorEmployeeId,
            "FileRestored",
            file.Id,
            new { file.ArchivedAt, file.ArchivedByEmployeeId },
            new { archivedAt = (DateTimeOffset?)null, archivedByEmployeeId = (Guid?)null },
            command.CorrelationId,
            now);
        await _repository.RestoreAsync(
            file.Id,
            command.ExpectedRowVersion,
            now,
            audit,
            cancellationToken);
        return await RequireFileAsync(file.Id, includeArchived: true, cancellationToken: cancellationToken);
    }

    public async Task<FileDownload> DownloadAsync(
        Guid actorEmployeeId,
        Guid repositoryFileId,
        Guid? versionId,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        var authorization = await RequireActiveAsync(actorEmployeeId, cancellationToken);
        var file = await RequireVisibleFileAsync(
            repositoryFileId,
            authorization,
            includeArchived: true,
            cancellationToken: cancellationToken);

        var requestedVersion = versionId is null
            ? file.CurrentVersion
            : await _repository.FindVersionAsync(repositoryFileId, versionId.Value, cancellationToken);
        if (requestedVersion is null)
        {
            throw new RepositoryFileNotFoundException();
        }

        if (file.ArchivedAt is not null)
        {
            await AppendAccessAuditAsync(file, requestedVersion, actorEmployeeId, FileAuditOutcome.Denied, correlationId, cancellationToken);
            throw new FileAccessDeniedException();
        }

        if (requestedVersion.StoredFileObject.ScanStatus != FileScanStatus.Clean)
        {
            await AppendAccessAuditAsync(file, requestedVersion, actorEmployeeId, FileAuditOutcome.NotClean, correlationId, cancellationToken);
            throw new FileNotCleanException();
        }

        var storageObject = requestedVersion.StoredFileObject;
        if (!await _objectStore.ExistsAsync(storageObject.BlobContainer, storageObject.BlobKey, cancellationToken))
        {
            await AppendAccessAuditAsync(file, requestedVersion, actorEmployeeId, FileAuditOutcome.NotFound, correlationId, cancellationToken);
            throw new RepositoryFileNotFoundException();
        }

        Stream content;
        try
        {
            content = await _objectStore.OpenReadAsync(storageObject.BlobContainer, storageObject.BlobKey, cancellationToken);
        }
        catch (RepositoryFileNotFoundException)
        {
            await AppendAccessAuditAsync(file, requestedVersion, actorEmployeeId, FileAuditOutcome.NotFound, correlationId, cancellationToken);
            throw;
        }

        try
        {
            await AppendAccessAuditAsync(file, requestedVersion, actorEmployeeId, FileAuditOutcome.Succeeded, correlationId, cancellationToken);
        }
        catch
        {
            await content.DisposeAsync();
            throw;
        }
        return new FileDownload(
            content,
            requestedVersion.StoredFileObject.ContentType,
            requestedVersion.OriginalFileName,
            requestedVersion.StoredFileObject.SizeBytes);
    }

    private async Task AppendAccessAuditAsync(
        RepositoryFileSnapshot file,
        RepositoryFileVersionSnapshot version,
        Guid actorEmployeeId,
        FileAuditOutcome outcome,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        await _repository.AppendDownloadAuditAsync(
            new RepositoryFileAccessAuditEvent(
                Guid.NewGuid(),
                file.Id,
                version.Id,
                actorEmployeeId,
                outcome,
                correlationId,
                _timeProvider.GetUtcNow()),
            cancellationToken);
    }

    private async Task EnsureCleanAsync(FileUploadData upload, CancellationToken cancellationToken)
    {
        var verdict = await _scanner.ScanAsync(
            new FileScanRequest(
                upload.OriginalFileName,
                upload.ContentType,
                upload.SizeBytes,
                upload.Sha256Hash,
                upload.ContentMemory),
            cancellationToken);
        if (verdict != FileScanVerdict.Clean)
        {
            throw new FileNotCleanException();
        }
    }

    private async Task PersistWithBlobCompensationAsync(
        string blobKey,
        FileUploadData upload,
        Func<CancellationToken, Task> persist,
        CancellationToken cancellationToken)
    {
        var uploaded = false;
        try
        {
            await using var content = new MemoryStream(
                upload.Content,
                0,
                checked((int)upload.SizeBytes),
                writable: false,
                publiclyVisible: false);
            await _objectStore.UploadAsync(
                _objectStore.ContainerName,
                blobKey,
                content,
                upload.ContentType,
                upload.SizeBytes,
                upload.Sha256Hash,
                cancellationToken);
            uploaded = true;
            await persist(cancellationToken);
        }
        catch (Exception operationFailure)
        {
            if (!uploaded)
            {
                throw;
            }

            try
            {
                await _objectStore.DeleteIfExistsAsync(_objectStore.ContainerName, blobKey, CancellationToken.None);
            }
            catch (Exception compensationFailure)
            {
                throw new FileStorageConsistencyException(operationFailure, compensationFailure);
            }

            throw;
        }
    }

    private async Task<RepositoryFileSnapshot> RequireFileAsync(
        Guid repositoryFileId,
        bool includeArchived,
        CancellationToken cancellationToken) =>
        await _repository.FindAsync(repositoryFileId, includeArchived, cancellationToken)
        ?? throw new RepositoryFileNotFoundException();

    private async Task<RepositoryFileSnapshot> RequireVisibleFileAsync(
        Guid repositoryFileId,
        EmployeeAuthorizationSnapshot authorization,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        var file = await _repository.FindVisibleAsync(
            repositoryFileId,
            authorization,
            includeArchived,
            cancellationToken);
        if (file is null || !FileVisibilityAuthorization.CanView(file, authorization))
        {
            throw new RepositoryFileNotFoundException();
        }

        return file;
    }

    private async Task<EmployeeAuthorizationSnapshot> RequireActiveAsync(
        Guid actorEmployeeId,
        CancellationToken cancellationToken)
    {
        var authorization = await _employeeAuthorization.GetAsync(actorEmployeeId, cancellationToken);
        if (authorization is not { IsActive: true })
        {
            throw new FileAccessDeniedException();
        }

        return authorization;
    }

    private void EnsureArchivedReadAllowed(EmployeeAuthorizationSnapshot authorization, bool includeArchived)
    {
        if (includeArchived && !_archivedFileAccessPolicy.CanViewArchived(authorization))
        {
            throw new FileAccessDeniedException();
        }
    }

    private async Task EnsureManagerAccessAsync(
        Guid repositoryFileId,
        Guid actorEmployeeId,
        bool isCeo,
        CancellationToken cancellationToken)
    {
        if (await _repository.CanManageAsync(repositoryFileId, actorEmployeeId, isCeo, cancellationToken))
        {
            return;
        }

        throw new FileAccessDeniedException();
    }

    private static void EnsureExpectedVersion(RepositoryFileSnapshot file, long expectedRowVersion)
    {
        if (expectedRowVersion != file.RowVersion)
        {
            throw new FileConcurrencyException();
        }
    }

    private static string BuildBlobKey(Guid repositoryFileId, Guid versionId) =>
        $"repository/{repositoryFileId:D}/{versionId:D}";

    private static AuditEvent CreateAudit(
        Guid actorEmployeeId,
        string operation,
        Guid targetId,
        object? before,
        object? after,
        Guid correlationId,
        DateTimeOffset occurredAt) =>
        new(
            Guid.NewGuid(),
            actorEmployeeId,
            operation,
            "repository_file",
            targetId,
            before is null ? null : JsonSerializer.Serialize(before),
            after is null ? null : JsonSerializer.Serialize(after),
            correlationId,
            occurredAt);
}
