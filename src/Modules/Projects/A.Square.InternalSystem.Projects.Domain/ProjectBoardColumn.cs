using A.Square.InternalSystem.Domain.Abstractions;

namespace A.Square.InternalSystem.Projects.Domain;

public sealed class ProjectBoardColumn : IOptimisticallyConcurrent
{
    private ProjectBoardColumn()
    {
    }

    public ProjectBoardColumn(Guid id, Guid boardId, string name, int order, Guid rowVersion)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("A column id is required.", nameof(id));
        }

        if (boardId == Guid.Empty)
        {
            throw new ArgumentException("A board id is required.", nameof(boardId));
        }

        if (rowVersion == Guid.Empty)
        {
            throw new ArgumentException("A row version is required.", nameof(rowVersion));
        }

        Id = id;
        BoardId = boardId;
        Name = name;
        Order = order;
        RowVersion = rowVersion;
    }

    public Guid Id { get; private set; }
    public Guid BoardId { get; private set; }
    public string Name { get; set; } = null!;

    /// <summary>Zero-based display order within the board (stored as <c>sort_order</c>; <c>order</c> is a reserved SQL word).</summary>
    public int Order { get; set; }

    public Guid RowVersion { get; set; }

    /// <summary>
    /// Set when the column is deleted. A column is never hard-deleted (AGENTS.md §5); <c>ProjectBoardColumn</c> has
    /// a global query filter on <c>RemovedAt == null</c>, mirroring <see cref="ProjectMember"/>.
    /// </summary>
    public DateTimeOffset? RemovedAt { get; private set; }

    public bool IsActive => RemovedAt is null;

    public void Remove(DateTimeOffset removedAt)
    {
        RemovedAt ??= removedAt;
    }
}
