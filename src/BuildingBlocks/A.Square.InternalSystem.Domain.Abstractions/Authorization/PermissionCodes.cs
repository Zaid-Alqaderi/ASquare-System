namespace A.Square.InternalSystem.Domain.Abstractions.Authorization;

/// <summary>
/// Single source of truth for the committee permission catalog (D-042). The <c>permissions</c> table is seeded from
/// <see cref="All"/>; persisted codes must never change. Permissions are additive only: a module check reads
/// "existing role/committee rule OR caller holds the permission".
/// </summary>
public static class PermissionCodes
{
    public static class Cms
    {
        public const string Edit = "Cms.Edit";
        public const string Publish = "Cms.Publish";
    }

    public static class Vendors
    {
        public const string View = "Vendors.View";
        public const string Open = "Vendors.Open";
        public const string Edit = "Vendors.Edit";
    }

    public static class Employees
    {
        public const string View = "Employees.View";
    }

    public static class Calendar
    {
        public const string ClientMeetingsView = "Calendar.ClientMeetings.View";
        public const string ProjectsManage = "Calendar.Projects.Manage";
    }

    public static class Tasks
    {
        public const string ViewAll = "Tasks.ViewAll";
        public const string AssignAny = "Tasks.AssignAny";
    }

    public static class Projects
    {
        public const string ViewAll = "Projects.ViewAll";
        public const string ManageAll = "Projects.ManageAll";
    }

    public static class Files
    {
        public const string ManageAll = "Files.ManageAll";
    }

    public static class Services
    {
        public const string ManageAll = "Services.ManageAll";
    }

    public static class Careers
    {
        public const string ManageAll = "Careers.ManageAll";
    }

    public static class Profiles
    {
        public const string EditAny = "Profiles.EditAny";
    }

    public static class AccountSecurity
    {
        public const string Administer = "Credentials.Administer";
    }

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Cms.Edit, "Cms", "Edit CMS", "Read and edit draft website CMS content."),
        new(Cms.Publish, "Cms", "Publish CMS", "Read website CMS drafts and publish them."),
        new(Vendors.View, "Vendors", "View vendors", "List vendors in the vendor directory."),
        new(Vendors.Open, "Vendors", "Open vendors", "List vendors and open vendor details."),
        new(Vendors.Edit, "Vendors", "Edit vendors", "View, open, create, update and archive vendors."),
        new(Employees.View, "Employees", "View employees", "Read-only access to the Employment Portal list and detail."),
        new(Calendar.ClientMeetingsView, "Calendar", "View client meetings", "View client meetings and their meeting details."),
        new(Calendar.ProjectsManage, "Calendar", "Manage calendar projects", "View, create and manage Project calendar entries of either scope."),
        new(Tasks.ViewAll, "Tasks", "View all tasks", "View every task in the company."),
        new(Tasks.AssignAny, "Tasks", "Assign any employee", "Assign tasks to any active employee."),
        new(Projects.ViewAll, "Projects", "View all projects", "View every project."),
        new(Projects.ManageAll, "Projects", "Manage all projects", "View and manage every project."),
        new(Files.ManageAll, "Files", "Manage all files", "Manage and see archived repository files of any owner."),
        new(Services.ManageAll, "Services", "Manage all services", "Manage the service catalog of any department."),
        new(Careers.ManageAll, "Careers", "Manage all careers", "Create and manage career opportunities for any department."),
        new(Profiles.EditAny, "Profiles", "Edit any profile", "Edit any employee's permitted profile fields."),
        new(AccountSecurity.Administer, "Credentials", "Administer credentials", "Suspend or restore credentials of employees who are not CEO or Administration."),
    ];

    private static readonly HashSet<string> Known = All.Select(permission => permission.Code).ToHashSet(StringComparer.Ordinal);

    public static bool IsKnown(string code) => Known.Contains(code);
}

public sealed record PermissionDefinition(string Code, string Module, string DisplayName, string Description);

public static class OrganizationalGroupCodes
{
    public const string AdministrationCommittee = "ADMINISTRATION_COMMITTEE";
}
