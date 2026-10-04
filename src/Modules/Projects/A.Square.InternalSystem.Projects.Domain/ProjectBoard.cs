namespace A.Square.InternalSystem.Projects.Domain;

public sealed class ProjectBoard
{
    private ProjectBoard()
    {
    }

    public ProjectBoard(Guid id, Guid projectId)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A board id is required.", nameof(id));
        }

        if (projectId == Guid.Empty)
        {
            throw new ArgumentException("A project id is required.", nameof(projectId));
        }

        Id = id;
        ProjectId = projectId;
    }

    public Guid Id { get; private set; }

    /// <summary>A project has exactly one board (<c>ux_project_boards_project_id</c>).</summary>
    public Guid ProjectId { get; private set; }

    /// <summary>Builds the five default columns every new board starts with, in display order.</summary>
    public IReadOnlyList<ProjectBoardColumn> CreateDefaultColumns(Func<Guid> newId) =>
        ProjectBoardColumnDefaults.Names
            .Select((name, index) => new ProjectBoardColumn(newId(), Id, name, index, Guid.NewGuid()))
            .ToArray();
}
