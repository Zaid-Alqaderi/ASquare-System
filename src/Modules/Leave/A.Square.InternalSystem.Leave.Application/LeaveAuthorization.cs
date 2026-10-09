using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;
using A.Square.InternalSystem.Leave.Domain;

namespace A.Square.InternalSystem.Leave.Application;

public static class LeaveAuthorization
{
    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role => string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    public static bool IsGlobalAdministration(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.Administration, StringComparison.Ordinal) &&
            role.ScopeDepartmentId is null);

    public static bool IsDepartmentHead(CurrentEmployeeAuthorizationContext caller, Guid departmentId) =>
        departmentId != Guid.Empty &&
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.HeadOfDepartment, StringComparison.Ordinal) &&
            role.ScopeDepartmentId == departmentId);

    private static bool IsActive(CurrentEmployeeAuthorizationContext caller) =>
        string.Equals(caller.EmploymentStatus, "Active", StringComparison.Ordinal);

    /// <summary>
    /// The approval stages a new request from this caller must pass, in order (spec §2/§3). Approval always moves
    /// upward: a request never routes to the submitter's own role or a role below it.
    /// </summary>
    public static IReadOnlyList<string> ResolveRequiredStages(CurrentEmployeeAuthorizationContext submitter)
    {
        if (IsCeo(submitter))
        {
            return [];
        }

        if (IsGlobalAdministration(submitter))
        {
            return [LeaveApprovalStages.Ceo];
        }

        if (submitter.ActiveDepartmentId is Guid ownDepartmentId && IsDepartmentHead(submitter, ownDepartmentId))
        {
            return [LeaveApprovalStages.Administration, LeaveApprovalStages.Ceo];
        }

        return submitter.ActiveDepartmentId is null
            ? [LeaveApprovalStages.Administration, LeaveApprovalStages.Ceo]
            : [LeaveApprovalStages.Hod, LeaveApprovalStages.Administration, LeaveApprovalStages.Ceo];
    }

    public static bool CanDecideStage(CurrentEmployeeAuthorizationContext caller, Guid? requestDepartmentId, string stage) =>
        IsActive(caller) &&
        stage switch
        {
            LeaveApprovalStages.Hod => requestDepartmentId is Guid departmentId && IsDepartmentHead(caller, departmentId),
            LeaveApprovalStages.Administration => IsGlobalAdministration(caller) || IsCeo(caller),
            LeaveApprovalStages.Ceo => IsCeo(caller),
            _ => false,
        };

    /// <summary>Owner, that department's HOD, Administration and CEO may open a request (spec §4).</summary>
    public static bool CanView(CurrentEmployeeAuthorizationContext caller, Guid employeeId, Guid? departmentId) =>
        caller.EmployeeId == employeeId ||
        IsCeo(caller) ||
        IsGlobalAdministration(caller) ||
        (departmentId is Guid id && IsDepartmentHead(caller, id));

    public static bool CanCancel(CurrentEmployeeAuthorizationContext caller, Guid employeeId) =>
        caller.EmployeeId == employeeId || IsCeo(caller) || IsGlobalAdministration(caller);
}
