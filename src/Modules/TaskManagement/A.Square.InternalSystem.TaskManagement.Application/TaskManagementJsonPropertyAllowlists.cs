namespace A.Square.InternalSystem.TaskManagement.Application;

public static class TaskManagementJsonPropertyAllowlists
{
    public static readonly HashSet<string> Create = new(StringComparer.Ordinal)
    {
        "title",
        "description",
        "priority",
        "deadlineAt",
        "timeZoneId",
        "assigneeEmployeeIds",
    };

    public static readonly HashSet<string> Update = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "title",
        "description",
        "priority",
        "deadlineAt",
        "timeZoneId",
    };

    public static readonly HashSet<string> RowVersionOnly = new(StringComparer.Ordinal)
    {
        "rowVersion",
    };

    public static readonly HashSet<string> Reject = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "reason",
    };

    public static readonly HashSet<string> Replace = new(StringComparer.Ordinal)
    {
        "rowVersion",
        "newAssigneeEmployeeId",
    };
}
