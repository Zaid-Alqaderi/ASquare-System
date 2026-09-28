namespace A.Square.InternalSystem.Projects.Domain;

public static class ProjectBoardColumnDefaults
{
    /// <summary>The columns seeded on every new board, in display order.</summary>
    public static readonly IReadOnlyList<string> Names = ["Backlog", "Todo", "In Progress", "Review", "Done"];
}
