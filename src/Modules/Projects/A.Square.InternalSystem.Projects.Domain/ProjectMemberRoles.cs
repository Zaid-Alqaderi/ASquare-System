namespace A.Square.InternalSystem.Projects.Domain;

public static class ProjectMemberRoles
{
    public const string Manager = "Manager";
    public const string Member = "Member";
    public const string Viewer = "Viewer";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Manager,
        Member,
        Viewer,
    };
}
