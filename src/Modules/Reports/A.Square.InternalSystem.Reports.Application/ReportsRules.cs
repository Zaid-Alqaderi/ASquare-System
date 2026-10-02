using System.Text;
using A.Square.InternalSystem.Application.Abstractions;

namespace A.Square.InternalSystem.Reports.Application;

public static class ReportsRules
{
    public const int TitleMax = 255;
    public const int BodyMax = 20_000;
    public const int CommentMax = 4_000;
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;

    public static string? CanonicalTrimToNull(string? value) => value?.Trim(' ', '\t', '\n', '\r') is { Length: > 0 } normalized ? normalized : null;
    public static int ScalarCount(string value) => value.EnumerateRunes().Count();

    public static bool TryNormalizeContent(string? title, string? body, out string normalizedTitle, out string normalizedBody, out string error)
    {
        normalizedTitle = CanonicalTrimToNull(title) ?? string.Empty;
        normalizedBody = CanonicalTrimToNull(body) ?? string.Empty;
        if (normalizedTitle.Length == 0 || ScalarCount(normalizedTitle) > TitleMax)
        {
            error = "Title must contain between 1 and 255 Unicode characters.";
            return false;
        }
        if (normalizedBody.Length == 0 || ScalarCount(normalizedBody) > BodyMax)
        {
            error = "Body must contain between 1 and 20000 Unicode characters.";
            return false;
        }
        error = string.Empty;
        return true;
    }

    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) => caller.Roles.Any(role => role.RoleCode == "CEO" && role.ScopeDepartmentId is null);
    public static bool IsHead(CurrentEmployeeAuthorizationContext caller) => caller.ActiveDepartmentId is not null && caller.Roles.Any(role => role.RoleCode == "HeadOfDepartment" && role.ScopeDepartmentId == caller.ActiveDepartmentId);
    public static bool IsAdministration(CurrentEmployeeAuthorizationContext caller) => caller.Roles.Any(role => role.RoleCode == "Administration" && role.ScopeDepartmentId is null);
    public static bool IsCommitteeMember(CurrentEmployeeAuthorizationContext caller) => caller.OrganizationalGroups.Any(group => group.GroupCode == "ADMINISTRATION_COMMITTEE");
    public static bool CanSubmit(CurrentEmployeeAuthorizationContext caller) => caller.EmploymentStatus == "Active" && !IsCeo(caller);
    public static bool CanReview(CurrentEmployeeAuthorizationContext caller) => caller.EmploymentStatus == "Active" && (IsHead(caller) || IsAdministration(caller) || IsCeo(caller));
}
