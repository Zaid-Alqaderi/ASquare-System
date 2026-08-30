namespace A.Square.PublicApi.Modules.Careers.Domain;

public static class EngagementTypes
{
    public const string Internship = "internship";
    public const string FullTime = "full-time";
    public const string PartTime = "part-time";
    public const string Contract = "contract";

    public static readonly IReadOnlyList<string> All =
    [
        Internship,
        FullTime,
        PartTime,
        Contract,
    ];

    public static bool IsAllowed(string value) =>
        All.Contains(value, StringComparer.Ordinal);
}
