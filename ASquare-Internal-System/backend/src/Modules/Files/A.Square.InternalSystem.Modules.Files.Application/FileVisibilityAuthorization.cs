using A.Square.InternalSystem.Modules.Files.Domain;

namespace A.Square.InternalSystem.Modules.Files.Application;

public static class FileVisibilityAuthorization
{
    public static bool CanView(
        RepositoryFileSnapshot file,
        EmployeeAuthorizationSnapshot actor)
    {
        if (!actor.IsActive)
        {
            return false;
        }

        return file.VisibilityScope switch
        {
            FileVisibilityScope.Everyone => true,
            FileVisibilityScope.Department =>
                actor.DepartmentId.HasValue
                && file.VisibilityDepartmentId.HasValue
                && actor.DepartmentId == file.VisibilityDepartmentId,
            FileVisibilityScope.AdministrationCommittee =>
                actor.IsCeo || actor.IsAdministrationCommitteeMember,
            FileVisibilityScope.CEOOnly => actor.IsCeo,
            _ => false,
        };
    }

    public static Guid? ResolveDepartment(
        FileVisibilityScope visibilityScope,
        EmployeeAuthorizationSnapshot actor)
    {
        if (!Enum.IsDefined(visibilityScope))
        {
            throw new FileValidationException("The visibility scope is invalid.");
        }

        if (visibilityScope != FileVisibilityScope.Department)
        {
            return null;
        }

        if (!actor.DepartmentId.HasValue || actor.DepartmentId.Value == Guid.Empty)
        {
            throw new FileValidationException(
                "Department visibility requires an active department membership.");
        }

        return actor.DepartmentId;
    }
}
