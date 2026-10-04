namespace A.Square.InternalSystem.Projects.Application;

public static class ProjectsAuditCodes
{
    public const string ModuleCode = "Projects";
    public const string ResourceTypeProject = "Project";
    public const int SnapshotSchemaVersion = 1;

    public const string ProjectRenamed = "ProjectRenamed";
    public const string ProjectCreated = "ProjectCreated";
    public const string ProjectCancelled = "ProjectCancelled";
    public const string ProjectArchived = "ProjectArchived";
    public const string ProjectRestored = "ProjectRestored";
    public const string ProjectMemberAdded = "ProjectMemberAdded";
    public const string ProjectMemberRemoved = "ProjectMemberRemoved";
    public const string ProjectCardMoved = "ProjectCardMoved";
    public const string ProjectBoardColumnAdded = "ProjectBoardColumnAdded";
    public const string ProjectBoardColumnRenamed = "ProjectBoardColumnRenamed";
    public const string ProjectBoardColumnsReordered = "ProjectBoardColumnsReordered";
    public const string ProjectBoardColumnDeleted = "ProjectBoardColumnDeleted";
}
