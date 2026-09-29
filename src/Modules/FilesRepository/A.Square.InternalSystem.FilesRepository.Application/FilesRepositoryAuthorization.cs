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

    public static bool CanViewFileMetadata(
        CurrentEmployeeAuthorizationContext caller,
        RepositoryFile file,
        bool includeArchivedContext)
    {
        if (!IsActiveEmployee(caller))
        {
            return false;
        }

        if (!file.IsArchived)
        {
            return true;
        }

        return includeArchivedContext && CanManage(caller, file.OwnerEmployeeId);
    }

    public static bool IsVisibleForMutationPreCheck(CurrentEmployeeAuthorizationContext caller, RepositoryFile file)
    {
        if (!IsActiveEmployee(caller))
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
}
