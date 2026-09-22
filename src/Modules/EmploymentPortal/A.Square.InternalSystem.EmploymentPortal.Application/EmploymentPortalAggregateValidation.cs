using A.Square.InternalSystem.EmploymentPortal.Application;
using A.Square.InternalSystem.EmploymentPortal.Domain;

namespace A.Square.InternalSystem.EmploymentPortal.Application;

public static class EmploymentPortalAggregateValidation
{
    public static bool TryNormalizeReason(string? reason, out string normalized, out string error) =>
        EmploymentPortalFieldNormalization.TryNormalizeRequired(
            reason,
            EmploymentPortalFieldNormalization.ReasonMaxScalars,
            "reason",
            out normalized,
            out error);

    public static bool TryNormalizeJobTitle(string? jobTitle, out string normalized, out string error) =>
        EmploymentPortalFieldNormalization.TryNormalizeRequired(
            jobTitle,
            EmploymentPortalFieldNormalization.JobTitleMaxScalars,
            "job title",
            out normalized,
            out error);

    public static bool TryValidateRolePlan(
        IReadOnlyList<EmploymentPortalRoleAssignmentInput> roles,
        Guid? departmentId,
        bool allowCeoRole,
        out IReadOnlyList<EmploymentPortalRoleAssignmentInput> normalized,
        out string error)
    {
        normalized = Array.Empty<EmploymentPortalRoleAssignmentInput>();
        error = string.Empty;
        if (roles.Count == 0)
        {
            error = "At least one role assignment is required.";
            return false;
        }

        var result = new List<EmploymentPortalRoleAssignmentInput>(roles.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var requiresDepartment = false;
        var forbidsDepartment = false;

        foreach (var role in roles)
        {
            if (!EmploymentPortalFieldNormalization.TryNormalizeRoleCode(role.RoleCode, out var roleCode, out error))
            {
                return false;
            }

            if (!allowCeoRole && roleCode == EmploymentPortalRoleCodes.ChiefExecutiveOfficer)
            {
                error = "The CEO role may only be assigned through CEO handover.";
                return false;
            }

            if (!seen.Add(roleCode))
            {
                error = "Duplicate role codes are not allowed.";
                return false;
            }

            Guid? scope = role.ScopeDepartmentId;
            switch (roleCode)
            {
                case EmploymentPortalRoleCodes.HeadOfDepartment:
                    requiresDepartment = true;
                    if (departmentId is null)
                    {
                        error = "HeadOfDepartment requires an active department.";
                        return false;
                    }

                    if (scope is null)
                    {
                        scope = departmentId;
                    }
                    else if (scope != departmentId)
                    {
                        error = "HeadOfDepartment scope must equal the active department.";
                        return false;
                    }

                    break;
                case EmploymentPortalRoleCodes.Employee:
                    requiresDepartment = true;
                    if (scope is not null)
                    {
                        error = "Employee role must not include a department scope.";
                        return false;
                    }

                    break;
                case EmploymentPortalRoleCodes.Administration:
                case EmploymentPortalRoleCodes.ChiefExecutiveOfficer:
                    forbidsDepartment = true;
                    if (scope is not null)
                    {
                        error = $"{roleCode} must not include a department scope.";
                        return false;
                    }

                    break;
            }

            result.Add(new EmploymentPortalRoleAssignmentInput(roleCode, scope));
        }

        if (requiresDepartment && departmentId is null)
        {
            error = "Employee and HeadOfDepartment require an active department.";
            return false;
        }

        if (forbidsDepartment && departmentId is not null)
        {
            error = "Administration and CEO must not have an active department.";
            return false;
        }

        if (requiresDepartment && forbidsDepartment)
        {
            error = "Role assignments conflict on department requirements.";
            return false;
        }

        normalized = result;
        return true;
    }
}
