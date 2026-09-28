namespace A.Square.InternalSystem.Projects.Domain;

public static class ProjectStatuses
{
    public const string Planning = "Planning";
    public const string Active = "Active";
    public const string OnHold = "OnHold";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Planning,
        Active,
        OnHold,
        Completed,
        Cancelled,
    };
}
