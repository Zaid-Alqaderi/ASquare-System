namespace A.Square.InternalSystem.Domain.Abstractions.Authorization;

/// <summary>
/// Single source of truth for the Organization role codes (D-028). These are the persisted
/// <c>roles.code</c> values seeded by the foundation migration; they must never change.
/// Authorization is these codes plus Administration Committee membership. Every module uses
/// this class instead of redefining the strings.
/// </summary>
public static class RoleCodes
{
    public const string CEO = "CEO";

    public const string Administration = "Administration";

    public const string HeadOfDepartment = "HeadOfDepartment";

    public const string Employee = "Employee";
}
