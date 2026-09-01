using A.Square.InternalSystem.Foundation.Domain;
using A.Square.InternalSystem.Modules.Files.Application;
using A.Square.InternalSystem.Modules.Files.Domain;
using A.Square.InternalSystem.Persistence;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Modules.Files.Infrastructure;

public sealed class EfFilesRepository : IFilesRepository
{
    private readonly InternalSystemDbContext _dbContext;

    public EfFilesRepository(InternalSystemDbContext dbContext)
    {
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<RepositoryFileSnapshot>> ListAsync(
        EmployeeAuthorizationSnapshot actor,
        Guid? departmentId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        IQueryable<RepositoryFile> query = _dbContext.RepositoryFiles
            .AsNoTracking()
            .Include(file => file.CurrentVersion)
            .ThenInclude(version => version.StoredFileObject)
            .AsQueryable();
        query = ApplyReadScope(query, actor, departmentId, includeArchived);

        var files = await query
            .OrderByDescending(file => file.UpdatedAt)
            .ToListAsync(cancellationToken);
        return files.Select(Map).ToArray();
    }

    public async Task<RepositoryFileSnapshot?> FindVisibleAsync(
        Guid repositoryFileId,
        EmployeeAuthorizationSnapshot actor,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        IQueryable<RepositoryFile> query = _dbContext.RepositoryFiles
            .AsNoTracking()
            .Include(file => file.CurrentVersion)
            .ThenInclude(version => version.StoredFileObject)
            .Where(file => file.Id == repositoryFileId);
        query = ApplyReadScope(query, actor, departmentId: null, includeArchived: includeArchived);

        var file = await query.SingleOrDefaultAsync(cancellationToken);
        return file is null ? null : Map(file);
    }

    public async Task<RepositoryFileSnapshot?> FindAsync(
        Guid repositoryFileId,
        bool includeArchived,
        CancellationToken cancellationToken)
    {
        IQueryable<RepositoryFile> query = _dbContext.RepositoryFiles
            .AsNoTracking()
            .Include(file => file.CurrentVersion)
            .ThenInclude(version => version.StoredFileObject)
            .Where(file => file.Id == repositoryFileId);
        if (!includeArchived)
        {
            query = query.Where(file => file.ArchivedAt == null);
        }

        var file = await query.SingleOrDefaultAsync(cancellationToken);
        return file is null ? null : Map(file);
    }

    public async Task<RepositoryFileVersionSnapshot?> FindVersionAsync(
        Guid repositoryFileId,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var version = await _dbContext.RepositoryFileVersions
            .AsNoTracking()
            .Include(item => item.StoredFileObject)
            .Where(item => item.RepositoryFileId == repositoryFileId && item.Id == versionId)
            .SingleOrDefaultAsync(cancellationToken);
        return version is null ? null : Map(version);
    }

    public Task<bool> CanManageAsync(
        Guid repositoryFileId,
        Guid actorEmployeeId,
        bool isCeo,
        CancellationToken cancellationToken) =>
        isCeo
            ? Task.FromResult(true)
            : _dbContext.RepositoryFiles
                .AsNoTracking()
                .AnyAsync(
                    file => file.Id == repositoryFileId && file.OwnerEmployeeId == actorEmployeeId,
                    cancellationToken);

    public async Task<IReadOnlyList<RepositoryFileVersionSnapshot>> GetVersionsAsync(
        Guid repositoryFileId,
        CancellationToken cancellationToken)
    {
        var versions = await _dbContext.RepositoryFileVersions
            .AsNoTracking()
            .Include(version => version.StoredFileObject)
            .Where(version => version.RepositoryFileId == repositoryFileId)
            .OrderByDescending(version => version.VersionNumber)
            .ToListAsync(cancellationToken);
        return versions.Select(Map).ToArray();
    }

    public async Task CreateAsync(
        RepositoryFile repositoryFile,
        RepositoryFileVersion version,
        StoredFileObject storedFileObject,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        _dbContext.StoredFileObjects.Add(storedFileObject);
        _dbContext.RepositoryFileVersions.Add(version);
        _dbContext.RepositoryFiles.Add(repositoryFile);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task RenameAsync(
        Guid repositoryFileId,
        long expectedRowVersion,
        string displayName,
        string? description,
        DateTimeOffset updatedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var file = await GetTrackedFileAsync(repositoryFileId, cancellationToken);
        SetOriginalRowVersion(file, expectedRowVersion);
        file.Rename(displayName, description, updatedAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task ReplaceAsync(
        Guid repositoryFileId,
        long expectedRowVersion,
        RepositoryFileVersion version,
        StoredFileObject storedFileObject,
        DateTimeOffset updatedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var file = await GetTrackedFileAsync(repositoryFileId, cancellationToken);
        SetOriginalRowVersion(file, expectedRowVersion);
        file.ReplaceCurrentVersion(version.Id, updatedAt);
        _dbContext.StoredFileObjects.Add(storedFileObject);
        _dbContext.RepositoryFileVersions.Add(version);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task ArchiveAsync(
        Guid repositoryFileId,
        long expectedRowVersion,
        Guid actorEmployeeId,
        DateTimeOffset archivedAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var file = await GetTrackedFileAsync(repositoryFileId, cancellationToken);
        SetOriginalRowVersion(file, expectedRowVersion);
        file.Archive(actorEmployeeId, archivedAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task RestoreAsync(
        Guid repositoryFileId,
        long expectedRowVersion,
        DateTimeOffset restoredAt,
        AuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        var file = await GetTrackedFileAsync(repositoryFileId, cancellationToken);
        SetOriginalRowVersion(file, expectedRowVersion);
        file.Restore(restoredAt);
        _dbContext.AuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    public async Task AppendDownloadAuditAsync(
        RepositoryFileAccessAuditEvent auditEvent,
        CancellationToken cancellationToken)
    {
        _dbContext.RepositoryFileAccessAuditEvents.Add(auditEvent);
        await SaveChangesAsync(cancellationToken);
    }

    private async Task<RepositoryFile> GetTrackedFileAsync(Guid repositoryFileId, CancellationToken cancellationToken) =>
        await _dbContext.RepositoryFiles.SingleOrDefaultAsync(file => file.Id == repositoryFileId, cancellationToken)
        ?? throw new RepositoryFileNotFoundException();

    private void SetOriginalRowVersion(RepositoryFile file, long expectedRowVersion) =>
        _dbContext.Entry(file).Property(item => item.RowVersion).OriginalValue = expectedRowVersion;

    private async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new FileConcurrencyException();
        }
        catch (DbUpdateException)
        {
            throw new FileDependencyUnavailableException("File persistence rejected the requested operation.");
        }
    }

    private static RepositoryFileSnapshot Map(RepositoryFile file) =>
        new(
            file.Id,
            file.DisplayName,
            file.Description,
            file.OwnerEmployeeId,
            file.CurrentVersionId,
            file.VisibilityScope,
            file.VisibilityDepartmentId,
            file.CreatedAt,
            file.UpdatedAt,
            file.ArchivedAt,
            file.ArchivedByEmployeeId,
            file.RowVersion,
            Map(file.CurrentVersion));

    private static RepositoryFileVersionSnapshot Map(RepositoryFileVersion version) =>
        new(
            version.Id,
            version.VersionNumber,
            version.StoredFileObjectId,
            version.OriginalFileName,
            version.UploadedByEmployeeId,
            version.UploadedAt,
            new StoredFileObjectSnapshot(
                version.StoredFileObject.Id,
                version.StoredFileObject.BlobContainer,
                version.StoredFileObject.BlobKey,
                version.StoredFileObject.ContentType,
                version.StoredFileObject.SizeBytes,
                version.StoredFileObject.Sha256Hash,
                version.StoredFileObject.ScanStatus,
                version.StoredFileObject.ScannedAt,
                 version.StoredFileObject.CreatedAt));

    private static IQueryable<RepositoryFile> ApplyReadScope(
        IQueryable<RepositoryFile> query,
        EmployeeAuthorizationSnapshot actor,
        Guid? departmentId,
        bool includeArchived)
    {
        if (!actor.IsActive)
        {
            return query.Where(_ => false);
        }

        if (!includeArchived)
        {
            query = query.Where(file => file.ArchivedAt == null);
        }

        var actorDepartmentId = actor.DepartmentId;
        var committeeOrCeo = actor.IsAdministrationCommitteeMember || actor.IsCeo;
        query = query.Where(file =>
            file.VisibilityScope == FileVisibilityScope.Everyone
            || (file.VisibilityScope == FileVisibilityScope.Department
                && actorDepartmentId.HasValue
                && file.VisibilityDepartmentId == actorDepartmentId)
            || (file.VisibilityScope == FileVisibilityScope.AdministrationCommittee && committeeOrCeo)
            || (file.VisibilityScope == FileVisibilityScope.CEOOnly && actor.IsCeo));

        if (departmentId.HasValue)
        {
            query = query.Where(file => file.VisibilityDepartmentId == departmentId.Value);
        }

        return query;
    }
}
