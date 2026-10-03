namespace A.Square.InternalSystem.Reports.Domain;

public static class ReportStatuses
{
    public const string Draft = "Draft";
    public const string Submitted = "Submitted";
    public const string Returned = "Returned";
    public const string Approved = "Approved";
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Draft, Submitted, Returned, Approved,
    };
}

public static class ReportDecisions
{
    public const string Pending = "Pending";
    public const string Approved = "Approved";
    public const string Returned = "Returned";
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        Pending, Approved, Returned,
    };
}

public static class ReportRecipientKinds
{
    public const string DepartmentHead = "DepartmentHead";
    public const string Administration = "Administration";
    public const string Ceo = "CEO";
    public const string Employee = "Employee";
    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.Ordinal)
    {
        DepartmentHead, Administration, Ceo, Employee,
    };
}
