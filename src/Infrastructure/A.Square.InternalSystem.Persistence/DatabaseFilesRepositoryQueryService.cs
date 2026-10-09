using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Application;
using A.Square.InternalSystem.FileStorage.Domain;
using A.Square.InternalSystem.Projects.Application;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

public sealed class DatabaseFilesRepositoryQueryService(
    InternalSystemDbContext database,
    IFileObjectStore objectStore) : IFilesRepositoryQueryService
{
    public async Task<RepositoryFileListResult> ListAsync(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryFileListQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!FilesRepositoryAuthorization.CanViewCompanyWide(caller))
        {
            return new RepositoryFileListResult([], query.Page, query.PageSize, 0);
        }

        var canViewProject = await ResolveProjectVisibilityAsync(caller, cancellationToken);

        if (query.ProjectId is Guid scopedProjectId)
        {
            if (canViewProject is not null && !canViewProject(scopedProjectId))
            {
                return new RepositoryFileListResult([], query.Page, query.PageSize, 0);
            }
        }

        var filesQuery = database.RepositoryFiles.AsNoTracking().AsQueryable();
        if (query.ProjectId is Guid projectId)
        {
            filesQuery = filesQuery.Where(file => file.ProjectId == projectId);
        }

        var files = await filesQuery
            .OrderByDescending(file => file.UpdatedAt)
            .ThenBy(file => file.Id)
            .ToListAsync(cancellationToken);

        var visible = files
            .Where(file =>
                FilesRepositoryAuthorization.CanViewProjectLinkedFile(file, canViewProject) &&
                FilesRepositoryAuthorization.CanAccessChannel(caller, file) &&
                FilesRepositoryAuthorization.MatchesListArchiveRule(caller, file, query.IncludeArchived))
            .ToArray();

        var totalCount = visible.Length;
        var pageItems = visible
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToArray();

        var items = new List<RepositoryFileDetailDto>(pageItems.Length);
        foreach (var file in pageItems)
        {
            var current = await FilesRepositoryMapping.LoadVersionProjectionAsync(database, file.CurrentVersionId, cancellationToken);
            if (current is not null)
            {
                items.Add(FilesRepositoryMapping.Map(file, current));
            }
        }

        return new RepositoryFileListResult(items, query.Page, query.PageSize, totalCount);
    }

    public async Task<FilesRepositoryGetResult> GetByIdAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        CancellationToken cancellationToken = default)
    {
        var file = await database.RepositoryFiles
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == repositoryFileId, cancellationToken);
        var canViewProject = await ResolveProjectVisibilityAsync(caller, cancellationToken);
        if (file is null ||
            !FilesRepositoryAuthorization.CanViewFileMetadata(caller, file, includeArchivedContext: true, canViewProject))
        {
            return new FilesRepositoryGetResult.NotFound();
        }

        var detail = await FilesRepositoryMapping.LoadDetailAsync(database, repositoryFileId, cancellationToken);
        return detail is null
            ? new FilesRepositoryGetResult.NotFound()
            : new FilesRepositoryGetResult.Success(detail);
    }

    public async Task<FilesRepositoryVersionsResult> GetVersionsAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        CancellationToken cancellationToken = default)
    {
        var file = await database.RepositoryFiles
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == repositoryFileId, cancellationToken);
        var canViewProject = await ResolveProjectVisibilityAsync(caller, cancellationToken);
        if (file is null ||
            !FilesRepositoryAuthorization.CanViewFileMetadata(caller, file, includeArchivedContext: true, canViewProject))
        {
            return new FilesRepositoryVersionsResult.NotFound();
        }

        var versions = await FilesRepositoryMapping.LoadVersionsAsync(database, repositoryFileId, cancellationToken);
        return new FilesRepositoryVersionsResult.Success(versions);
    }

    public async Task<FilesRepositoryDownloadResult> DownloadAsync(
        CurrentEmployeeAuthorizationContext caller,
        Guid repositoryFileId,
        Guid? versionId,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        var file = await database.RepositoryFiles
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == repositoryFileId, cancellationToken);
        if (file is null)
        {
            return new FilesRepositoryDownloadResult.NotFound();
        }

        var canViewProject = await ResolveProjectVisibilityAsync(caller, cancellationToken);
        if (!FilesRepositoryAuthorization.CanViewFileMetadata(caller, file, includeArchivedContext: true, canViewProject))
        {
            return new FilesRepositoryDownloadResult.NotFound();
        }

        var targetVersionId = versionId ?? file.CurrentVersionId;
        var versionProjection = await (
            from version in database.RepositoryFileVersions.AsNoTracking()
            join stored in database.StoredFileObjects.AsNoTracking()
                on version.StoredFileObjectId equals stored.Id
            where version.RepositoryFileId == repositoryFileId && version.Id == targetVersionId
            select new FilesRepositoryMapping.VersionProjection(version, stored)).SingleOrDefaultAsync(cancellationToken);

        if (versionProjection is null)
        {
            return new FilesRepositoryDownloadResult.NotFound();
        }

        if (!string.Equals(versionProjection.StoredObject.ScanStatus, FileScanStatuses.Clean, StringComparison.Ordinal))
        {
            await AppendAccessAuditAsync(
                file.Id,
                versionProjection.Version.Id,
                caller.EmployeeId,
                FileAccessAuditOutcomes.NotClean,
                correlationId,
                cancellationToken);
            return new FilesRepositoryDownloadResult.NotClean();
        }

        try
        {
            if (!await objectStore.ExistsAsync(
                    versionProjection.StoredObject.BlobContainer,
                    versionProjection.StoredObject.BlobKey,
                    cancellationToken))
            {
                await AppendAccessAuditAsync(
                    file.Id,
                    versionProjection.Version.Id,
                    caller.EmployeeId,
                    FileAccessAuditOutcomes.NotFound,
                    correlationId,
                    cancellationToken);
                return new FilesRepositoryDownloadResult.Unavailable();
            }

            var stream = await objectStore.OpenReadAsync(
                versionProjection.StoredObject.BlobContainer,
                versionProjection.StoredObject.BlobKey,
                cancellationToken);

            try
            {
                await AppendAccessAuditAsync(
                    file.Id,
                    versionProjection.Version.Id,
                    caller.EmployeeId,
                    FileAccessAuditOutcomes.Succeeded,
                    correlationId,
                    cancellationToken);
            }
            catch
            {
                await stream.DisposeAsync();
                throw;
            }

            return new FilesRepositoryDownloadResult.Success(
                new RepositoryFileDownloadResult(
                    stream,
                    versionProjection.StoredObject.ContentType,
                    versionProjection.StoredObject.SizeBytes,
                    versionProjection.Version.OriginalFileName));
        }
        catch (FileStorageUnavailableException)
        {
            return new FilesRepositoryDownloadResult.Unavailable();
        }
        catch (FileStorageNotFoundException)
        {
            await AppendAccessAuditAsync(
                file.Id,
                versionProjection.Version.Id,
                caller.EmployeeId,
                FileAccessAuditOutcomes.NotFound,
                correlationId,
                cancellationToken);
            return new FilesRepositoryDownloadResult.Unavailable();
        }
    }

    private async Task AppendAccessAuditAsync(
        Guid repositoryFileId,
        Guid versionId,
        Guid actorEmployeeId,
        string outcome,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        database.RepositoryFileAccessAuditEvents.Add(
            new RepositoryFileAccessAuditEvent(
                Guid.NewGuid(),
                repositoryFileId,
                versionId,
                actorEmployeeId,
                outcome,
                correlationId,
                DateTimeOffset.UtcNow));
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
}
