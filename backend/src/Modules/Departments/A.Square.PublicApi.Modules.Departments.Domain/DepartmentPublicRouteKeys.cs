namespace A.Square.PublicApi.Modules.Departments.Domain;

public static class DepartmentPublicRouteKeys
{
    public const string It = "it";
    public const string Marketing = "marketing";
    public const string EventPlanning = "event-planning";

    public static bool IsSupported(string value) =>
        value is It or Marketing or EventPlanning;
}
