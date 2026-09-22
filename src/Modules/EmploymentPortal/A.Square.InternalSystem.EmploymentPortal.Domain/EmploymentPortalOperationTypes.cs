namespace A.Square.InternalSystem.EmploymentPortal.Domain;

public static class EmploymentPortalOperationTypes
{
    public const string Hire = "Hire";
    public const string Activate = "Activate";
    public const string Deactivate = "Deactivate";
    public const string Reactivate = "Reactivate";
    public const string Promote = "Promote";
    public const string Transfer = "Transfer";
    public const string RevokeDepartment = "RevokeDepartment";
    public const string AssignRole = "AssignRole";
    public const string RevokeRole = "RevokeRole";
    public const string CommitteeChange = "CommitteeChange";
    public const string UpdateEmployee = "UpdateEmployee";
    public const string CeoHandover = "CeoHandover";

    public static readonly IReadOnlyList<string> All =
    [
        Hire,
        Activate,
        Deactivate,
        Reactivate,
        Promote,
        Transfer,
        RevokeDepartment,
        AssignRole,
        RevokeRole,
        CommitteeChange,
        UpdateEmployee,
        CeoHandover,
    ];
}

public static class EmploymentPortalRoleCodes
{
    public const string Employee = "Employee";
    public const string HeadOfDepartment = "HeadOfDepartment";
    public const string Administration = "Administration";
    public const string ChiefExecutiveOfficer = "CEO";
}
