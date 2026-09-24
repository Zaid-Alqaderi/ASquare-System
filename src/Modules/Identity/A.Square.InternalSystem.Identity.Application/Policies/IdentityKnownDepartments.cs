using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Identity.Application;

public static class IdentityKnownDepartments
{
    public static readonly Guid ItSolutionsId = WellKnownDepartmentIds.ItSolutions;
    public static readonly Guid MarketingId = WellKnownDepartmentIds.Marketing;
    public static readonly Guid EventsId = WellKnownDepartmentIds.Events;

    public const string InvalidDepartmentMessage = "Department is not a known A Square department.";

    public static bool IsAllowed(Guid? departmentId) =>
        departmentId is null
        || departmentId == Guid.Empty
        || departmentId == ItSolutionsId
        || departmentId == MarketingId
        || departmentId == EventsId;
}
