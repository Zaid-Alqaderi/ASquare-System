namespace A.Square.InternalSystem.Organization.Domain;

public static class FoundationReferenceData
{
    public static class Departments
    {
        public static readonly Guid ItSolutionsId = Guid.Parse("10000000-0000-0000-0000-000000000001");
        public static readonly Guid MarketingId = Guid.Parse("10000000-0000-0000-0000-000000000002");
        public static readonly Guid EventsId = Guid.Parse("10000000-0000-0000-0000-000000000003");
    }

    public static class Roles
    {
        public static readonly Guid EmployeeId = Guid.Parse("20000000-0000-0000-0000-000000000001");
        public static readonly Guid HeadOfDepartmentId = Guid.Parse("20000000-0000-0000-0000-000000000002");
        public static readonly Guid AdministrationId = Guid.Parse("20000000-0000-0000-0000-000000000003");
        public static readonly Guid CeoId = Guid.Parse("20000000-0000-0000-0000-000000000004");
    }

    public static class OrganizationalGroups
    {
        public static readonly Guid AdministrationCommitteeId = Guid.Parse("30000000-0000-0000-0000-000000000001");
    }

    public static readonly DateTimeOffset SeededAt = new(2026, 9, 2, 0, 0, 0, TimeSpan.Zero);
}
