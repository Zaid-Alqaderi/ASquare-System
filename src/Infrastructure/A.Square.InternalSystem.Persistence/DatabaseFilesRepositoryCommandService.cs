using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Projects.Application;
using A.Square.InternalSystem.SharedAudit.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseFilesRepositoryCommandService(
    InternalSystemDbContext database,
    ISharedAuditEventWriter auditWriter,
    IFileObjectStore objectStore,
    IFileScanner scanner,
    IStoredFileObjectService storedFileObjects,
    TimeProvider timeProvider) : IFilesRepositoryCommandService
{
    public async Task<FilesRepositoryPreAuthResult> EvaluateMutationAccessAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        FilesRepositoryMutationKind kind,
        CancellationToken cancellationToken = default)
    {
        _ = kind;
        var file = await database.RepositoryFiles
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == repositoryFileId, cancellationToken);
        var canViewProject = await ResolveProjectVisibilityAsync(caller, cancellationToken);
        if (file is null || !FilesRepositoryAuthorization.IsVisibleForMutationPreCheck(caller, file, canViewProject))
        {
            return new FilesRepositoryPreAuthResult.NotFound();
        }

        if (!FilesRepositoryAuthorization.CanManage(caller, file.OwnerEmployeeId))
        {
            if (file.IsArchived)
            {
                return new FilesRepositoryPreAuthResult.NotFound();
            }

            await AppendManageDeniedAsync(caller.EmployeeId, repositoryFileId, cancellationToken);
            return new FilesRepositoryPreAuthResult.Denied();
        }

        return new FilesRepositoryPreAuthResult.Authorized();
    }

    public async Task<FilesRepositoryUploadResult> UploadAsync(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryFileUploadDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        _ = correlationId;
        if (!FilesRepositoryAuthorization.CanViewCompanyWide(caller))
        {
            return new FilesRepositoryUploadResult.ValidationFailed("Caller is not authorized to upload.");
        }

        if (document.ProjectId is Guid projectId)
        {
            var projectExists = await database.Projects.AsNoTracking()
                .AnyAsync(project => project.Id == projectId, cancellationToken);
            if (!projectExists)
            {
                return new FilesRepositoryUploadResult.NotFound();
            }

            if (!ProjectsAuthorization.CanViewAll(caller))
            {
                var isMember = await database.ProjectMembers.AsNoTracking()
                    .AnyAsync(
                        member => member.ProjectId == projectId && member.EmployeeId == caller.EmployeeId,
                        cancellationToken);
                if (!isMember)
                {
                    return new FilesRepositoryUploadResult.Denied();
                }
            }
        }

        if (document.VisibilityChannel == RepositoryFileVisibilityChannel.Department)
        {
            if (document.VisibilityDepartmentId is not Guid departmentId || departmentId == Guid.Empty)
            {
                return new FilesRepositoryUploadResult.ValidationFailed("departmentId is required for the Department channel.");
            }

            var departmentExists = await database.Departments.AsNoTracking()
                .AnyAsync(department => department.Id == departmentId, cancellationToken);
            if (!departmentExists)
            {
                return new FilesRepositoryUploadResult.NotFound();
            }
        }

        if (!FilesRepositoryAuthorization.CanAccessChannel(caller, document.VisibilityChannel, document.VisibilityDepartmentId))
        {
            return new FilesRepositoryUploadResult.Denied();
        }

        var (validated, error, tooLarge) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            document.OriginalFileName,
            document.ContentType,
            document.DeclaredSizeBytes,
            document.Content,
            document.DisplayName,
            document.Description,
            cancellationToken);
        if (tooLarge)
        {
            return new FilesRepositoryUploadResult.TooLarge();
        }

        if (validated is null)
        {
            return new FilesRepositoryUploadResult.ValidationFailed(error ?? "Upload validation failed.");
        }

        try
        {
            if (!await ScanCleanAsync(validated, cancellationToken))
            {
                return new FilesRepositoryUploadResult.RejectedContent("Uploaded content did not pass malware scanning.");
            }

            var now = timeProvider.GetUtcNow();
            var repositoryFileId = Guid.NewGuid();
            var versionId = Guid.NewGuid();
            var storedObjectId = Guid.NewGuid();
            var blobKey = BuildBlobKey(repositoryFileId, versionId);

            await UploadBlobAsync(validated, blobKey, cancellationToken);
            try
            {
                await PersistNewFileAsync(
                    caller.EmployeeId,
                    validated,
                    repositoryFileId,
                    versionId,
                    storedObjectId,
                    blobKey,
                    document.ProjectId,
                    document.VisibilityChannel,
                    document.VisibilityDepartmentId,
                    now,
                    cancellationToken);
            }
            catch (Exception exception)
            {
                await CompensateBlobDeleteAsync(blobKey, exception, cancellationToken);
                throw;
            }

            var detail = await FilesRepositoryMapping.LoadDetailAsync(database, repositoryFileId, cancellationToken);
            return detail is null
                ? new FilesRepositoryUploadResult.Unavailable()
                : new FilesRepositoryUploadResult.Success(detail);
        }
        catch (FileStorageUnavailableException)
        {
            return new FilesRepositoryUploadResult.Unavailable();
        }
        catch (FileStorageConsistencyException)
        {
            return new FilesRepositoryUploadResult.Unavailable();
        }
        finally
        {
            FilesRepositoryContentValidator.TryDeleteTemporaryUpload(validated?.TemporaryFilePath);
        }
    }

    public async Task<FilesRepositoryMutationResult> UpdateMetadataAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        RepositoryFileMetadataUpdateDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        _ = correlationId;
        var file = await LoadTrackedAsync(repositoryFileId, cancellationToken);
        var canViewProject = await ResolveProjectVisibilityAsync(caller, cancellationToken);
        if (file is null || !FilesRepositoryAuthorization.IsVisibleForMutationPreCheck(caller, file, canViewProject))
        {
            return new FilesRepositoryMutationResult.NotFound();
        }

        if (!FilesRepositoryAuthorization.CanManage(caller, file.OwnerEmployeeId))
        {
            await AppendManageDeniedAsync(caller.EmployeeId, repositoryFileId, cancellationToken);
            return new FilesRepositoryMutationResult.Denied();
        }

        if (file.RowVersion != document.RowVersion)
        {
            return new FilesRepositoryMutationResult.ConcurrencyConflict();
        }

        if (file.IsArchived)
        {
            return new FilesRepositoryMutationResult.InvalidLifecycle(
                "An archived repository file must be restored before metadata can be updated.");
        }

        if (!document.HasDisplayName && !document.HasDescription)
        {
            var unchangedEarly = await FilesRepositoryMapping.LoadDetailAsync(database, repositoryFileId, cancellationToken);
            return unchangedEarly is null
                ? new FilesRepositoryMutationResult.Unavailable()
                : new FilesRepositoryMutationResult.Success(unchangedEarly);
        }

        var nextDisplayName = file.DisplayName;
        var nextDescription = file.Description;
        var changedFields = new List<string>();

        if (document.HasDisplayName)
        {
            if (!FilesRepositoryContentValidator.TryNormalizeMetadataUpdate(
                    document.DisplayName,
                    description: null,
                    out var displayName,
                    out _,
                    out var displayError) ||
                displayName is null)
            {
                return new FilesRepositoryMutationResult.ValidationFailed(displayError ?? "Display name is invalid.");
            }

            if (!string.Equals(displayName, file.DisplayName, StringComparison.Ordinal))
            {
                changedFields.Add("display_name");
                nextDisplayName = displayName;
            }
        }

        if (document.HasDescription)
        {
            if (!FilesRepositoryContentValidator.TryNormalizeMetadataUpdate(
                    displayName: null,
                    document.Description,
                    out _,
                    out var description,
                    out var descriptionError))
            {
                return new FilesRepositoryMutationResult.ValidationFailed(descriptionError ?? "Description is invalid.");
            }

            if (!string.Equals(description, file.Description, StringComparison.Ordinal))
            {
                changedFields.Add("description");
                nextDescription = description;
            }
        }

        var currentProjection = await FilesRepositoryMapping.LoadVersionProjectionAsync(database, file.CurrentVersionId, cancellationToken);
        if (currentProjection is null)
        {
            return new FilesRepositoryMutationResult.Unavailable();
        }

        if (changedFields.Count == 0)
        {
            var unchanged = await FilesRepositoryMapping.LoadDetailAsync(database, repositoryFileId, cancellationToken);
            return unchanged is null
                ? new FilesRepositoryMutationResult.Unavailable()
                : new FilesRepositoryMutationResult.Success(unchanged);
        }

        var now = timeProvider.GetUtcNow();
        var before = FilesRepositoryAuditSnapshots.BuildSafeFileSnapshot(file, currentProjection.Version, currentProjection.StoredObject);
        file.Rename(nextDisplayName, nextDescription, now);
        var after = FilesRepositoryAuditSnapshots.BuildSafeFileSnapshot(
            file,
            currentProjection.Version,
            currentProjection.StoredObject,
            changedFields);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    FilesRepositoryAuditCodes.ModuleCode,
                    FilesRepositoryAuditCodes.FileMetadataUpdated,
                    FilesRepositoryAuditCodes.ResourceType,
                    repositoryFileId,
                    SharedAuditOutcomes.Succeeded,
                    before,
                    after,
                    FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            ClearFailedTrackedChanges();
            return new FilesRepositoryMutationResult.ConcurrencyConflict();
        }
        finally
        {
            before.Dispose();
            after.Dispose();
        }

        var detail = await FilesRepositoryMapping.LoadDetailAsync(database, repositoryFileId, cancellationToken);
        return detail is null
            ? new FilesRepositoryMutationResult.Unavailable()
            : new FilesRepositoryMutationResult.Success(detail);
    }

    public Task<FilesRepositoryMutationResult> ReplaceAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        RepositoryFileReplaceDocument document,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        ReplaceInternalAsync(caller, repositoryFileId, document, correlationId, cancellationToken);

    public Task<FilesRepositoryMutationResult> ArchiveAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            caller,
            repositoryFileId,
            rowVersion,
            FilesRepositoryAuditCodes.FileArchived,
            (file, actor, now) => file.TryArchive(actor, now),
            cancellationToken);

    public Task<FilesRepositoryMutationResult> RestoreAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        Guid rowVersion,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        MutateLifecycleAsync(
            caller,
            repositoryFileId,
            rowVersion,
            FilesRepositoryAuditCodes.FileRestored,
            (file, _, now) => file.TryRestore(now),
            cancellationToken);

    private async Task<FilesRepositoryMutationResult> ReplaceInternalAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        RepositoryFileReplaceDocument document,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        _ = correlationId;
        ValidatedUploadContent? validated = null;
        var file = await LoadTrackedAsync(repositoryFileId, cancellationToken);
        var canViewProject = await ResolveProjectVisibilityAsync(caller, cancellationToken);
        if (file is null || !FilesRepositoryAuthorization.IsVisibleForMutationPreCheck(caller, file, canViewProject))
        {
            return new FilesRepositoryMutationResult.NotFound();
        }

        if (!FilesRepositoryAuthorization.CanManage(caller, file.OwnerEmployeeId))
        {
            await AppendManageDeniedAsync(caller.EmployeeId, repositoryFileId, cancellationToken);
            return new FilesRepositoryMutationResult.Denied();
        }

        if (file.RowVersion != document.RowVersion)
        {
            return new FilesRepositoryMutationResult.ConcurrencyConflict();
        }

        if (file.IsArchived)
        {
            return new FilesRepositoryMutationResult.InvalidLifecycle(
                "An archived repository file must be restored before content can be replaced.");
        }

        var (validatedResult, error, tooLarge) = await FilesRepositoryContentValidator.ValidateUploadAsync(
            document.OriginalFileName,
            document.ContentType,
            document.DeclaredSizeBytes,
            document.Content,
            displayName: null,
            description: null,
            cancellationToken);
        validated = validatedResult;
        if (tooLarge)
        {
            return new FilesRepositoryMutationResult.TooLarge();
        }

        if (validated is null)
        {
            return new FilesRepositoryMutationResult.ValidationFailed(error ?? "Upload validation failed.");
        }

        try
        {
            if (!await ScanCleanAsync(validated, cancellationToken))
            {
                return new FilesRepositoryMutationResult.NotClean();
            }

            var currentProjection = await FilesRepositoryMapping.LoadVersionProjectionAsync(database, file.CurrentVersionId, cancellationToken);
            if (currentProjection is null)
            {
                return new FilesRepositoryMutationResult.Unavailable();
            }

            var now = timeProvider.GetUtcNow();
            var versionId = Guid.NewGuid();
            var storedObjectId = Guid.NewGuid();
            var blobKey = BuildBlobKey(file.Id, versionId);
            await UploadBlobAsync(validated, blobKey, cancellationToken);
            try
            {
                var storedObject = new StoredFileObject(
                    storedObjectId,
                    objectStore.ContainerName,
                    blobKey,
                    validated.ContentType,
                    validated.SizeBytes,
                    validated.Sha256Hash,
                    FileScanStatuses.Clean,
                    now,
                    now);
                var version = new RepositoryFileVersion(
                    versionId,
                    file.Id,
                    checked(currentProjection.Version.VersionNumber + 1),
                    storedObjectId,
                    validated.OriginalFileName,
                    caller.EmployeeId,
                    now);

                await storedFileObjects.RegisterAsync(
                    new RegisterStoredFileObjectRequest(
                        storedObjectId,
                        objectStore.ContainerName,
                        blobKey,
                        validated.ContentType,
                        validated.SizeBytes,
                        validated.Sha256Hash,
                        FileScanStatuses.Clean,
                        now,
                        now),
                    cancellationToken);
                database.RepositoryFileVersions.Add(version);
                file.ReplaceCurrentVersion(versionId, now);

                var after = FilesRepositoryAuditSnapshots.BuildSafeVersionSnapshot(file, version, storedObject);
                try
                {
                    await auditWriter.AppendAsync(
                        new SharedAuditEventAppendRequest(
                            Guid.NewGuid(),
                            caller.EmployeeId,
                            FilesRepositoryAuditCodes.ModuleCode,
                            FilesRepositoryAuditCodes.FileReplaced,
                            FilesRepositoryAuditCodes.ResourceType,
                            file.Id,
                            SharedAuditOutcomes.Succeeded,
                            BeforeSnapshot: null,
                            after,
                            FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                            now),
                        cancellationToken);
                    await database.SaveChangesAsync(cancellationToken);
                }
                finally
                {
                    after.Dispose();
                }
            }
            catch (Exception exception)
            {
                await CompensateBlobDeleteAsync(blobKey, exception, cancellationToken);
                ClearFailedTrackedChanges();
                if (exception is DbUpdateConcurrencyException ||
                    (exception is DbUpdateException dbUpdate && IsVersionUniquenessViolation(dbUpdate)))
                {
                    return new FilesRepositoryMutationResult.ConcurrencyConflict();
                }

                throw;
            }

            var detail = await FilesRepositoryMapping.LoadDetailAsync(database, repositoryFileId, cancellationToken);
            return detail is null
                ? new FilesRepositoryMutationResult.Unavailable()
                : new FilesRepositoryMutationResult.Success(detail);
        }
        catch (FileStorageUnavailableException)
        {
            return new FilesRepositoryMutationResult.Unavailable();
        }
        catch (FileStorageConsistencyException)
        {
            return new FilesRepositoryMutationResult.Unavailable();
        }
        finally
        {
            FilesRepositoryContentValidator.TryDeleteTemporaryUpload(validated?.TemporaryFilePath);
        }
    }

    private async Task<FilesRepositoryMutationResult> MutateLifecycleAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        Guid expectedRowVersion,
        string actionCode,
        Func<RepositoryFile, Guid, DateTimeOffset, bool> mutate,
        CancellationToken cancellationToken)
    {
        var file = await LoadTrackedAsync(repositoryFileId, cancellationToken);
        var canViewProject = await ResolveProjectVisibilityAsync(caller, cancellationToken);
        if (file is null || !FilesRepositoryAuthorization.IsVisibleForMutationPreCheck(caller, file, canViewProject))
        {
            return new FilesRepositoryMutationResult.NotFound();
        }

        if (!FilesRepositoryAuthorization.CanManage(caller, file.OwnerEmployeeId))
        {
            if (file.IsArchived)
            {
                return new FilesRepositoryMutationResult.NotFound();
            }

            await AppendManageDeniedAsync(caller.EmployeeId, repositoryFileId, cancellationToken);
            return new FilesRepositoryMutationResult.Denied();
        }

        if (file.RowVersion != expectedRowVersion)
        {
            return new FilesRepositoryMutationResult.ConcurrencyConflict();
        }

        var currentProjection = await FilesRepositoryMapping.LoadVersionProjectionAsync(database, file.CurrentVersionId, cancellationToken);
        if (currentProjection is null)
        {
            return new FilesRepositoryMutationResult.Unavailable();
        }

        var now = timeProvider.GetUtcNow();
        var before = FilesRepositoryAuditSnapshots.BuildSafeFileSnapshot(file, currentProjection.Version, currentProjection.StoredObject);
        var changed = mutate(file, caller.EmployeeId, now);
        if (!changed)
        {
            before.Dispose();
            var unchanged = await FilesRepositoryMapping.LoadDetailAsync(database, repositoryFileId, cancellationToken);
            return unchanged is null
                ? new FilesRepositoryMutationResult.Unavailable()
                : new FilesRepositoryMutationResult.NoOp(unchanged);
        }

        var after = FilesRepositoryAuditSnapshots.BuildSafeFileSnapshot(file, currentProjection.Version, currentProjection.StoredObject);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    caller.EmployeeId,
                    FilesRepositoryAuditCodes.ModuleCode,
                    actionCode,
                    FilesRepositoryAuditCodes.ResourceType,
                    repositoryFileId,
                    SharedAuditOutcomes.Succeeded,
                    before,
                    after,
                    FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            ClearFailedTrackedChanges();
            return new FilesRepositoryMutationResult.ConcurrencyConflict();
        }
        finally
        {
            before.Dispose();
            after.Dispose();
        }

        var detail = await FilesRepositoryMapping.LoadDetailAsync(database, repositoryFileId, cancellationToken);
        return detail is null
            ? new FilesRepositoryMutationResult.Unavailable()
            : new FilesRepositoryMutationResult.Success(detail);
    }

    private async Task PersistNewFileAsync(
        Guid ownerEmployeeId,
        ValidatedUploadContent validated,
        Guid repositoryFileId,
        Guid versionId,
        Guid storedObjectId,
        string blobKey,
        Guid? projectId,
        RepositoryFileVisibilityChannel visibilityChannel,
        Guid? visibilityDepartmentId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var storedObject = new StoredFileObject(
            storedObjectId,
            objectStore.ContainerName,
            blobKey,
            validated.ContentType,
            validated.SizeBytes,
            validated.Sha256Hash,
            FileScanStatuses.Clean,
            now,
            now);
        var version = new RepositoryFileVersion(
            versionId,
            repositoryFileId,
            1,
            storedObjectId,
            validated.OriginalFileName,
            ownerEmployeeId,
            now);
        var file = new RepositoryFile(
            repositoryFileId,
            validated.DisplayName,
            validated.Description,
            ownerEmployeeId,
            versionId,
            now,
            Guid.NewGuid(),
            visibilityChannel,
            visibilityDepartmentId)
        {
            ProjectId = projectId,
        };

        await storedFileObjects.RegisterAsync(
            new RegisterStoredFileObjectRequest(
                storedObjectId,
                objectStore.ContainerName,
                blobKey,
                validated.ContentType,
                validated.SizeBytes,
                validated.Sha256Hash,
                FileScanStatuses.Clean,
                now,
                now),
            cancellationToken);
        database.RepositoryFileVersions.Add(version);
        database.RepositoryFiles.Add(file);

        var after = FilesRepositoryAuditSnapshots.BuildSafeFileSnapshot(file, version, storedObject);
        try
        {
            await auditWriter.AppendAsync(
                new SharedAuditEventAppendRequest(
                    Guid.NewGuid(),
                    ownerEmployeeId,
                    FilesRepositoryAuditCodes.ModuleCode,
                    FilesRepositoryAuditCodes.FileUploaded,
                    FilesRepositoryAuditCodes.ResourceType,
                    repositoryFileId,
                    SharedAuditOutcomes.Succeeded,
                    BeforeSnapshot: null,
                    after,
                    FilesRepositoryAuditCodes.SnapshotSchemaVersion,
                    now),
                cancellationToken);
            await database.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            after.Dispose();
        }
    }

    private async Task UploadBlobAsync(ValidatedUploadContent validated, string blobKey, CancellationToken cancellationToken)
    {
        await using var uploadStream = File.OpenRead(validated.TemporaryFilePath);
        await objectStore.UploadAsync(
            objectStore.ContainerName,
            blobKey,
            uploadStream,
            validated.ContentType,
            validated.SizeBytes,
            validated.Sha256Hash,
            cancellationToken);
    }

    private async Task CompensateBlobDeleteAsync(string blobKey, Exception operationFailure, CancellationToken cancellationToken)
    {
        try
        {
            await objectStore.DeleteIfExistsAsync(objectStore.ContainerName, blobKey, cancellationToken);
        }
        catch (Exception compensationFailure)
        {
            throw new FileStorageConsistencyException(operationFailure, compensationFailure);
        }
    }

    private async Task<bool> ScanCleanAsync(ValidatedUploadContent validated, CancellationToken cancellationToken)
    {
        var scan = await scanner.ScanAsync(
            new FileScanRequest(
                validated.OriginalFileName,
                validated.ContentType,
                validated.SizeBytes,
                validated.Sha256Hash,
                validated.TemporaryFilePath),
            cancellationToken);

        // A scanner that could not give a verdict is an outage (503), not a rejected file (422).
        if (scan is FileScanVerdict.Failed)
        {
            throw new FileStorageUnavailableException("The malware scanner did not return a verdict.");
        }

        return scan is FileScanVerdict.Clean;
    }

    private async Task AppendManageDeniedAsync(
        Guid actorEmployeeId,
        Guid repositoryFileId,
        CancellationToken cancellationToken)
    {
        await auditWriter.AppendAsync(
            new SharedAuditEventAppendRequest(
                Guid.NewGuid(),
                actorEmployeeId,
                FilesRepositoryAuditCodes.ModuleCode,
                FilesRepositoryAuditCodes.FileManageDenied,
                FilesRepositoryAuditCodes.ResourceType,
                repositoryFileId,
                SharedAuditOutcomes.Denied,
                BeforeSnapshot: null,
                AfterSnapshot: null,
                SnapshotSchemaVersion: null,
                timeProvider.GetUtcNow()),
            cancellationToken);
        await database.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// null predicate = caller can see every project's files (CEO / Projects.ViewAll / ManageAll).
    /// Otherwise returns a predicate over project ids the caller is an active member of.
    /// </summary>
    private async Task<Func<Guid, bool>?> ResolveProjectVisibilityAsync(
        CurrentEmployeeAuthorizationContext caller,
        CancellationToken cancellationToken)
    {
        if (ProjectsAuthorization.CanViewAll(caller))
        {
            return null;
        }

        var memberProjectIds = await database.ProjectMembers.AsNoTracking()
            .Where(member => member.EmployeeId == caller.EmployeeId)
            .Select(member => member.ProjectId)
            .ToListAsync(cancellationToken);
        var set = memberProjectIds.ToHashSet();
        return set.Contains;
    }

    private async Task<RepositoryFile?> LoadTrackedAsync(Guid repositoryFileId, CancellationToken cancellationToken) =>
        await database.RepositoryFiles.SingleOrDefaultAsync(file => file.Id == repositoryFileId, cancellationToken);

    private void ClearFailedTrackedChanges() => database.ChangeTracker.Clear();

    private static bool IsVersionUniquenessViolation(DbUpdateException exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres &&
                postgres.SqlState == PostgresErrorCodes.UniqueViolation &&
                (string.Equals(postgres.ConstraintName, "ux_repository_file_versions_number", StringComparison.Ordinal) ||
                 string.Equals(postgres.ConstraintName, "ux_repository_file_versions_stored_object", StringComparison.Ordinal) ||
                 string.Equals(postgres.ConstraintName, "ak_repository_file_versions_file_id", StringComparison.Ordinal)))
            {
                return true;
            }
        }

        return false;
    }

    private static string BuildBlobKey(Guid repositoryFileId, Guid versionId) =>
        $"repository/{repositoryFileId:D}/{versionId:D}";
}
