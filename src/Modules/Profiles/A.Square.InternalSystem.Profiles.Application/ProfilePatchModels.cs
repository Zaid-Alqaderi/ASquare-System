using A.Square.InternalSystem.Application.Abstractions;
using A.Square.InternalSystem.Domain.Abstractions.Authorization;

namespace A.Square.InternalSystem.Profiles.Application;

public enum OptionalPatchValueKind
{
    Omitted,
    Null,
    String,
}

public readonly struct OptionalPatchString
{
    private OptionalPatchString(OptionalPatchValueKind kind, string? value)
    {
        Kind = kind;
        Value = value;
    }

    public OptionalPatchValueKind Kind { get; }
    public string? Value { get; }
    public bool IsPresent => Kind is not OptionalPatchValueKind.Omitted;

    public static OptionalPatchString Omitted { get; } = new(OptionalPatchValueKind.Omitted, null);
    public static OptionalPatchString FromNull() => new(OptionalPatchValueKind.Null, null);
    public static OptionalPatchString FromString(string value) => new(OptionalPatchValueKind.String, value);
}

public sealed class ProfilePatchDocument
{
    public required OptionalPatchString ProfessionalBiography { get; init; }
    public required OptionalPatchString WorkPhone { get; init; }
    public required Guid RowVersion { get; init; }
}

public static class ProfileAuthorization
{
    public static bool IsCeo(CurrentEmployeeAuthorizationContext caller) =>
        caller.Roles.Any(role =>
            string.Equals(role.RoleCode, RoleCodes.CEO, StringComparison.Ordinal));

    public static bool CanEditProfile(
        CurrentEmployeeAuthorizationContext caller,
        Guid targetEmployeeId) =>
        caller.EmployeeId == targetEmployeeId ||
        IsCeo(caller) ||
        caller.HasPermission(PermissionCodes.Profiles.EditAny);

    /// <summary>
    /// Work email/phone are contact info, not public directory data: visible to the employee themselves, the CEO,
    /// anyone with Employees.View or Profiles.EditAny, or a colleague in that same department. Everyone else sees
    /// name/department/job title only (see <c>ProfileListItemDto</c>/<c>ProfileDetailDto</c>).
    /// </summary>
    public static bool CanViewContactInfo(
        CurrentEmployeeAuthorizationContext caller,
        Guid targetEmployeeId,
        Guid? targetDepartmentId) =>
        caller.EmployeeId == targetEmployeeId ||
        IsCeo(caller) ||
        caller.HasPermission(PermissionCodes.Profiles.EditAny) ||
        caller.HasPermission(PermissionCodes.Employees.View) ||
        (targetDepartmentId is not null && caller.ActiveDepartmentId == targetDepartmentId);
}
