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
        // Optional board placement (D-041): the Projects module's board quick-add sets these.
        "projectId",
        "columnId",
        "position",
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
