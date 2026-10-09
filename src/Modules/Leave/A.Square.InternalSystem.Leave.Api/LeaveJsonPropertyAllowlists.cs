namespace A.Square.InternalSystem.Leave.Api;

internal static class LeaveJsonPropertyAllowlists
{
    public static readonly HashSet<string> CreateBody = new(StringComparer.Ordinal)
    {
        "leaveType",
        "startDate",
        "endDate",
        "reason",
    };

    public static readonly HashSet<string> ResubmitBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "leaveType",
        "startDate",
        "endDate",
        "reason",
    };

    public static readonly HashSet<string> DecisionBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "decision",
        "comment",
    };

    public static readonly HashSet<string> CancelBody = new(StringComparer.Ordinal)
    {
        "rowVersion",
    };
}
