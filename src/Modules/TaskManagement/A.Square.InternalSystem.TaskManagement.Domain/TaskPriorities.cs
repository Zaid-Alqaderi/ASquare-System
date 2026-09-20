namespace A.Square.InternalSystem.TaskManagement.Domain;

public static class TaskPriorities
{
    public const string Low = "Low";
    public const string Normal = "Normal";
    public const string High = "High";
    public const string Urgent = "Urgent";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Low,
        Normal,
        High,
        Urgent,
    };
}
