using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.FilesRepository.Domain;

public sealed class RepositoryFile : IOptimisticallyConcurrent
{
    private RepositoryFile()
    {
    }

    public RepositoryFile(
        Guid id,
        string displayName,
        string? description,
        Guid ownerEmployeeId,
        Guid currentVersionId,
        DateTimeOffset createdAt,
        Guid rowVersion,
        RepositoryFileVisibilityChannel visibilityChannel = RepositoryFileVisibilityChannel.General,
        Guid? visibilityDepartmentId = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A repository file id is required.", nameof(id));
        }

        if (ownerEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An owner employee id is required.", nameof(ownerEmployeeId));
        }

        if (currentVersionId == Guid.Empty)
        {
            throw new ArgumentException("A current version id is required.", nameof(currentVersionId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        ValidateVisibility(visibilityChannel, visibilityDepartmentId);

        Id = id;
        DisplayName = displayName;
        Description = description;
        OwnerEmployeeId = ownerEmployeeId;
        CurrentVersionId = currentVersionId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = rowVersion;
        VisibilityChannel = visibilityChannel;
        VisibilityDepartmentId = visibilityDepartmentId;
        Versions = [];
    }

    private static void ValidateVisibility(RepositoryFileVisibilityChannel channel, Guid? departmentId)
    {
        if (channel == RepositoryFileVisibilityChannel.Department)
        {
            if (departmentId is null || departmentId == Guid.Empty)
            {
                throw new ArgumentException(
                    "A department id is required when the visibility channel is Department.",
                    nameof(departmentId));
            }
        }
        else if (departmentId is not null)
        {
            throw new ArgumentException(
                "A department id must not be supplied unless the visibility channel is Department.",
                nameof(departmentId));
        }
    }

    public Guid Id { get; private set; }

    public string DisplayName { get; private set; } = null!;

    public string? Description { get; private set; }

    public Guid OwnerEmployeeId { get; private set; }

    public Guid CurrentVersionId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public Guid? ArchivedByEmployeeId { get; private set; }

    public Guid RowVersion { get; set; }

    /// <summary>The project the file is attached to (<c>projects.id</c>); null for files outside any project.</summary>
    public Guid? ProjectId { get; set; }

    /// <summary>The audience channel (D-049). Set at upload and immutable afterwards.</summary>
    public RepositoryFileVisibilityChannel VisibilityChannel { get; private set; } = RepositoryFileVisibilityChannel.General;

    /// <summary>Required and non-null only when <see cref="VisibilityChannel"/> is Department.</summary>
    public Guid? VisibilityDepartmentId { get; private set; }

    public List<RepositoryFileVersion> Versions { get; private set; } = null!;

    public RepositoryFileVersion? CurrentVersion { get; private set; }

    public bool IsArchived => ArchivedAt is not null;

    public void Rename(string displayName, string? description, DateTimeOffset updatedAt)
    {
        if (IsArchived)
        {
            throw new FilesRepositoryDomainException("An archived repository file must be restored before metadata can be updated.");
        }

        DisplayName = displayName;
        Description = description;
        UpdatedAt = updatedAt;
    }

    public void ReplaceCurrentVersion(Guid currentVersionId, DateTimeOffset updatedAt)
    {
        if (IsArchived)
        {
            throw new FilesRepositoryDomainException("An archived repository file must be restored before content can be replaced.");
        }

        if (currentVersionId == Guid.Empty)
        {
            throw new ArgumentException("A current version id is required.", nameof(currentVersionId));
        }

        CurrentVersionId = currentVersionId;
        UpdatedAt = updatedAt;
    }

    public bool TryArchive(Guid archivedByEmployeeId, DateTimeOffset archivedAt)
    {
        if (IsArchived)
        {
            return false;
        }

        if (archivedByEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An archiving employee id is required.", nameof(archivedByEmployeeId));
        }

        ArchivedAt = archivedAt;
        ArchivedByEmployeeId = archivedByEmployeeId;
        UpdatedAt = archivedAt;
        return true;
    }

    public bool TryRestore(DateTimeOffset restoredAt)
    {
        if (!IsArchived)
        {
            return false;
        }

        ArchivedAt = null;
        ArchivedByEmployeeId = null;
        UpdatedAt = restoredAt;
        return true;
    }
}

public sealed class FilesRepositoryDomainException(string message) : Exception(message);
