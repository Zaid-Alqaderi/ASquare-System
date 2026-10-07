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
        Guid rowVersion)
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

        Id = id;
        DisplayName = displayName;
        Url = url;
        Description = description;
        OwnerEmployeeId = ownerEmployeeId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = rowVersion;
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
