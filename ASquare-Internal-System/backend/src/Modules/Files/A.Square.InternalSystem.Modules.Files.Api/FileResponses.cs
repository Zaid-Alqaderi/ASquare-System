using A.Square.InternalSystem.Modules.Files.Application;
using A.Square.InternalSystem.Modules.Files.Domain;

namespace A.Square.InternalSystem.Modules.Files.Api;

public sealed record FileResponse(
    Guid Id,
    string DisplayName,
    string? Description,
    FileVisibilityScope? VisibilityScope,
    Guid? VisibilityDepartmentId,
    Guid CurrentVersionId,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt,
    long RowVersion,
    FileVersionResponse CurrentVersion);

public sealed record FileVersionResponse(
    Guid Id,
    int VersionNumber,
    string OriginalFileName,
    DateTimeOffset UploadedAt,
    string ContentType,
    long SizeBytes);

public static class FileResponseMapper
{
    public static FileResponse Map(RepositoryFileSnapshot file) =>
        new(
            file.Id,
            file.DisplayName,
            file.Description,
            file.VisibilityScope,
            file.VisibilityDepartmentId,
            file.CurrentVersionId,
            file.CreatedAt,
            file.UpdatedAt,
            file.ArchivedAt,
            file.RowVersion,
            Map(file.CurrentVersion));

    public static FileVersionResponse Map(RepositoryFileVersionSnapshot version) =>
        new(
            version.Id,
            version.VersionNumber,
            version.OriginalFileName,
            version.UploadedAt,
            version.StoredFileObject.ContentType,
            version.StoredFileObject.SizeBytes);
}
