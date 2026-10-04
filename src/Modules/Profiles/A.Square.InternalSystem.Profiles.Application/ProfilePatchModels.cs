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
}
