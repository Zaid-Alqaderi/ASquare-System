namespace A.Square.InternalSystem.FilesRepository.Domain;

/// <summary>
/// The audience a repository file or external link is published to, independent of its upload-type
/// classification and independent of project attachment. Shared by <see cref="RepositoryFile"/> and
/// <see cref="RepositoryExternalLink"/>; immutable once set (D-049).
/// </summary>
public enum RepositoryFileVisibilityChannel
{
    /// <summary>Visible to every active employee. The default/legacy channel.</summary>
    General,

    /// <summary>Visible only to members of <c>VisibilityDepartmentId</c> plus Administration and the CEO.</summary>
    Department,

    /// <summary>Visible only to company-wide Administration and the CEO.</summary>
    AdministrationOnly,
}
