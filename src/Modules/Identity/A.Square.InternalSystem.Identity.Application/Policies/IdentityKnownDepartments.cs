namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityKnownDepartments
{
    public static readonly Guid ItSolutionsId = Guid.Parse("10000000-0000-0000-0000-000000000001");
    public static readonly Guid MarketingId = Guid.Parse("10000000-0000-0000-0000-000000000002");
    public static readonly Guid EventsId = Guid.Parse("10000000-0000-0000-0000-000000000003");

    public const string InvalidDepartmentMessage = "Department is not a known A Square department.";

    public static bool IsAllowed(Guid? departmentId) =>
        departmentId is null
        || departmentId == Guid.Empty
        || departmentId == ItSolutionsId
        || departmentId == MarketingId
        || departmentId == EventsId;
}
