namespace A.Square.InternalSystem.Modules.Employment.Application;

public sealed class EmploymentPolicy
{
    public int MaxEmployeeNumberLength { get; init; } = 64;

    public int MaxDisplayNameLength { get; init; } = 255;

    public int MaxWorkEmailLength { get; init; } = 320;

    public int MaxJobTitleLength { get; init; } = 255;

    public int MaxReasonLength { get; init; } = 1000;

    public int MaxRoleCodeLength { get; init; } = 64;
}
