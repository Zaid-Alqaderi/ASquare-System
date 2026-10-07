using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.FilesRepository.Domain;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.FilesRepository.Application;

public static class FilesRepositoryAuthorization
{
    public static bool IsActiveEmployee(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal);

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role => string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    public static bool CanViewCompanyWide(CurrentEmployeeAuthorizationContext caller) =>
        IsActiveEmployee(caller);

    public static bool CanManage(CurrentEmployeeAuthorizationContext caller, Guid ownerEmployeeId) =>
        IsActiveEmployee(caller) &&
        (caller.EmployeeId == ownerEmployeeId || IsCeo(caller) || caller.HasPermission(PermissionCodes.Files.ManageAll));

    /// <summary>
    /// Project-linked files are visible only to people who can see that project (membership / Projects.ViewAll).
    /// Company-wide files (<c>project_id</c> null) stay visible to every active employee (D-014).
    /// Pass <paramref name="canViewProject"/> as null when the caller can view every project.
    /// </summary>
    public static bool CanViewProjectLinkedFile(
        RepositoryFile file,
        Func<Guid, bool>? canViewProject)
    {
        if (file.ProjectId is null)
        {
            return true;
        }

        return canViewProject is null || canViewProject(file.ProjectId.Value);
    }

    public static bool CanViewFileMetadata(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryFile file,
        bool includeArchivedContext,
        Func<Guid, bool>? canViewProject = null)
    {
        if (!IsActiveEmployee(caller))
        {
            return false;
        }

        if (!CanViewProjectLinkedFile(file, canViewProject))
        {
            return false;
        }

        if (!file.IsArchived)
        {
            return true;
        }

        return includeArchivedContext && CanManage(caller, file.OwnerEmployeeId);
    }

    public static bool IsVisibleForMutationPreCheck(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryFile file,
        Func<Guid, bool>? canViewProject = null)
    {
        if (!IsActiveEmployee(caller))
        {
            return false;
        }

        if (!CanViewProjectLinkedFile(file, canViewProject))
        {
            return false;
        }

        if (!file.IsArchived)
        {
            return true;
        }

        return CanManage(caller, file.OwnerEmployeeId);
    }

    public static bool MatchesListArchiveRule(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryFile file,
        bool includeArchived)
    {
        if (!file.IsArchived)
        {
            return true;
        }

        if (!includeArchived)
        {
            return false;
        }

        return IsCeo(caller) ||
            caller.HasPermission(PermissionCodes.Files.ManageAll) ||
            file.OwnerEmployeeId == caller.EmployeeId;
    }

    /// <summary>External links are company-wide (no project scoping): visible to every active employee while not archived.</summary>
    public static bool CanViewExternalLink(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryExternalLink link,
        bool includeArchivedContext)
    {
        if (!IsActiveEmployee(caller))
        {
            return false;
        }

        if (!link.IsArchived)
        {
            return true;
        }

        return includeArchivedContext && CanManage(caller, link.OwnerEmployeeId);
    }

    public static bool IsVisibleForLinkMutationPreCheck(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryExternalLink link)
    {
        if (!IsActiveEmployee(caller))
        {
            return false;
        }

        if (!link.IsArchived)
        {
            return true;
        }

        return CanManage(caller, link.OwnerEmployeeId);
    }

    public static bool MatchesLinkListArchiveRule(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryExternalLink link,
        bool includeArchived)
    {
        if (!link.IsArchived)
        {
            return true;
        }

        if (!includeArchived)
        {
            return false;
        }

        return IsCeo(caller) ||
            caller.HasPermission(PermissionCodes.Files.ManageAll) ||
            link.OwnerEmployeeId == caller.EmployeeId;
    }
}
