using A.Square.InternalSystem.FilesRepository.Application;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.FileStorage.Domain;
using Microsoft.EntityFrameworkCore;

namespace A.Square.InternalSystem.Persistence;

internal static class FilesRepositoryMapping
{
    internal sealed record VersionProjection(
        RepositoryFileVersion Version,
        StoredFileObject StoredObject);

    public static async Task<RepositoryFileDetailDto?> LoadDetailAsync(
        InternalSystemDbContext database,
        Guid repositoryFileId,
        CancellationToken cancellationToken)
    {
        var file = await database.RepositoryFiles
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == repositoryFileId, cancellationToken);
        if (file is null)
        {
            return null;
        }

        var current = await LoadVersionProjectionAsync(database, file.CurrentVersionId, cancellationToken);
        return current is null ? null : Map(file, current);
    }

    public static RepositoryFileDetailDto Map(RepositoryFile file, VersionProjection current) =>
        new(
            file.Id,
            file.DisplayName,
            file.Description,
            file.OwnerEmployeeId,
            file.CurrentVersionId,
            file.CreatedAt,
            file.UpdatedAt,
            file.ArchivedAt,
            file.ArchivedByEmployeeId,
            file.IsArchived,
            file.RowVersion,
            MapVersion(current),
            file.ProjectId,
            file.VisibilityChannel.ToString(),
            file.VisibilityDepartmentId);

    public static RepositoryFileVersionDto MapVersion(VersionProjection projection) =>
        new(
            projection.Version.Id,
            projection.Version.VersionNumber,
            projection.Version.OriginalFileName,
            projection.Version.UploadedAt,
            projection.Version.UploadedByEmployeeId,
            projection.StoredObject.ContentType,
            projection.StoredObject.SizeBytes,
            projection.StoredObject.ScanStatus);

    public static async Task<VersionProjection?> LoadVersionProjectionAsync(
        InternalSystemDbContext database,
        Guid versionId,
        CancellationToken cancellationToken)
    {
        var query =
            from version in database.RepositoryFileVersions.AsNoTracking()
            join stored in database.StoredFileObjects.AsNoTracking()
                on version.StoredFileObjectId equals stored.Id
            where version.Id == versionId
            select new VersionProjection(version, stored);

        return await query.SingleOrDefaultAsync(cancellationToken);
    }

    public static async Task<IReadOnlyList<RepositoryFileVersionDto>> LoadVersionsAsync(
        InternalSystemDbContext database,
        Guid repositoryFileId,
        CancellationToken cancellationToken)
    {
        var versions =
            from version in database.RepositoryFileVersions.AsNoTracking()
            join stored in database.StoredFileObjects.AsNoTracking()
                on version.StoredFileObjectId equals stored.Id
            where version.RepositoryFileId == repositoryFileId
            orderby version.VersionNumber descending
            select new VersionProjection(version, stored);

        var items = await versions.ToListAsync(cancellationToken);
        return items.Select(MapVersion).ToArray();
    }

    public static RepositoryExternalLinkDto MapLink(RepositoryExternalLink link) =>
        new(
            link.Id,
            link.DisplayName,
            link.Url,
            link.Description,
            link.OwnerEmployeeId,
            link.CreatedAt,
            link.UpdatedAt,
            link.ArchivedAt,
            link.ArchivedByEmployeeId,
            link.IsArchived,
            link.RowVersion,
            link.Kind.ToString(),
            link.VisibilityChannel.ToString(),
            link.VisibilityDepartmentId);
}
