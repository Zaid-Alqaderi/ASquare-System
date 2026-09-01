namespace A.Square.InternalSystem.Modules.Files.Domain;

public sealed class RepositoryFile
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
        FileVisibilityScope visibilityScope,
        Guid? visibilityDepartmentId,
        DateTimeOffset createdAt)
    {
        ValidateVisibility(visibilityScope, visibilityDepartmentId);
        Id = id;
        DisplayName = displayName;
        Description = description;
        OwnerEmployeeId = ownerEmployeeId;
        CurrentVersionId = currentVersionId;
        VisibilityScope = visibilityScope;
        VisibilityDepartmentId = visibilityDepartmentId;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
        RowVersion = 1;
    }

    public Guid Id { get; private set; }

    public string DisplayName { get; private set; } = null!;

    public string? Description { get; private set; }

    public Guid OwnerEmployeeId { get; private set; }

    public Guid CurrentVersionId { get; private set; }

    /// <summary>
    /// Nullable only to represent pre-visibility rows until the schema migration is applied.
    /// Such rows fail closed in read authorization.
    /// </summary>
    public FileVisibilityScope? VisibilityScope { get; private set; }

    public Guid? VisibilityDepartmentId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public Guid? ArchivedByEmployeeId { get; private set; }

    public long RowVersion { get; private set; }

    public RepositoryFileVersion CurrentVersion { get; private set; } = null!;

    public void Rename(string displayName, string? description, DateTimeOffset updatedAt)
    {
        DisplayName = displayName;
        Description = description;
        UpdatedAt = updatedAt;
        RowVersion++;
    }

    public void ReplaceCurrentVersion(Guid currentVersionId, DateTimeOffset updatedAt)
    {
        CurrentVersionId = currentVersionId;
        UpdatedAt = updatedAt;
        RowVersion++;
    }

    public void Archive(Guid actorEmployeeId, DateTimeOffset archivedAt)
    {
        ArchivedAt = archivedAt;
        ArchivedByEmployeeId = actorEmployeeId;
        UpdatedAt = archivedAt;
        RowVersion++;
    }

    public void Restore(DateTimeOffset restoredAt)
    {
        ArchivedAt = null;
        ArchivedByEmployeeId = null;
        UpdatedAt = restoredAt;
        RowVersion++;
    }

    private static void ValidateVisibility(FileVisibilityScope visibilityScope, Guid? visibilityDepartmentId)
    {
        if (!Enum.IsDefined(visibilityScope))
        {
            throw new ArgumentOutOfRangeException(nameof(visibilityScope));
        }

        if ((visibilityScope == FileVisibilityScope.Department) != visibilityDepartmentId.HasValue)
        {
            throw new ArgumentException(
                "A department is required only for Department visibility.",
                nameof(visibilityDepartmentId));
        }
    }
}
