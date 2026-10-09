namespace A.Square.InternalSystem.Leave.Domain;

public static class LeaveTypes
{
    public const string Annual = "Annual";
    public const string Sick = "Sick";
    public const string Unpaid = "Unpaid";
    public const string Other = "Other";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Annual,
        Sick,
        Unpaid,
        Other,
    };
}
