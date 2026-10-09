using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.FilesRepository.Domain;

/// <summary>
/// A named pointer to content hosted on an external drive (Google Drive, Dropbox, etc.) for content too large for
/// the repository's own upload path. No file bytes pass through this system for a link.
/// </summary>
public sealed class RepositoryExternalLink : IOptimisticallyConcurrent
{
    private RepositoryExternalLink()
    {
    }

    public RepositoryExternalLink(
        Guid id,
        string displayName,
        string url,
        string? description,
        Guid ownerEmployeeId,
        DateTimeOffset createdAt,
        Guid rowVersion,
        RepositoryExternalLinkKind kind = RepositoryExternalLinkKind.Drive,
        RepositoryFileVisibilityChannel visibilityChannel = RepositoryFileVisibilityChannel.General,
        Guid? visibilityDepartmentId = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A repository external link id is required.", nameof(id));
        }

        if (ownerEmployeeId == Guid.Empty)
        {
            throw new ArgumentException("An owner employee id is required.", nameof(ownerEmployeeId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        ValidateVisibility(visibilityChannel, visibilityDepartmentId);

        Id = id;
        DisplayName = displayName;
        Url = url;
        Description = description;
        OwnerEmployeeId = ownerEmployeeId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = rowVersion;
        Kind = kind;
        VisibilityChannel = visibilityChannel;
        VisibilityDepartmentId = visibilityDepartmentId;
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

    public string Url { get; private set; } = null!;

    public string? Description { get; private set; }

    public Guid OwnerEmployeeId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public Guid? ArchivedByEmployeeId { get; private set; }

    public Guid RowVersion { get; set; }

    /// <summary>The kind of content this link points to (D-049). Set at creation and immutable afterwards.</summary>
    public RepositoryExternalLinkKind Kind { get; private set; } = RepositoryExternalLinkKind.Drive;

    /// <summary>The audience channel (D-049). Set at creation and immutable afterwards.</summary>
    public RepositoryFileVisibilityChannel VisibilityChannel { get; private set; } = RepositoryFileVisibilityChannel.General;

    /// <summary>Required and non-null only when <see cref="VisibilityChannel"/> is Department.</summary>
    public Guid? VisibilityDepartmentId { get; private set; }

    public bool IsArchived => ArchivedAt is not null;

    public void Update(string displayName, string url, string? description, DateTimeOffset updatedAt)
    {
        if (IsArchived)
        {
            throw new FilesRepositoryDomainException("An archived external link must be restored before it can be updated.");
        }

        DisplayName = displayName;
        Url = url;
        Description = description;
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
